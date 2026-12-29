// Plays the DS music of Tao's Adventure (SDAT: SSEQ sequences + SBNK instruments + SWAR samples) into WAV.
//   node render.cjs <rom> <sequence id> <out.wav> [loops=2] [fade=8]
// Prints one JSON line: name, seconds, loop points. Software version of Nintendo's sound driver: 192 updates per second,
// tenth-of-a-decibel envelopes, 16 channels (PCM, 6 square, 2 noise). Samples are interpolated (the console does not),
// so the result is cleaner than the hardware but plays the same notes, instruments and volumes.
const fs = require('node:fs'), sdat = require('./sdat.cjs');
const RATE = 48000, UPDATE = RATE * 64 * 2728 / 33513982, SILENCE = -92544;
const db = Array.from({ length: 128 }, (_, x) => x ? Math.max(-723, Math.round(400 * Math.log10(x / 127))) : -32768);
const ATTACK = [0x00, 0x01, 0x05, 0x0E, 0x1A, 0x26, 0x33, 0x3F, 0x49, 0x54, 0x5C, 0x64, 0x6D, 0x74, 0x7B, 0x7F, 0x84, 0x89, 0x8F];
const attack = a => a < 109 ? 255 - a : ATTACK[127 - a];
const fall = r => r === 127 ? 0xFFFF : r === 126 ? 0x3C00 : r < 50 ? 2 * r + 1 : Math.floor(0x1E00 / (126 - r));
const INDEX = [-1, -1, -1, -1, 2, 4, 6, 8], STEP = []; { let s = 7; const t = '7 8 9 10 11 12 13 14 16 17 19 21 23 25 28 31 34 37 41 45 50 55 60 66 73 80 88 97 107 118 130 143 157 173 190 209 230 253 279 307 337 371 408 449 494 544 598 658 724 796 876 963 1060 1166 1282 1411 1552 1707 1878 2066 2272 2499 2749 3024 3327 3660 4026 4428 4871 5358 5894 6484 7132 7845 8630 9493 10442 11487 12635 13899 15289 16818 18500 20350 22385 24623 27086 29794 32767'; STEP.push(...t.split(' ').map(Number)); }

function wave(f, i) {
    if (!f || i >= f.readUInt32LE(0x38)) return null; const o = f.readUInt32LE(0x3C + i * 4); if (!o) return null;
    const type = f[o], loop = f[o + 1] === 1, time = f.readUInt16LE(o + 4), start = f.readUInt16LE(o + 6), len = f.readUInt32LE(o + 8), p = o + 12;
    let n, from, pcm;
    if (type === 0) { n = (start + len) * 4; from = start * 4; pcm = new Float32Array(n); for (let k = 0; k < n; k++) pcm[k] = f.readInt8(p + k) / 128; }
    else if (type === 1) { n = (start + len) * 2; from = start * 2; pcm = new Float32Array(n); for (let k = 0; k < n; k++) pcm[k] = f.readInt16LE(p + k * 2) / 32768; }
    else {
        n = (start + len - 1) * 8; from = Math.max(0, (start - 1) * 8); pcm = new Float32Array(n); let v = f.readInt16LE(p), x = Math.min(88, f[p + 2] & 127);
        for (let k = 0; k < n; k++) { const c = (f[p + 4 + (k >> 1)] >> ((k & 1) * 4)) & 15, s = STEP[x]; let d = s >> 3; if (c & 1) d += s >> 2; if (c & 2) d += s >> 1; if (c & 4) d += s; v = c & 8 ? Math.max(v - d, -32767) : Math.min(v + d, 32767); x = Math.max(0, Math.min(88, x + INDEX[c & 7])); pcm[k] = v / 32768; }
    }
    return { pcm, n, from, loop, time };
}

