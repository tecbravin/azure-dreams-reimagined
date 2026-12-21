"use strict";

// Only opaque scene atlas pages can lose the top mip. The remaining BC1 bytes are copied verbatim.
const atlas = /^Town\/(?:InteriorObjects\/[^/]+\/page_\d+_clut_\d+|BuildingExteriors\/[a-f0-9]{64})$/;
const topMipBytes = 1024 * 1024 / 2;
const reducedBytes = 174776;

function eligible(fields) {
    return fields && atlas.test(fields[0]) && fields[1] === '1024' && fields[2] === '1024' &&
        fields[3] === '1' && fields[4] === '2' && fields[7] === '1';
}

function color565(value, channel) {
    if (channel === 0) return (value >>> 11) * 255 / 31;
    if (channel === 1) return (value >>> 5 & 63) * 255 / 63;
    return (value & 31) * 255 / 31;
}

function channelAt(raw, offset, size, x, y, channel) {
    const block = offset + ((y >>> 2) * (size >>> 2) + (x >>> 2)) * 8;
    const a = raw.readUInt16LE(block), b = raw.readUInt16LE(block + 2);
    const index = raw[block + 4 + (y & 3)] >>> ((x & 3) * 2) & 3;
    const p = color565(a, channel), q = color565(b, channel);
    if (index === 0) return p;
    if (index === 1) return q;
    if (a > b) return index === 2 ? (2 * p + q) / 3 : (p + 2 * q) / 3;
    return index === 2 ? (p + q) / 2 : 0;
}

function bilinear(raw, offset, size, x, y, channel) {
    const ix = Math.floor(x), iy = Math.floor(y);
    const fx = x - ix, fy = y - iy;
    const a = channelAt(raw, offset, size, ix, iy, channel);
    const b = channelAt(raw, offset, size, ix + 1, iy, channel);
    const c = channelAt(raw, offset, size, ix, iy + 1, channel);
    const d = channelAt(raw, offset, size, ix + 1, iy + 1, channel);
    return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
}

function trimAtlas(raw, name = 'unknown atlas') {
    const expectedBytes = topMipBytes + reducedBytes;

    // A previous pass may have written the gzip before updating aliases.txt.
    if (raw.length === reducedBytes) return { alreadyReduced: true };
    if (raw.length !== expectedBytes) {
        return {
            data: null,
            mean: null,
            above12: null,
            reason: `Unexpected 1024 BC1 mip chain for ${name}: ` +
                `${raw.length} bytes, expected ${expectedBytes}`
        };
    }

    // At 512 px the trilinear reference uses the existing 512 mip. Stress test at
    // 640 px equivalent (80 px for an eighth-width tile), where the top mip contributes.
    const weight = Math.log2(640 / 512);
    const samples = 96 * 96 * 3;
    let sum = 0, visible = 0;
    for (let y = 0; y < 96; y++) {
        for (let x = 0; x < 96; x++) {
            const px = (x + 0.5 + (y % 5 - 2) * 0.067) * 512 / 96 - 0.5;
            const py = (y + 0.5 + (x % 7 - 3) * 0.05) * 512 / 96 - 0.5;
            for (let c = 0; c < 3; c++) {
                const full = bilinear(raw, 0, 1024, px * 2 + 0.5, py * 2 + 0.5, c);
                const mip = bilinear(raw, topMipBytes, 512, px, py, c);
                const error = Math.abs(full - mip) * weight;
                sum += error;
                if (error > 12) visible++;
            }
        }
    }
    const mean = sum / samples;
    const above12 = visible / samples;
    return { data: mean <= 3 && above12 <= 0.035 ? raw.subarray(topMipBytes) : null, mean, above12 };
}

module.exports = { eligible, trimAtlas };
