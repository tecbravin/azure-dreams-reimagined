// Reads the DS sound archive (SDAT) inside a ROM: names, sequences, banks, wave archives, streams, players.
const fs = require('node:fs');
exports.open = rom => {
    const all = fs.readFileSync(rom); const at = all.indexOf(Buffer.from('SDAT\xff\xfe', 'latin1')); if (at < 0) throw Error('no SDAT');
    const d = all.subarray(at, at + all.readUInt32LE(at + 8)); const u8 = o => d[o], u16 = o => d.readUInt16LE(o), u32 = o => d.readUInt32LE(o);
    const [symb, , info, , fat] = [0, 1, 2, 3, 4].map(i => u32(0x10 + i * 4));
    const text = o => { let e = o; while (d[e]) e++; return d.toString('latin1', o, e); };
    const list = (base, k) => { const r = base + u32(base + 8 + k * 4), n = u32(r), out = []; for (let i = 0; i < n; i++) { const p = u32(r + 4 + i * 4); out.push(p ? base + p : 0); } return out; };
    const file = id => { const e = fat + 12 + id * 16; return d.subarray(u32(e), u32(e) + u32(e + 4)); };
    const names = k => symb ? list(symb, k).map(o => o ? text(o) : '') : []; const nm = [0, 2, 3, 4, 7].reduce((a, k) => (a[k] = names(k), a), {});
    const seqs = list(info, 0).map((o, i) => o && { id: i, name: nm[0][i], file: u16(o), bank: u16(o + 4), volume: u8(o + 6), player: u8(o + 9) });
    const banks = list(info, 2).map((o, i) => o && { id: i, name: nm[2][i], file: u16(o), wars: [0, 1, 2, 3].map(k => u16(o + 4 + k * 2)) });
    const wars = list(info, 3).map((o, i) => o && { id: i, name: nm[3][i], file: u16(o) });
    const strms = list(info, 7).map((o, i) => o && { id: i, name: nm[7][i], file: u16(o), volume: u8(o + 4) });
    return { seqs, banks, wars, strms, players: nm[4], file };
};
if (require.main === module) { const s = exports.open(process.argv[2]); console.log('players', s.players.join(' ')); for (const q of s.seqs) if (q) console.log('seq', q.id, q.name, 'bank', q.bank, s.banks[q.bank]?.name, 'vol', q.volume, 'player', q.player, s.file(q.file).length, 'bytes'); for (const q of s.strms) if (q) { const f = s.file(q.file); console.log('strm', q.id, q.name, 'type', f[0x18], 'loop', f[0x19], 'ch', f[0x1a], 'rate', f.readUInt16LE(0x1c), 'samples', f.readUInt32LE(0x24)); } }
