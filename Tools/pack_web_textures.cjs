// node pack_web_textures.cjs <list.tsv: source<TAB>target> <cache folder>
// Repacks the embedded HD sheets (gzip) with the smallest Brotli for the web packs only: same pixels, about 17% less to
// download and to keep in the browser's memory. webgl_hd_texture_worker.js opens both formats. The project keeps the gzip.
const fs = require('node:fs/promises'), path = require('node:path'), zlib = require('node:zlib'), crypto = require('node:crypto');
const { promisify } = require('node:util');
const marker = Buffer.from('ADBR'), quality = { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 11 } };
const hash = (...parts) => parts.reduce((h, p) => h.update(p), crypto.createHash('sha256')).digest();
const [gunzip, compress, decompress] = [zlib.gunzip, zlib.brotliCompress, zlib.brotliDecompress].map(promisify);

async function pack(source, cache) {
    const input = await fs.readFile(source);
    if (input[0] !== 0x1f || input[1] !== 0x8b) return { packed: input, input };
    const key = hash('web-base-v1', input);
    const file = path.join(cache, 'base-' + hash(source.replace(/\\/g, '/').toLowerCase()).toString('hex'));
    try { // key, checksum of the rest, content
        const old = await fs.readFile(file);
        if (old.length > 64 && old.subarray(0, 32).equals(key) && hash(old.subarray(64)).equals(old.subarray(32, 64)))
            return { packed: old.subarray(64), input, hit: true };
    } catch (e) { if (e.code !== 'ENOENT') console.warn(e.message); }
    const raw = await gunzip(input), small = await compress(raw, quality);
    if (!(await decompress(small)).equals(raw)) throw new Error('Brotli round trip failed: ' + source);
    const packed = small.length + marker.length < input.length ? Buffer.concat([marker, small]) : input;
    const temp = file + '.' + process.pid + '.tmp';
    await fs.writeFile(temp, Buffer.concat([key, hash(packed), packed]));
    await fs.rename(temp, file);
    return { packed, input };
}

(async () => {
    const [list, cache] = process.argv.slice(2);
    const rows = (await fs.readFile(list, 'utf8')).replace(/^\uFEFF/, '').split(/\r?\n/).filter(Boolean).map(r => r.split('\t'));
    await fs.mkdir(cache, { recursive: true });
    let next = 0, hits = 0, before = 0, after = 0;
    await Promise.all(Array.from({ length: 8 }, async () => {
        while (next < rows.length) {
            const [source, target] = rows[next++], result = await pack(source, cache);
            await fs.writeFile(target, result.packed);
            if (result.hit) hits++;
            before += result.input.length;
            after += result.packed.length;
        }
    }));
    console.log(JSON.stringify({ files: rows.length, hits, before, after }));
})().catch(e => { console.error(e); process.exitCode = 1; });
