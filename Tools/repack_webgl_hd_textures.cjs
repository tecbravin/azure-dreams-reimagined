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
const options = { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 5 } };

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
        families.get(key).push({ file, name, size: (await fs.stat(file)).size });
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
    if (await findPreviousDelta(group)) return;
    group.sort((a, b) => a.size - b.size || a.name.localeCompare(b.name));
    const [canonical, ...variants] = group;
    const base = await decodeBlob(await fs.readFile(canonical.file));
    const name = Buffer.from(canonical.name, 'utf8');
    const prefix = Buffer.alloc(7);
    deltaMarker.copy(prefix);
    prefix.writeUInt16LE(name.length, 5);
    for (const variant of variants) {
        stats.deltaTested++;
        const raw = await decodeBlob(await fs.readFile(variant.file));
        if (raw.length !== base.length) throw new Error('Incompatible mip chains: ' + variant.name);
        const delta = Buffer.allocUnsafe(raw.length);
        for (let i = 0; i < raw.length; i++) delta[i] = raw[i] ^ base[i];
        const [gz, br] = await Promise.all([gzip(delta), compress(delta, options)]);
        const useBrotli = br.length < gz.length;
        const encoded = useBrotli ? br : gz;
        const size = prefix.length + name.length + encoded.length;
        if (size >= variant.size) continue;

        const restored = await (useBrotli ? decompress(encoded) : gunzip(encoded));
        if (restored.length !== base.length) throw new Error('Unexpected delta length: ' + variant.name);
        for (let i = 0; i < raw.length; i++) restored[i] ^= base[i];
        if (!restored.equals(raw)) throw new Error('XOR round trip failed: ' + variant.name);
        prefix[4] = useBrotli ? 1 : 0;
        await replaceBlob(variant.file, Buffer.concat([prefix, name, encoded]));
        stats.deltaCount++;
        stats.deltaSaved += variant.size - size;
    }
}

async function main(output, decoderPath, manifestPath) {
    const entries = new Map((await fs.readFile(manifestPath, 'utf8')).trim().split(/\r?\n/)
        .filter(Boolean).map(line => line.split('\t')).map(fields => [fields[0], fields]));
    const aliasPath = path.join(output, 'aliases.txt');
    const aliasRows = (await fs.readFile(aliasPath, 'utf8')).trimEnd().split(/\r?\n/);
    const reduced = new Set();
    const protectedBases = new Set();
    for (const line of aliasRows.slice(1)) {
        const [name, target, size] = line.split('\t');
        if (target === '@size' && size === '512') reduced.add(name);
        else if (!eligible(entries.get(name))) protectedBases.add(target);
    }
    const scenery = { interior: 0, exterior: 0, rejected: 0, saved: 0, maxMean: 0, maxAbove12: 0 };
    const blobs = await listBlobs(output);
    const brotli = await fs.readFile(decoderPath, 'utf8');
    const gzipDecoder = await fs.readFile(path.join(path.dirname(decoderPath), 'Gzip.js'), 'utf8');
    const workerLogic = await fs.readFile(path.join(__dirname, 'webgl_hd_texture_worker.js'), 'utf8');
    const worker = `const requireBrotli = ${brotli};\nconst requireGzip = ${gzipDecoder};\n${workerLogic}`;
    const workerPath = path.join(output, 'brotli-worker.js');
    await fs.writeFile(workerPath, worker);

    let cursor = 0;
    let saved = 0;
    let converted = 0;
    let previous = 0;
    async function convert() {
        while (cursor < blobs.length) {
            const file = blobs[cursor++];
            const original = await fs.readFile(file);
            if (hasMarker(original, marker) || hasMarker(original, deltaMarker)) {
                previous++;
                continue;
            }
            const name = path.relative(output, file).split(path.sep).join('/').slice(0, -6);
            let raw = await gunzip(original);
            if (!reduced.has(name) && eligible(entries.get(name)) && !protectedBases.has(name)) {
                const trim = trimAtlas(raw);
                if (trim.data) {
                    const br = await compress(trim.data, options);
                    const gz = await gzip(trim.data);
                    const packed = br.length + marker.length < gz.length ? Buffer.concat([marker, br]) : gz;
                    // Compare against the best packaging of the full chain.
                    const full = Math.min(original.length, (await compress(raw, options)).length + marker.length);
                    const metadata = Buffer.byteLength(name) + '\t@size\t512\n'.length;
                    if (packed.length + metadata < full) {
                        if (!(await decodeBlob(packed)).equals(trim.data)) throw new Error('Scene mip round trip: ' + name);
                        await replaceBlob(file, packed);
                        reduced.add(name);
                        scenery[name.startsWith('Town/InteriorObjects/') ? 'interior' : 'exterior']++;
                        scenery.saved += full - packed.length - metadata;
                        scenery.maxMean = Math.max(scenery.maxMean, trim.mean);
                        scenery.maxAbove12 = Math.max(scenery.maxAbove12, trim.above12);
                        if (hasMarker(packed, marker)) converted++;
                        continue;
                    }
                }
                scenery.rejected++;
            }
            const encoded = await compress(raw, options);
            if (encoded.length + marker.length >= original.length) continue;
            if (!(await decompress(encoded)).equals(raw)) throw new Error('Brotli round trip failed: ' + file);
            const packed = Buffer.concat([marker, encoded]);
            await replaceBlob(file, packed);
            saved += original.length - packed.length;
            converted++;
        }
    }
    await Promise.all([convert(), convert(), convert()]);
    const families = await atlasFamilies(blobs, output, entries, reduced);
    const rows = aliasRows.filter(line => !line.includes('\t@size\t'));
    for (const name of [...reduced].sort()) rows.push(name + '\t@size\t512');
    await fs.writeFile(aliasPath, rows.join('\n') + '\n', 'utf8');
    const stats = { families: families.length, deltaTested: 0, deltaCount: 0, deltaSaved: 0 };
    cursor = 0;
    async function convertFamilies() {
        while (cursor < families.length) await packAtlasFamily(families[cursor++], stats);
    }
    await Promise.all([convertFamilies(), convertFamilies(), convertFamilies()]);
    const workerBytes = converted + previous + stats.deltaCount > 0 ? Buffer.byteLength(worker) : 0;
    if (!workerBytes) await fs.unlink(workerPath);
    console.log(JSON.stringify({ tested: blobs.length, converted, previous, saved, workerBytes, ...stats, scenery }));
}

main(process.argv[2], process.argv[3], process.argv[4]).then(() => {
    const source = process.argv[5];
    if (source) {
        const deduplicateMedia = require('./dedupe_webgl_media.cjs');
        console.log(JSON.stringify(deduplicateMedia(source, path.dirname(process.argv[2]))));
    }
}).catch(error => {
    console.error(error);
    process.exitCode = 1;
});
