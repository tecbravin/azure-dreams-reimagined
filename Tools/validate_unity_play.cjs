// Validate the APPLICATION:Default, non-hashed Unity Play output before signing it.
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const { pipeline } = require('node:stream/promises');
const { Writable } = require('node:stream');

async function validate(root) {
    const html = fs.readFileSync(path.join(root, 'index.html'), 'utf8');
    if (!/^\s*(?:var|let|const)\s+buildUrl\s*=\s*"Build"\s*;/m.test(html))
        throw Error('Expected local Build folder in index.html');
    function resource(key) {
        const pattern = new RegExp('^\\s*(?:(?:var|let|const)\\s+)?' + key +
            '\\s*[:=]\\s*buildUrl\\s*\\+\\s*"/([^"/\\\\?#:]+)"\\s*[,;]', 'gm');
        const matches = [...html.matchAll(pattern)];
        if (matches.length !== 1) throw Error('Invalid or ambiguous ' + key);
        return matches[0][1];
    }
    const folder = path.join(root, 'Build');
    const names = fs.readdirSync(folder);
    const loader = resource('loaderUrl');
    if (!loader.endsWith('.loader.js') || !names.includes(loader) ||
        !fs.readFileSync(path.join(folder, loader), 'utf8').includes('createUnityInstance'))
        throw Error('Invalid loader ' + loader);
    const base = loader.slice(0, -'.loader.js'.length);
    const data = resource('dataUrl');
    const suffix = data.slice(base.length + '.data'.length);
    if (!['.unityweb', '.br', '.gz', ''].includes(suffix)) throw Error('Unexpected data suffix');
    const compression = new Set();
    const resources = [
        [data, '.data', 'UnityWebData1.0\0'],
        [resource('frameworkUrl'), '.framework.js', 'unityFramework'],
        [resource('codeUrl'), '.wasm', '\0asm\x01\0\0\0']
    ];
    const referenced = new Set([loader, ...resources.map(([name]) => name)]);
    const extras = names.filter(name => !referenced.has(name) &&
        /\.(?:loader\.js|(?:data|framework\.js|wasm)(?:\.unityweb|\.br|\.gz)?)$/i.test(name));
    if (extras.length) {
        const bytes = extras.reduce((total, name) => total + fs.statSync(path.join(folder, name)).size, 0);
        console.warn('Unreferenced player files in Build (' + bytes + ' bytes). Check before upload: ' + extras.join(', '));
    }
    await Promise.all(resources.map(async ([name, ext, magic]) => {
        if (name !== base + ext + suffix || !names.includes(name)) throw Error('Missing or mismatched ' + name);
        const file = path.join(folder, name);
        const head = Buffer.alloc(2);
        const fd = fs.openSync(file, 'r');
        try { fs.readSync(fd, head); } finally { fs.closeSync(fd); }
        const gzip = head.readUInt16BE() === 0x1f8b;
        const format = suffix === '.unityweb' ? (gzip ? '.gz' : '.br') : suffix;
        compression.add(format);
        const stages = [fs.createReadStream(file, { highWaterMark: 256 * 1024 })];
        if (format) stages.push(format === '.gz' ? zlib.createGunzip({ chunkSize: 256 * 1024 }) : zlib.createBrotliDecompress());
        const prefix = Buffer.alloc(1024);
        let length = 0;
        stages.push(new Writable({write(chunk, encoding, done) {
            if (length < prefix.length) chunk.copy(prefix, length);
            length += chunk.length;
            done();
        }}));
        try { await pipeline(...stages); }
        catch (err) { throw Error(name + ' - ' + err.message); }
        if (length < 32 || (ext === '.framework.js' ? !prefix.includes(magic) :
            prefix.toString('latin1', 0, magic.length) !== magic)) throw Error('Invalid content in ' + name);
    }));
    if (compression.size !== 1) throw Error('Mixed player compression formats');
}
validate(process.argv[2]).catch(error => { console.error(error.message); process.exitCode = 1; });

