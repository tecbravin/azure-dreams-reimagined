const fs = require('node:fs/promises');
const path = require('node:path');
const { promisify } = require('node:util');
const zlib = require('node:zlib');
const { eligible, trimAtlas } = require('./webgl_scenery_mips.cjs');

const gunzip = promisify(zlib.gunzip);
const gzip = promisify(zlib.gzip);
const compress = promisify(zlib.brotliCompress);
const decompress = promisify(zlib.brotliDecompress);
const marker = Buffer.from('ADBR');
const deltaMarker = Buffer.from('ADDX');
// Release packs with the smallest Brotli (about 11% less to download, same pixels, same decoder): minutes the first time,
// then cached per texture. Quick keeps level 5. Each level has its own cache entries.
const quality = process.env.AZURE_WEB_HD_QUALITY === '11' ? 11 : 5;
const jobs = quality > 5 ? 8 : 3; // UV_THREADPOOL_SIZE is raised with it
const options = { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: quality } };

const crypto = require('node:crypto');
const hash = (...parts) => parts.reduce((h, p) => h.update(p), crypto.createHash('sha256')).digest();
const cache = process.env.AZURE_WEB_HD_CACHE;
let version, hits = 0;

// One replaceable entry per logical name. The checksum covers the key and size flag too.
async function cached(name, key, build) {
    if (!cache) return build();
    const file = path.join(cache, hash(quality > 5 && !name.startsWith('check:') ? 'q11:' + name : name).toString('hex'));
    try {
        const data = await fs.readFile(file);
        if (data.length >= 65 && data.subarray(32, 64).equals(key) &&
                hash(data.subarray(32)).equals(data.subarray(0, 32))) {
            hits++;
            return { packed: data.subarray(65), small: data[64] === 1 };
        }
    } catch (e) { if (e.code !== 'ENOENT') console.warn(e.message); }
    const result = await build();
    const body = Buffer.concat([key, Buffer.from([Number(!!result.small)]), result.packed]);
    try {
        const tmp = file + '.' + process.pid + '.tmp';
        await fs.writeFile(tmp, Buffer.concat([hash(body), body]));
        await fs.rename(tmp, file);
    } catch (e) { console.warn('HD cache write skipped: ' + e.message); }
    return result;
}

async function checkAtlas(source, name, fields) {
    let bytes;
    try {
        bytes = await fs.readFile(path.join(source, name + '.dxt5z'));
    } catch (error) {
        if (error.code !== 'ENOENT') throw error;
        await fs.access(path.join(__dirname, '../Assets/AzureDreams/Resources/BaseGameData', name + '.bytes'));
        return false;
    }
    await cached('check:' + name, hash(version, JSON.stringify(fields), bytes), async () => {
        const trim = trimAtlas(await gunzip(bytes), name);
        if (trim.reason || trim.alreadyReduced) throw new Error(trim.reason || 'Expected full source mip chain');
        return { packed: Buffer.alloc(0) };
    });
    return true;
}

async function preflight(source, entries) {
    require('./dedupe_webgl_media.cjs');
    const pending = entries[Symbol.iterator]();
    let checked = 0, failure;
    async function reader() {
        while (!failure) {
            const item = pending.next();
            if (item.done) return;
            const [name, fields] = item.value;
            if (!eligible(fields)) continue;
            try {
                if (await checkAtlas(source, name, fields)) checked++;
            } catch (error) {
                failure ??= new Error(name + ': ' + error.message);
            }
        }
    }
    // Stop assigning work on failure and drain in-flight cache writes.
    await Promise.all(Array.from({ length: 4 }, reader));
    if (failure) throw failure;
    console.log(JSON.stringify({ checked, hits }));
}

async function listBlobs(root) {
    const blobs = [];
    for (const entry of await fs.readdir(root, { withFileTypes: true })) {
        const file = path.join(root, entry.name);
        if (entry.isDirectory()) blobs.push(...await listBlobs(file));
        else if (entry.isFile() && entry.name.endsWith('.dxt5z')) blobs.push(file);
    }
    return blobs;
}

function hasMarker(blob, prefix) {
    return blob.subarray(0, prefix.length).equals(prefix);
}

function decodeBlob(blob) {
    return hasMarker(blob, marker) ? decompress(blob.subarray(marker.length)) : gunzip(blob);
}

// Hold atlas pages until the delta decision so only the final bytes reach disk.
const pages = new Map();
let unchanged = 0;
async function writeChanged(file, packed) {
    try {
        if ((await fs.stat(file)).size === packed.length && (await fs.readFile(file)).equals(packed)) {
            unchanged++;
            return;
        }
    } catch (e) { if (e.code !== 'ENOENT') throw e; }
    await replaceBlob(file, packed);
}

