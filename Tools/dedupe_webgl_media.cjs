const fs = require('node:fs');
const path = require('node:path');
const { createHash } = require('node:crypto');

const mediaFolders = ['Portraits/Dialogue', 'Reimagined/Portraits/Dialogue', 'Reimagined/GroundItems'];
const aliasFile = 'Media/image-aliases.txt';

function listPng(root, relative) {
    const folder = path.join(root, relative);
    if (!fs.existsSync(folder)) return [];
    return fs.readdirSync(folder, { withFileTypes: true }).flatMap(entry => {
        const name = relative + '/' + entry.name;
        if (entry.isDirectory()) return listPng(root, name);
        return entry.isFile() && entry.name.endsWith('.png') ? [name] : [];
    });
}

function writeChanged(file, content, undo) {
    const bytes = Buffer.isBuffer(content) ? content : Buffer.from(content);
    const stat = fs.statSync(file, { throwIfNoEntry: false });
    const previous = stat ? fs.readFileSync(file) : null;
    if (previous?.equals(bytes)) return;
    undo.set(file, previous);
    fs.writeFileSync(file, bytes);
}

function deduplicate(source, output, files, undo) {
    const canonicalByHash = new Map();
    let remaining = 8 * 1024 * 1024; // Bound retained PNG data per group.
    const aliases = new Map();
    let saved = 0;
    for (const file of [...new Set(files)].sort()) {
        const original = fs.readFileSync(path.join(source, file));
        const outputPath = path.join(output, file);
        if (original.length > 0) {
            const hash = createHash('sha256').update(original).digest('hex');
            const canonical = canonicalByHash.get(hash);
            if (canonical && original.equals(canonical.bytes ?? fs.readFileSync(path.join(source, canonical.file)))) {
                aliases.set(file, canonical.file);
                saved += original.length;
                continue;
            }
            const bytes = original.length <= remaining ? original : null;
            if (bytes) remaining -= bytes.length;
            canonicalByHash.set(hash, { file, bytes });
        }
        fs.mkdirSync(path.dirname(outputPath), { recursive: true });
        writeChanged(outputPath, original, undo);
    }
    return { aliases, saved };
}

function deduplicateMedia(source, output) {
    const undo = new Map();
    try {
        return updateMedia(source, output, undo);
    } catch (error) {
        for (const [file, previous] of undo) {
            if (previous === null) fs.rmSync(file, { force: true });
            else fs.writeFileSync(file, previous);
        }
        throw error;
    }
}

function updateMedia(source, output, undo) {
    source = fs.realpathSync(source);
    output = fs.realpathSync(output);
    const outputFromSource = path.relative(source, output);
    const sourceFromOutput = path.relative(output, source);
    const separate = relative => path.isAbsolute(relative) || relative.startsWith('..' + path.sep);
    if (!separate(outputFromSource) || !separate(sourceFromOutput))
        throw new Error('StreamingAssets source and build output must be separate.');

    const media = deduplicate(source, output, mediaFolders.flatMap(folder => listPng(source, 'Media/' + folder)), undo);
    const text = '# Media image aliases v1\n' + [...media.aliases].map(([file, canonical]) =>
        file.slice('Media/'.length) + '\t' + canonical.slice('Media/'.length) + '\n').join('');
    fs.mkdirSync(path.join(output, 'Media'), { recursive: true });
    writeChanged(path.join(output, aliasFile), text, undo);

    const communityFolder = 'Monsters/Community/';
    const manifestPath = communityFolder + 'manifest.json';
    const originalManifest = fs.readFileSync(path.join(source, manifestPath), 'utf8');
    const manifest = JSON.parse(originalManifest);
    const actions = manifest.monsters.flatMap(monster => monster.actions);
    for (const action of actions)
        if (!/^[a-z0-9_]+\.png$/.test(action.file)) throw new Error('Unexpected Community atlas: ' + action.file);
    const referenced = new Set(actions.map(action => communityFolder + action.file));
    const community = deduplicate(source, output, referenced, undo);
    for (const file of listPng(source, 'Monsters/Community'))
        if (!referenced.has(file)) writeChanged(path.join(output, file), fs.readFileSync(path.join(source, file)), undo);
    for (const action of actions) {
        const canonical = community.aliases.get(communityFolder + action.file);
        if (canonical) action.file = canonical.slice(communityFolder.length);
        delete action.source_sha256; // Extraction provenance stays in the source manifest.
    }
    const packedManifest = JSON.stringify(manifest) + '\n';
    writeChanged(path.join(output, manifestPath), packedManifest, undo);
    for (const aliases of [media.aliases, community.aliases])
        for (const file of aliases.keys()) {
            const target = path.join(output, file);
            if (!fs.existsSync(target)) continue;
            undo.set(target, fs.readFileSync(target));
            fs.rmSync(target);
        }

    return {
        mediaAliases: media.aliases.size,
        communityAliases: community.aliases.size,
        communityActionCount: actions.length,
        netSavedBytes: media.saved + community.saved - Buffer.byteLength(text)
            + Buffer.byteLength(originalManifest) - Buffer.byteLength(packedManifest)
    };
}

module.exports = deduplicateMedia;
if (require.main === module) console.log(JSON.stringify(deduplicateMedia(process.argv[2], process.argv[3]), null, 2));