function render(rom, id, loops = 2, fade = 8) {
    const S = sdat.open(rom), seq = S.seqs[id], bank = S.banks[seq.bank], bk = S.file(bank.file), wars = bank.wars.map(w => w === 0xFFFF || !S.wars[w] ? null : S.file(S.wars[w].file)), cache = new Map(), strange = {};
    const waveOf = (a, i) => { const k = a * 65536 + i; if (!cache.has(k)) cache.set(k, wave(wars[a], i)); return cache.get(k); };
    const instrument = (prog, key) => {
        if (prog >= bk.readUInt32LE(0x38)) return null; const e = bk.readUInt32LE(0x3C + prog * 4); let type = e & 255, o = e >>> 8;
        if (type === 16) { const lo = bk[o], hi = bk[o + 1]; if (key < lo || key > hi) return null; o += 2 + (key - lo) * 12; type = bk.readUInt16LE(o); o += 2; }
        else if (type === 17) { let r = 0; while (r < 8 && key > bk[o + r]) r++; if (r === 8 || !bk[o + r]) return null; o += 8 + r * 12; type = bk.readUInt16LE(o); o += 2; }
        if (type < 1 || type > 3) { if (type) strange['instrument type ' + type] = 1; return null; }
        return { type, wav: bk.readUInt16LE(o), war: bk.readUInt16LE(o + 2), base: bk[o + 4], a: bk[o + 5], d: bk[o + 6], s: bk[o + 7], r: bk[o + 8], pan: bk[o + 9] };
    };
    const f = S.file(seq.file), base = f.readUInt32LE(0x18), code = f.subarray(base), vars = new Int16Array(32).fill(-1); let seed = 12345, tempo = 120, counter = 240, master = 127, tick = 0;
    const random = (lo, hi) => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return lo + Math.floor((seed >>> 16) * (hi - lo + 1) / 65536); };
    const track = pos => ({ pos, wait: 0, note: null, noteWait: true, tie: false, prog: 0, vol: 127, exp: 127, pan: 0, bend: 0, range: 2, trans: 0, prio: 64, porta: false, portaKey: 60, portaTime: 0, sweep: 0, a: 255, d: 255, s: 255, r: 255, depth: 0, speed: 16, mrange: 1, mtype: 0, delay: 0, stack: [], cond: true, channels: new Set(), seen: new Map(), done: false, jump: null });
    const tracks = [track(0)]; tracks.length = 16; const chans = Array.from({ length: 16 }, () => ({ on: false }));
    const ORDER = [[4, 5, 6, 7, 2, 0, 3, 1, 8, 9, 10, 11, 14, 12, 15, 13], [8, 9, 10, 11, 12, 13], [14, 15]];
    const level = c => (c.env >> 7) + db[c.vel];

    function play(t, key, vel, len) {
        key = Math.max(0, Math.min(127, key + t.trans)); let c = null;
        if (t.tie) for (const x of t.channels) if (x.on && x.state !== 3) { c = x; break; }
        if (c) { c.key = key; c.vel = vel; c.length = -1; }
        else {
            const i = instrument(t.prog, key); if (!i) return; const w = i.type === 1 ? waveOf(i.war, i.wav) : null; if (i.type === 1 && !w) return;
            let best = null; for (const n of ORDER[i.type - 1]) { const x = chans[n]; if (!x.on) { best = x; break; } if (!best || x.prio < best.prio || x.prio === best.prio && level(x) < level(best)) best = x; }
            if (best.on && best.prio > t.prio) return; if (best.owner) best.owner.channels.delete(best); c = best;
            Object.assign(c, { on: true, owner: t, type: i.type, wave: w, duty: i.wav & 7, base: i.type === 1 ? i.base : 60, timer: w ? w.time : 8006, key, vel, prio: t.prio, pan: i.pan - 64, env: SILENCE, state: 0, phase: 0, lfsr: 0x7FFF, noise: 1, lfo: 0, wait: 0, length: t.tie ? -1 : len > 0 ? len : -1, atk: attack(t.a < 255 ? t.a & 127 : i.a & 127), dec: fall(t.d < 255 ? t.d & 127 : i.d & 127), sus: db[t.s < 255 ? t.s & 127 : i.s & 127] * 128, rel: fall(t.r < 255 ? t.r & 127 : i.r & 127), gl: 0, gr: 0, fresh: true });
            if (t.r === 255 && i.r === 255) c.length = -1; t.channels.add(c);
        }
        c.sweep = t.sweep + (t.porta ? (t.portaKey - key) * 64 : 0); c.sweepAt = 0; c.auto = t.portaTime !== 0; c.sweepLen = t.portaTime ? (Math.abs(c.sweep) * t.portaTime * t.portaTime) >> 11 : Math.max(0, len); t.portaKey = key; return c;
    }
    const release = c => { c.state = 3; c.prio = 1; };

    function step(t) {
        for (let guard = 0; !t.done && t.wait === 0 && guard < 100000; guard++) {
            if (t.note) { if (t.note.on && t.note.owner === t && t.note.state !== 3) return; t.note = null; }
            if (!t.seen.has(t.pos)) t.seen.set(t.pos, tick);
            let last = null, run = true, cmd = code[t.pos++]; const b = () => code[t.pos++], h = () => { const v = code.readInt16LE(t.pos); t.pos += 2; return v; }, w = () => { const v = code.readUIntLE(t.pos, 3); t.pos += 3; return v; }, vl = () => { let v = 0, x; do { x = b(); v = v * 128 + (x & 127); } while (x & 128); return v; };
            if (cmd === 0xA2) { run = t.cond; cmd = b(); }
            if (cmd === 0xA0) { cmd = b(); last = () => { const lo = h(), hi = h(); return random(lo, hi); }; } else if (cmd === 0xA1) { cmd = b(); last = () => vars[b() & 31]; }
            const B = last || b, H = last || h, V = last || vl;
            if (cmd < 0x80) { const vel = b(), len = V(); if (!run) continue; const c = play(t, cmd, vel & 127, len); if (t.noteWait) { t.wait = len; if (!len && c) t.note = c; } continue; }
            switch (cmd) {
                case 0x80: { const v = V(); if (run) t.wait = v; break; } case 0x81: { const v = V(); if (run) t.prog = v & 127; break; }
                case 0x93: { const n = b() & 15, o = w(); if (run) tracks[n] = track(o); break; }
                case 0x94: { const o = w(), at = t.pos; if (run) { if (o < at && !t.stack.length) t.jump = t.jump || { from: t.seen.get(o) ?? 0, to: tick }; t.pos = o; if (t.jump && o < at) t.last = tick; } break; }
                case 0x95: { const o = w(); if (run && t.stack.length < 3) { t.stack.push({ back: t.pos }); t.pos = o; } break; }
                case 0xC0: { const v = B(); if (run) t.pan = (v & 127) - 64; break; } case 0xC1: { const v = B(); if (run) t.vol = v & 127; break; } case 0xC2: { const v = B(); if (run) master = v & 127; break; }
                case 0xC3: { const v = B(); if (run) t.trans = (v << 24) >> 24; break; } case 0xC4: { const v = B(); if (run) t.bend = (v << 24) >> 24; break; } case 0xC5: { const v = B(); if (run) t.range = v & 255; break; }
                case 0xC6: { const v = B(); if (run) t.prio = 64 + v & 127; break; } case 0xC7: { const v = B(); if (run) t.noteWait = !!v; break; } case 0xC8: { const v = B(); if (run) { t.tie = !!v; for (const c of t.channels) if (c.on) release(c); t.channels.clear(); } break; }
                case 0xC9: { const v = B(); if (run) { t.portaKey = (v & 127) + t.trans; t.porta = true; } break; } case 0xCA: { const v = B(); if (run) t.depth = v & 255; break; } case 0xCB: { const v = B(); if (run) t.speed = v & 255; break; }
                case 0xCC: { const v = B(); if (run) t.mtype = v; break; } case 0xCD: { const v = B(); if (run) t.mrange = v & 255; break; } case 0xCE: { const v = B(); if (run) t.porta = !!v; break; } case 0xCF: { const v = B(); if (run) t.portaTime = v & 255; break; }
                case 0xD0: { const v = B(); if (run) t.a = v & 255; break; } case 0xD1: { const v = B(); if (run) t.d = v & 255; break; } case 0xD2: { const v = B(); if (run) t.s = v & 255; break; } case 0xD3: { const v = B(); if (run) t.r = v & 255; break; }
                case 0xD4: { const v = B(); if (run && t.stack.length < 3) t.stack.push({ loop: t.pos, left: v & 255 }); break; } case 0xD5: { const v = B(); if (run) t.exp = v & 127; break; } case 0xD6: B(); break;
                case 0xE0: { const v = H(); if (run) t.delay = v; break; } case 0xE1: { const v = H(); if (run) tempo = v; break; } case 0xE3: { const v = H(); if (run) t.sweep = v; break; }
                case 0xFC: { const l = t.stack[t.stack.length - 1]; if (!run || !l || l.loop === undefined) break; if (l.left === 0) { t.jump = t.jump || { from: t.seen.get(l.loop), to: tick }; t.pos = l.loop; } else if (--l.left > 0) t.pos = l.loop; else t.stack.pop(); break; }
                case 0xFD: { const l = t.stack.pop(); if (run && l && l.back !== undefined) t.pos = l.back; break; } case 0xFE: h(); break; case 0xFF: if (run) t.done = true; break;
                default:
                    if (cmd >= 0xB0 && cmd <= 0xBD) {
                        const n = b() & 31, v = H(); if (!run) break; const x = vars[n]; switch (cmd) { case 0xB0: vars[n] = v; break; case 0xB1: vars[n] += v; break; case 0xB2: vars[n] -= v; break; case 0xB3: vars[n] *= v; break; case 0xB4: if (v) vars[n] = x / v; break; case 0xB5: vars[n] = v >= 0 ? x << v : x >> -v; break; case 0xB6: vars[n] = v < 0 ? -random(0, -v) : random(0, v); break; case 0xB8: t.cond = x === v; break; case 0xB9: t.cond = x >= v; break; case 0xBA: t.cond = x > v; break; case 0xBB: t.cond = x <= v; break; case 0xBC: t.cond = x < v; break; case 0xBD: t.cond = x !== v; break; }
                    } else { strange['command ' + cmd.toString(16)] = (strange['command ' + cmd.toString(16)] || 0) + 1; t.done = true; }
            }
        }
    }

    const out = [new Float32Array(RATE * 1200), new Float32Array(RATE * 1200)]; let at = 0, clock = 0, end = Infinity, loop = null; const when = []; const songVolume = db[seq.volume];
    const looped = () => { const live = tracks.filter(t => t && (t.jump || !t.done)); return live.length && live.every(t => t.jump) ? live.reduce((a, t) => t.jump.to > a.to ? t.jump : a, live[0].jump) : null; };
    while (at < end && at < RATE * 1190) {
        for (; counter >= 240; counter -= 240) {
            when[tick] = at;
            for (const c of chans) if (c.on) { if (c.length > 0 && --c.length === 0) release(c); if (!c.auto && c.sweepAt < c.sweepLen) c.sweepAt++; }
            for (let i = 0; i < 16; i++) { const t = tracks[i]; if (!t || t.done) continue; if (t.wait > 0) t.wait--; if (t.wait === 0) step(t); }
            tick++;
            if (!loop && (loop = looped())) { const period = loop.to - loop.from; loop.period = period; loop.stop = loop.from + period * loops; }
            if (loop && end === Infinity && tick > loop.stop) end = at + fade * RATE;
        }
        counter += tempo;
        for (const c of chans) {
            if (!c.on) continue;
            if (c.fresh) c.fresh = false; else if (c.auto && c.sweepAt < c.sweepLen) c.sweepAt++;
            if (c.state === 0) { c.env = -((-c.env * c.atk) >> 8); if (c.env === 0) c.state = 1; } else if (c.state === 1) { c.env -= c.dec; if (c.env <= c.sus) { c.env = c.sus; c.state = 2; } } else if (c.state === 3) { c.env -= c.rel; if (c.env <= SILENCE) { c.on = false; c.owner.channels.delete(c); } }
            const t = c.owner; let lfo = 0; if (t.depth) { if (c.wait < t.delay) c.wait++; else { lfo = Math.sin((c.lfo >> 8) / 64 * Math.PI) * 127 * t.depth * t.mrange / 16384; c.lfo = (c.lfo + (t.speed << 6)) & 0x7FFF; } }
            const vol = (c.env >> 7) + db[c.vel] + db[t.vol] + db[t.exp] + db[master] + songVolume + (t.mtype === 1 ? lfo * 60 : 0);
            const pitch = (c.key - c.base) * 64 + (t.bend * t.range >> 1) + (c.sweepLen > 0 ? c.sweep * (c.sweepLen - c.sweepAt) / c.sweepLen : 0) + (t.mtype === 0 ? lfo * 64 : 0);
            const pan = Math.max(0, Math.min(127, 64 + c.pan + t.pan + (t.mtype === 2 ? lfo * 64 : 0))), gain = vol <= -723 ? 0 : Math.pow(10, Math.min(0, vol) / 200);
            c.inc = 16756991 / (c.timer * Math.pow(2, -pitch / 768)) / RATE; c.wl = gain * (1 - pan / 127); c.wr = gain * (pan / 127);
        }
        clock += UPDATE; const n = Math.floor(clock); clock -= n; let any = false;
        for (const c of chans) {
            if (!c.on && !(c.gl > 1e-5 || c.gr > 1e-5) || !c.inc) continue; any = any || c.on; if (!c.on) { c.gl = c.gr = 0; continue; }
            const L = out[0], R = out[1], dl = (c.wl - c.gl) / n, dr = (c.wr - c.gr) / n; let { gl, gr, phase } = c; const w = c.wave;
            for (let k = 0; k < n; k++) {
                let v;
                if (w) {
                    if (phase >= w.n) { if (!w.loop) { c.on = false; c.owner.channels.delete(c); break; } phase = w.from + (phase - w.from) % (w.n - w.from); }
                    const i = Math.floor(phase), x = phase - i, p = w.pcm, wrap = j => j < w.n ? p[j] : w.loop ? p[w.from + (j - w.from) % (w.n - w.from)] : 0;
                    const a = i > 0 ? p[i - 1] : 0, b = p[i], d = wrap(i + 1), e = wrap(i + 2); v = b + .5 * x * (d - a + x * (2 * a - 5 * b + 4 * d - e + x * (3 * (b - d) + e - a)));
                } else if (c.type === 2) { v = 0; for (let q = 0; q < 8; q++) v += ((phase + c.inc * q / 8) & 7) > 6 - c.duty ? .125 : -.125; if (c.duty === 7) v = -1; }
                else { v = c.noise; for (let q = Math.floor(phase + c.inc) - Math.floor(phase); q > 0; q--) { if (c.lfsr & 1) { c.lfsr = (c.lfsr >> 1) ^ 0x6000; c.noise = -1; } else { c.lfsr >>= 1; c.noise = 1; } } }
                gl += dl; gr += dr; L[at + k] += v * gl; R[at + k] += v * gr; phase += c.inc;
            }
            c.gl = gl; c.gr = gr; c.phase = phase;
        }
        at += n; if (end === Infinity && !any && tracks.every(t => !t || t.done)) end = at;
    }
    end = Math.min(end, at); let peak = 0; for (const o of out) for (let i = 0; i < end; i++) peak = Math.max(peak, Math.abs(o[i])); return { name: seq.name, rate: RATE, left: out[0], right: out[1], length: end, peak, loopStart: loop ? when[loop.from] : null, loopEnd: loop ? when[loop.to] : null, fadeFrom: loop ? end - fade * RATE : null, tracks: tracks.filter(Boolean).length, periods: [...new Set(tracks.filter(t => t && t.jump).map(t => t.jump.to - t.jump.from))], strange };
}
module.exports = { render };
if (require.main === module) {
    const [rom, id, file, loops, fade] = process.argv.slice(2), r = render(rom, +id, +(loops || 2), +(fade || 8));
    // One gain for every track keeps their relative loudness; the peaks are handled by the caller.
    const n = r.length, b = Buffer.alloc(44 + n * 8); b.write('RIFF', 0); b.writeUInt32LE(36 + n * 8, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(3, 20); b.writeUInt16LE(2, 22); b.writeUInt32LE(r.rate, 24); b.writeUInt32LE(r.rate * 8, 28); b.writeUInt16LE(8, 32); b.writeUInt16LE(32, 34); b.write('data', 36); b.writeUInt32LE(n * 8, 40);
    for (let i = 0; i < n; i++) { let g = 1; if (r.fadeFrom !== null && i > r.fadeFrom) g = 1 - (i - r.fadeFrom) / (n - r.fadeFrom); b.writeFloatLE(r.left[i] * g, 44 + i * 8); b.writeFloatLE(r.right[i] * g, 48 + i * 8); }
    fs.writeFileSync(file, b); console.log(JSON.stringify({ id: +id, name: r.name, seconds: +(n / r.rate).toFixed(2), loopStart: r.loopStart === null ? null : +(r.loopStart / r.rate).toFixed(4), loopEnd: r.loopEnd === null ? null : +(r.loopEnd / r.rate).toFixed(4), peak: +r.peak.toFixed(3), tracks: r.tracks, periods: r.periods, strange: r.strange }));
}