async function replaceBlob(file, packed) {
    const staging = file + '.tmp';
    await fs.writeFile(staging, packed);
    await fs.rename(staging, file);
}

async function atlasFamilies(blobs, output, entries, reduced) {
    const families = new Map();
    for (const file of blobs) {
        const name = path.relative(output, file).split(path.sep).join('/').slice(0, -6);
        const fields = entries.get(name);
        if (!fields || !/^[\w.-]+(?:\/[\w.-]+)*$/.test(name) ||
            !/\/page_\d+_clut_\d+$/.test(name)) continue;
        const parts = name.split('/');
        const key = [parts[0], parts[1], parts.at(-1), ...fields.slice(1, 4), fields[7] === '1', reduced.has(name)].join(',');
        if (!families.has(key)) families.set(key, []);
        families.get(key).push({ file, name, size: pages.get(file)?.length ?? (await fs.stat(file)).size });
    }
    return [...families.values()].filter(group => group.length > 1);
}

async function findPreviousDelta(group) {
    const prefix = Buffer.alloc(deltaMarker.length);
    for (const { file } of group) {
        const handle = await fs.open(file, 'r');
        try {
            const { bytesRead } = await handle.read(prefix, 0, prefix.length, 0);
            if (bytesRead === prefix.length && prefix.equals(deltaMarker)) return true;
        } finally {
            await handle.close();
        }
    }
    return false;
}

async function packAtlasFamily(group, stats) {
    // A family uses one full base, including on repeat runs over a staged output.
    if (!pages.has(group[0].file) && await findPreviousDelta(group)) return;
    group.sort((a, b) => a.size - b.size || a.name.localeCompare(b.name));
    const [canonical, ...variants] = group;
    const base = await decodeBlob(pages.get(canonical.file) ?? await fs.readFile(canonical.file));
    const name = Buffer.from(canonical.name, 'utf8');
    const prefix = Buffer.alloc(7);
    deltaMarker.copy(prefix);
    prefix.writeUInt16LE(name.length, 5);
    for (const variant of variants) {
        stats.deltaTested++;
        const input = pages.get(variant.file) ?? await fs.readFile(variant.file);
        const result = await cached('delta:' + variant.name, hash(version, JSON.stringify(canonical.name), base, input), async () => {
            const raw = await decodeBlob(input);
            if (raw.length !== base.length) throw new Error('Incompatible mip chains: ' + variant.name);
            const delta = Buffer.allocUnsafe(raw.length);
            for (let i = 0; i < raw.length; i++) delta[i] = raw[i] ^ base[i];
            const [gz, br] = await Promise.all([gzip(delta), compress(delta, options)]);
            const useBrotli = br.length < gz.length;
            const encoded = useBrotli ? br : gz;
            const size = prefix.length + name.length + encoded.length;
            if (size >= variant.size) return { packed: Buffer.alloc(0) };

            const restored = await (useBrotli ? decompress(encoded) : gunzip(encoded));
            if (restored.length !== base.length) throw new Error('Unexpected delta length: ' + variant.name);
            for (let i = 0; i < raw.length; i++) restored[i] ^= base[i];
            if (!restored.equals(raw)) throw new Error('XOR round trip failed: ' + variant.name);
            prefix[4] = useBrotli ? 1 : 0;
            return { packed: Buffer.concat([prefix, name, encoded]) };
        });
        const size = result.packed.length;
        if (!size) continue;
        if (pages.has(variant.file)) pages.set(variant.file, result.packed);
        else await writeChanged(variant.file, result.packed);
        stats.deltaCount++;
        stats.deltaSaved += variant.size - size;
    }
}

