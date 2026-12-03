"use strict";

const decodeBrotli = requireBrotli('decompress.js');
const inflateGzip = requireGzip('inflate.js').inflate;
const names = new TextDecoder('utf-8', { fatal: true });
let cachedBase;

function isMarked(bytes, marker) {
    return bytes.length > 4 && bytes[0] === 65 && bytes[1] === 68 &&
        bytes[2] === marker.charCodeAt(0) && bytes[3] === marker.charCodeAt(1);
}

function decodeBlob(bytes, expected) {
    let raw;
    if (isMarked(bytes, 'BR')) raw = decodeBrotli(bytes.subarray(4), expected);
    else if (bytes[0] === 0x1f && bytes[1] === 0x8b) raw = inflateGzip(bytes);
    if (!raw || raw.byteLength !== expected) throw new Error('Invalid DXT blob size or format');
    return raw;
}

async function decodeDelta(bytes, expected, root) {
    // ADDX, codec byte (0=Gzip, 1=Brotli), little-endian UTF-8 name length, base name, XOR payload.
    if (bytes.length < 9) throw new Error('Truncated delta');
    const length = bytes[5] | bytes[6] << 8;
    const offset = 7 + length;
    if (!length || offset >= bytes.length) throw new Error('Truncated base name');
    const name = names.decode(bytes.subarray(7, offset));
    if (!/^[\w.-]+(?:\/[\w.-]+)*$/.test(name) || name.split('/').some(part => part === '.' || part === '..'))
        throw new Error('Invalid atlas base name');

    const url = new URL(name + '.dxt5z', root).href;
    if (!cachedBase || cachedBase.url !== url || cachedBase.raw.byteLength !== expected) {
        const response = await fetch(url);
        if (!response.ok) throw new Error('Atlas base HTTP ' + response.status);
        const raw = decodeBlob(new Uint8Array(await response.arrayBuffer()), expected);
        cachedBase = { url, raw };
    }

    const payload = bytes.subarray(offset);
    const raw = bytes[4] === 1 ? decodeBrotli(payload, expected) :
        bytes[4] === 0 ? inflateGzip(payload) : null;
    if (!raw || raw.byteLength !== expected) throw new Error('Unexpected XOR payload size');
    for (let i = 0; i < expected; i++) raw[i] ^= cachedBase.raw[i];
    return raw;
}

self.onmessage = async function (event) {
    try {
        const { bytes, expected, root } = event.data;
        const input = new Uint8Array(bytes);
        const raw = isMarked(input, 'DX') ? await decodeDelta(input, expected, root) : decodeBlob(input, expected);
        self.postMessage(raw, [raw.buffer]);
    } catch (error) {
        console.warn('HD atlas:', error);
        self.postMessage(null);
    }
};
