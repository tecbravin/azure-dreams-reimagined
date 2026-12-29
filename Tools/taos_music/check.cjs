// Checks the player on given sequences: the second pass must repeat the first one, and the notes must sit on the
// equal-tempered scale (A = 440 Hz).   node check.cjs <rom> <id> [id...]
const { render } = require('./render.cjs'); const [rom, ...ids] = process.argv.slice(2);
for (const id of ids) {
    const r = render(rom, +id, 2, 1), line = { id: +id, name: r.name, periods: r.periods, strange: r.strange };
    if (r.loopStart !== null) { let a = 0, b = 0, d = 0; const p = r.loopEnd - r.loopStart, win = r.rate / 20 | 0, ea = [], eb = [];
        for (let i = r.loopStart + 5 * r.rate; i + win < r.loopEnd && i + p + win < r.length; i += win) { let x = 0, y = 0; for (let k = 0; k < win; k++) { x += r.left[i + k] ** 2; y += r.left[i + p + k] ** 2; } ea.push(Math.sqrt(x)); eb.push(Math.sqrt(y)); }
        const m = v => v.reduce((s, x) => s + x, 0) / v.length, ma = m(ea), mb = m(eb); for (let i = 0; i < ea.length; i++) { a += (ea[i] - ma) ** 2; b += (eb[i] - mb) ** 2; d += (ea[i] - ma) * (eb[i] - mb); } line.repeat = +(d / Math.sqrt(a * b)).toFixed(3); }
    // tuning: strongest spectral peaks (parabolic interpolation) folded to cents from the nearest semitone
    const N = 32768, hist = new Float64Array(20), T = Float32Array.from({ length: N }, (_, i) => .5 - .5 * Math.cos(2 * Math.PI * i / N));
    for (let s = 2 * r.rate; s + N < Math.min(r.length, 40 * r.rate); s += 2 * r.rate) { const re = new Float64Array(N), im = new Float64Array(N); for (let i = 0; i < N; i++) re[i] = (r.left[s + i] + r.right[s + i]) * T[i];
        for (let i = 1, j = 0; i < N; i++) { let q = N >> 1; for (; j & q; q >>= 1) j ^= q; j ^= q; if (i < j) [re[i], re[j]] = [re[j], re[i]]; }
        for (let l = 2; l <= N; l <<= 1) { const g = -2 * Math.PI / l; for (let k = 0; k < l / 2; k++) { const c = Math.cos(g * k), z = Math.sin(g * k); for (let i = k; i < N; i += l) { const o = i + l / 2, x = re[o] * c - im[o] * z, y = re[o] * z + im[o] * c; re[o] = re[i] - x; im[o] = im[i] - y; re[i] += x; im[i] += y; } } }
        const M = i => Math.log(re[i] * re[i] + im[i] * im[i] + 1e-12), pk = []; for (let i = 140; i < 1400; i++) if (M(i) > M(i - 1) && M(i) > M(i + 1)) pk.push([M(i), i]); pk.sort((x, y) => y[0] - x[0]);
        for (const [m, i] of pk.slice(0, 8)) { const x = M(i - 1), y = M(i + 1), f = (i + .5 * (x - y) / (x - 2 * m + y)) * r.rate / N, c = 1200 * Math.log2(f / 440); hist[Math.floor((((c + 50) % 100) + 100) % 100 / 5)] += Math.exp(m / 2); } }
    const total = hist.reduce((a, b) => a + b, 0); line.within15cents = +(hist.slice(7, 13).reduce((a, b) => a + b, 0) / total).toFixed(2); if (process.env.HIST) line.cents = [...hist].map(x => Math.round(x / total * 100)).join(" "); console.log(JSON.stringify(line));
}