// Compatible with the previous Editor cache. Never trust a truncated table.
function groupTextures(source, output, entries, plan) {
    const io = require('node:fs');
    const start = Date.now();
    const file = cache && path.join(cache, 'raw-v1.tsv');
    let known = new Map();
    if (file) {
        try {
            const text = io.readFileSync(file, 'utf8');
            const end = text.lastIndexOf('\n') + 1;
            if (end && hash(text.slice(0, end)).toString('base64') === text.slice(end))
                known = new Map(text.slice(0, end).trimEnd().split(/\r?\n/).map(row => row.split('\t')));
        } catch (e) { if (e.code !== 'ENOENT') console.warn(e.message); }
    }
    const groups = new Map(), current = new Map();
    let misses = 0;
    for (const [name, fields] of entries) {
        const input = path.join(source, name + '.dxt5z');
        let bytes;
        try { bytes = io.readFileSync(input); }
        catch (e) {
            const baseDataDir = process.env.AZURE_WEB_BASE_DATA_DIR ||
                path.join(__dirname, '../Assets/AzureDreams/Resources/BaseGameData');
            if (e.code === 'ENOENT' && io.existsSync(path.join(baseDataDir, name + '.bytes'))) continue;
            throw e;
        }
        const digest = hash(bytes).toString('base64');
        let raw = known.get(digest);
        if (!raw) {
            raw = hash(zlib.gunzipSync(bytes)).toString('base64');
            known.set(digest, raw);
            misses++;
        }
        current.set(digest, raw);
        const key = [+fields[1], +fields[2], fields[3] === '1', fields[7] === '1', raw].join(',');
        if (!groups.has(key)) groups.set(key, []);
        groups.get(key).push({ name, source: input, digest, size: bytes.length });
    }
    if (file && (misses || known.size !== current.size)) {
        const body = [...current].map(([a,b]) => a + '\t' + b + '\n').join('');
        const tmp = file + '.' + process.pid + '.tmp';
        try {
            io.writeFileSync(tmp, body + hash(body).toString('base64'));
            io.renameSync(tmp, file);
        } catch (e) { console.warn('Raw hash cache skipped: ' + e.message); }
    }
    const aliases = [];
    for (const group of groups.values()) {
        group.sort((a,b) => a.size - b.size || (a.name < b.name ? -1 : 1));
        const [base, ...others] = group;
        plan.set(path.join(output, base.name + '.dxt5z'), base);
        for (const other of others) aliases.push(other.name + '\t' + base.name);
    }
    console.log(JSON.stringify({ groupMs: Date.now() - start, misses, aliases: aliases.length }));
    return ['# HdArt aliases v1', ...aliases.sort()];
}

async function main(output, decoderPath, manifestPath) {
    const entries = new Map();
    for (const line of (await fs.readFile(manifestPath, 'utf8')).replace(/^\uFEFF/, '').split(/\r?\n/)) {
        if (!line) continue;
        const fields = line.split('\t'), name = fields[0];
        if (fields.length < 7 || entries.has(name) || /[\\:\0]/.test(name) ||
            name.split('/').some(part => !part || part === '.' || part === '..') ||
            !fields.slice(1,3).every(n => /^\d+$/.test(n)))
            throw new Error('Invalid HD manifest row: ' + name);
        entries.set(name, fields);
    }
    if (cache) await fs.mkdir(cache, { recursive: true });
    const mips = await fs.readFile(require.resolve('./webgl_scenery_mips.cjs'));
    // Preflight depends on mip validation only, independently of the worker and compressor.
    if (output === '--check') {
        version = hash('check-v3', process.versions.node, mips, checkAtlas.toString());
        return preflight(process.argv[5], entries);
    }
    // Track the byte-producing functions independently of scheduling and output writes.
    version = hash('pack-v3', JSON.stringify(process.versions), mips, JSON.stringify(options),
        marker, deltaMarker, packTexture.toString(), hasMarker.toString(), packAtlasFamily.toString(), decodeBlob.toString());
    const aliasPath = path.join(output, 'aliases.txt');
    const plan = new Map();
    const direct = process.argv[5];
    let aliasRows;
    if (direct) {
        const source = await fs.realpath(path.join(process.argv[5], 'HdArt'));
        const destination = await fs.realpath(output);
        const outside = (a, b) => {
            const rel = path.relative(a, b);
            return path.isAbsolute(rel) || rel === '..' || rel.startsWith('..' + path.sep);
        };
        if (!outside(source, destination) || !outside(destination, source))
            throw new Error('HD source overlaps output');
        aliasRows = groupTextures(source, output, entries, plan);
        if (!plan.size) throw new Error('Empty HD plan');
        for (const folder of new Set([...plan.keys()].map(file => path.dirname(file))))
            await fs.mkdir(folder, { recursive: true });
    } else aliasRows = (await fs.readFile(aliasPath, 'utf8')).trimEnd().split(/\r?\n/);
    const reduced = new Set();
    const protectedBases = new Set();
    for (const line of aliasRows.slice(1)) {
        const [name, target, size] = line.split('\t');
        if (target === '@size' && size === '512') reduced.add(name);
        else if (!eligible(entries.get(name))) protectedBases.add(target);
    }
    const scenery = { interior: 0, exterior: 0, rejected: 0, saved: 0, maxMean: 0, maxAbove12: 0 };
    const existing = await listBlobs(output);
    const blobs = direct ? [...plan.keys()].sort() : existing;
    const brotli = await fs.readFile(decoderPath, 'utf8');
    const gzipDecoder = await fs.readFile(path.join(path.dirname(decoderPath), 'Gzip.js'), 'utf8');
    const workerLogic = await fs.readFile(path.join(__dirname, 'webgl_hd_texture_worker.js'), 'utf8');
    const worker = `const requireBrotli = ${brotli};\nconst requireGzip = ${gzipDecoder};\n${workerLogic}`;
    const workerPath = path.join(output, 'brotli-worker.js');


    let cursor = 0;
    let saved = 0;
    let converted = 0;
    let previous = 0;
    async function packTexture(original, name, canTrim, file) {
        let fullBr;
        const raw = await gunzip(original);
        if (canTrim) {
            const trim = trimAtlas(raw, name);
            if (trim.reason) throw new Error(trim.reason);
            if (trim.alreadyReduced) {
                return { packed: original, small: true };
            }
            if (trim.data) {
                const br = await compress(trim.data, options);
                const gz = await gzip(trim.data);
                const packed = br.length + marker.length < gz.length ? Buffer.concat([marker, br]) : gz;
                // Compare against the best packaging of the full chain.
                fullBr = await compress(raw, options);
                const full = Math.min(original.length, fullBr.length + marker.length);
                const metadata = Buffer.byteLength(name) + '\t@size\t512\n'.length;
                if (packed.length + metadata < full) {
                    if (!(await decodeBlob(packed)).equals(trim.data)) throw new Error('Scene mip round trip: ' + name);
                    scenery[name.startsWith('Town/InteriorObjects/') ? 'interior' : 'exterior']++;
                    scenery.saved += full - packed.length - metadata;
                    scenery.maxMean = Math.max(scenery.maxMean, trim.mean);
                    scenery.maxAbove12 = Math.max(scenery.maxAbove12, trim.above12);
                    return { packed, small: true };
                }
            }
            scenery.rejected++;
        }
        const encoded = fullBr || await compress(raw, options);
        if (encoded.length + marker.length >= original.length) return { packed: original };
        if (!(await decompress(encoded)).equals(raw)) throw new Error('Brotli round trip failed: ' + file);
        const packed = Buffer.concat([marker, encoded]);
        saved += original.length - packed.length;
        return { packed };
    }

    async function convert() {
        while (cursor < blobs.length) {
            const file = blobs[cursor++];
            const input = plan.get(file);
            const original = await fs.readFile(input ? input.source : file);
            if (input && hash(original).toString('base64') !== input.digest)
                throw new Error('HD source changed during build: ' + input.source);
            if (hasMarker(original, marker) || hasMarker(original, deltaMarker)) {
                previous++;
                continue;
            }
            const name = path.relative(output, file).split(path.sep).join('/').slice(0, -6);
            const canTrim = !reduced.has(name) && eligible(entries.get(name)) && !protectedBases.has(name);
            const key = hash(version, JSON.stringify([name, !!canTrim, entries.get(name)]), original);
            const result = await cached('texture:' + name, key, () => packTexture(original, name, canTrim, file));
            if (result.small) reduced.add(name);
            if (hasMarker(result.packed, marker)) converted++;
            if (input && /\/page_\d+_clut_\d+$/.test(name)) pages.set(file, result.packed);
            else if (input || !result.packed.equals(original)) await writeChanged(file, result.packed);
        }
    }
    await Promise.all(Array.from({ length: jobs }, convert));
    const families = await atlasFamilies(blobs, output, entries, reduced);
    const rows = aliasRows.filter(line => !line.includes('\t@size\t'));
    for (const name of [...reduced].sort()) rows.push(name + '\t@size\t512');

    const stats = { families: families.length, deltaTested: 0, deltaCount: 0, deltaSaved: 0 };
    cursor = 0;
    async function convertFamilies() {
        while (cursor < families.length) await packAtlasFamily(families[cursor++], stats);
    }
    await Promise.all(Array.from({ length: jobs }, convertFamilies));
    if (direct) {
        const pending = pages.keys();
        async function flush() {
            for (let item = pending.next(); !item.done; item = pending.next()) {
                await writeChanged(item.value, pages.get(item.value));
                pages.delete(item.value);
            }
        }
        await Promise.all([flush(), flush(), flush()]);
        const keep = new Set(blobs.map(file => process.platform === 'win32' ? file.toLowerCase() : file));
        for (const file of existing)
            if (!keep.has(process.platform === 'win32' ? file.toLowerCase() : file)) await fs.unlink(file);
    }
    const workerBytes = converted + previous + stats.deltaCount > 0 ? Buffer.byteLength(worker) : 0;
    if (workerBytes) await writeChanged(workerPath, Buffer.from(worker));
    else await fs.rm(workerPath, {force:true});
    await writeChanged(aliasPath, Buffer.from(rows.join('\n') + '\n'));
    console.log(JSON.stringify({ hits, unchanged, tested: blobs.length, converted, previous, saved, workerBytes, ...stats, scenery }));
}

main(process.argv[2], process.argv[3], process.argv[4]).then(() => {
    const source = process.argv[5];
    if (source && process.argv[2] !== '--check') {
        const deduplicateMedia = require('./dedupe_webgl_media.cjs');
        console.log(JSON.stringify(deduplicateMedia(source, path.dirname(process.argv[2]))));
    }
}).catch(error => {
    console.error(error);
    process.exitCode = 1;
});
