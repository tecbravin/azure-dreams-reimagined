"""Packs the HD monster sheets: the frames move together and the empty two thirds of every grid cell disappear.

The art JSON (Reimagined/Monsters/HD/<Name>.json) is NOT touched: it keeps the grid the art tools work on. The packed
sheet has its own size in hd_streamed.txt and <Name>_Pack.txt says where each frame went (HdAtlasPack.cs reads it only
when the sheet is not the grid size, so a tool that writes a grid sheet again simply undoes the packing).

No picture is recompressed: whole DXT blocks are copied. Frames move by multiples of 16 px together with PAD px around
them, so mips 0-2 of the sheet (0-1 of its half-size mask) are byte-identical; the smaller mips are rebuilt from the old
ones. PAD covers the 14 px that ActorSpriteDepth's volume shading reads outside the silhouette.

  python Tools/pack_monster_atlases.py [Name ...] --install   (without --install: measure and check only)
  python Tools/pack_monster_atlases.py [Name ...] --unpack    grid sheets again (before a tool that READS the .dxt5z)
Run it again after any tool that installs a monster sheet; packed sheets are skipped.
"""
import gzip
import json
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_streamed_hd_art as E

ROOT = Path(__file__).resolve().parents[1]
J = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
BASE = ROOT / 'Assets/AzureDreams/Resources/BaseGameData/Monsters/HD'
STEP, PAD, LIMIT = 16, 20, 4096


def blob_path(name):
    base = BASE / f'{name}.bytes'
    return base if base.exists() else E.OUT / f'Monsters/HD/{name}.dxt5z'


def manifest():
    raw = E.MANIFEST.read_bytes().decode('utf-8')
    nl = '\r\n' if '\r\n' in raw else '\n'
    return nl, [r.split('\t') for r in raw.split(nl)]


def sizes(w, h):
    out = [(w, h)]
    while w > 1 or h > 1:
        w, h = max(1, w // 2), max(1, h // 2)
        out.append((w, h))
    return out


def split(raw, w, h, unit):
    out, at = [], 0
    for a, b in sizes(w, h):
        bw, bh = (a + 3) // 4, (b + 3) // 4
        n = bw * bh * unit
        out.append(np.frombuffer(raw, np.uint8, n, at).reshape(bh, bw, unit))
        at += n
    assert at == len(raw), (at, len(raw))
    return out


def decode(b, w, h):
    """DXT5 (16 bytes) or DXT1 (8, opaque masks) level -> (h, w, 4) uint8."""
    bh, bw, unit = b.shape
    f = b.reshape(-1, unit)
    n = len(f)
    c = f[:, -8:]
    e = c[:, :4].copy().view('<u2').astype(int)
    idx = c[:, 4:].copy().view('<u4')
    p = np.stack([(e >> 11) * 255 // 31, (e >> 5 & 63) * 255 // 63, (e & 31) * 255 // 31], -1)
    a, z = p[:, 0], p[:, 1]
    pal = np.stack([a, z, (2 * a + z) // 3, (a + 2 * z) // 3], 1)
    pick = (idx >> (2 * np.arange(16, dtype=np.uint32))) & 3
    px = np.full((n, 16, 4), 255, np.uint8)
    px[..., :3] = np.take_along_axis(pal, pick[..., None].astype(int), 1)
    if unit == 16:
        a0, a1 = f[:, 0].astype(int), f[:, 1].astype(int)
        bits = np.zeros(n, np.uint64)
        for k in range(6):
            bits |= f[:, 2 + k].astype(np.uint64) << np.uint64(8 * k)
        ai = ((bits[:, None] >> (np.uint64(3) * np.arange(16, dtype=np.uint64))) & np.uint64(7)).astype(int)
        eight = [a0, a1] + [((6 - i) * a0 + (1 + i) * a1) // 7 for i in range(6)]
        six = [a0, a1] + [((4 - i) * a0 + (1 + i) * a1) // 5 for i in range(4)] + [a0 * 0, a0 * 0 + 255]
        px[..., 3] = np.take_along_axis(np.where((a0 > a1)[:, None], np.stack(eight, 1), np.stack(six, 1)), ai, 1)
    return px.reshape(bh, bw, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(bh * 4, bw * 4, 4)[:h, :w]


def encode(img, unit):
    data = np.frombuffer(E.encode_level(np.ascontiguousarray(img)), np.uint8).reshape(-1, 16)
    if unit == 8:
        c = data[:, 8:].copy()
        e = c[:, :4].copy().view('<u2')
        i = c[:, 4:].copy().view('<u4').reshape(-1)
        assert (e[:, 0] >= e[:, 1]).all()
        i[e[:, 0] == e[:, 1]] = 0
        c[:, 4:] = i.reshape(-1, 1).view(np.uint8).reshape(-1, 4)
        data = c
    return data.reshape((img.shape[0] + 3) // 4, (img.shape[1] + 3) // 4, unit)


def move(raw, w, h, W, H, unit, step, moves):
    """moves = [(from x, y, width, height, to x, y)] in texels of this sheet, all multiples of step."""
    old, out, prev = split(raw, w, h, unit), [], None
    for k, (a, b) in enumerate(sizes(W, H)):
        f = 1 << k
        if step // f >= 4:  # whole blocks
            lv = np.zeros(((b + 3) // 4, (a + 3) // 4, unit), np.uint8)
            q = 4 * f
            for x, y, n, m, X, Y in moves:
                lv[Y // q:(Y + m) // q, X // q:(X + n) // q] = old[k][y // q:(y + m) // q, x // q:(x + n) // q]
        else:
            if step // f >= 1:  # whole texels
                src = decode(old[k], *sizes(w, h)[k])
                img = np.zeros((b, a, 4), np.uint8)
                img[..., 3] = 255 if unit == 8 else 0
                for x, y, n, m, X, Y in moves:
                    img[Y // f:(Y + m) // f, X // f:(X + n) // f] = src[y // f:(y + m) // f, x // f:(x + n) // f]
            else:
                img = E.downsample(prev)
            prev = img
            lv = encode(img, unit)
        out.append(lv.tobytes())
    return b''.join(out)


def skyline(boxes, W):
    sky, top, pos = np.zeros(W, int), 0, []
    for w, h in boxes:
        tops = np.lib.stride_tricks.sliding_window_view(sky, w).max(1)
        x = int(tops.argmin())
        y = int(tops[x])
        sky[x:x + w] = y + h
        top = max(top, y + h)
        pos.append((x, y))
    return top, pos


def window(r, w, h):
    x0, y0 = max(0, r[0] - PAD) // STEP * STEP, max(0, r[1] - PAD) // STEP * STEP
    x1 = min(w, -(-(r[0] + r[2] + PAD) // STEP) * STEP)
    y1 = min(h, -(-(r[1] + r[3] + PAD) // STEP) * STEP)
    return x0, y0, x1 - x0, y1 - y0


def holds(o, q):
    return o[0] <= q[0] and o[1] <= q[1] and o[0] + o[2] >= q[0] + q[2] and o[1] + o[3] >= q[1] + q[3]


def plan(d, w, h):
    assert w % STEP == 0 and h % STEP == 0, (w, h)
    rects = [(r['x'], r['y'], r['width'], r['height']) for r in d['frameRects']]
    wins = sorted({window(r, w, h) for r in rects})
    keep = [q for q in wins if not any(o != q and holds(o, q) for o in wins)]
    best = None
    for order in (lambda q: (-q[3], -q[2]), lambda q: (-q[2] * q[3],), lambda q: (-max(q[2], q[3]), -q[3])):
        ks = sorted(keep, key=order)
        boxes = [(q[2] // STEP, q[3] // STEP) for q in ks]
        for W in range(max(64, max(b[0] for b in boxes)), LIMIT // STEP + 1, 4):
            top, pos = skyline(boxes, W)
            score = (W * top, max(W, top))
            if top * STEP <= LIMIT and (best is None or score < best[0]):
                best = (score, W * STEP, top * STEP, ks, pos)
    _, W, H, ks, pos = best
    moves = [(*q, x * STEP, y * STEP) for q, (x, y) in zip(ks, pos)]
    to = []
    for r in rects:
        q = window(r, w, h)
        m = next(m for m in moves if holds(m, q))
        to.append((r[0] - m[0] + m[4], r[1] - m[1] + m[5]))
    return W, H, moves, to


def same(old, new, w, h, W, H, unit, half, d, to):
    """Every frame with PAD texels around it, decoded: identical in the copied mips."""
    a, b = split(old, w, h, unit), split(new, W, H, unit)
    for k in range(2 if half == 2 else 3):
        f = half << k
        A, B = decode(a[k], *sizes(w, h)[k]), decode(b[k], *sizes(W, H)[k])
        for r, (X, Y) in zip(d['frameRects'], to):
            left, low = min(PAD, r['x']), min(PAD, r['y'])
            n = min(r['x'] + r['width'] + PAD, w * half) - r['x'] + left
            m = min(r['y'] + r['height'] + PAD, h * half) - r['y'] + low
            # floor/ceil from the old position; the shift is a whole number of texels at this mip
            x0, y0 = (r['x'] - left) // f, (r['y'] - low) // f
            x1, y1 = -(-(r['x'] - left + n) // f), -(-(r['y'] - low + m) // f)
            assert (X - r['x']) % f == 0 and (Y - r['y']) % f == 0
            sx, sy = (X - r['x']) // f, (Y - r['y']) // f
            if not np.array_equal(A[y0:y1, x0:x1], B[y0 + sy:y1 + sy, x0 + sx:x1 + sx]):
                return False
    return True


def parts(name, info, minfo):
    for n, i, half in ((name, info, 1), (f'{name}_VariantMask', minfo, 2)):
        if i is not None:
            yield n, i, half, 8 if len(i) > 7 and i[7] == '1' else 16


def layout(name):
    d = json.loads((J / f'{name}.json').read_text(encoding='utf-8'))
    return d, d['cellSize'] * d['columns'], d['cellSize'] * d['rows']


def work(job):
    name, info, minfo, install = job
    d, w, h = layout(name)
    if (int(info[1]), int(info[2])) != (w, h):
        return name, None
    W, H, moves, to = plan(d, w, h)
    res, write = {}, []
    for n, i, half, unit in parts(name, info, minfo):
        path = blob_path(n)
        blob = path.read_bytes()
        raw = gzip.decompress(blob)
        iw, ih = int(i[1]), int(i[2])
        assert (iw * half, ih * half) == (w, h) and i[3] == '1', (n, i)
        new = move(raw, iw, ih, W // half, H // half, unit, STEP // half, [tuple(v // half for v in m) for m in moves])
        assert same(raw, new, iw, ih, W // half, H // half, unit, half, d, to), n + ' changed'
        packed = gzip.compress(new, 9, mtime=0)
        res[n] = (W // half, H // half, len(raw), len(new), len(blob), len(packed))
        write.append((path, packed))
    if install:
        for path, packed in write:
            path.write_bytes(packed)
        text = f'{W} {H}\n' + '\n'.join('%d %d' % p for p in to) + '\n'
        (J / f'{name}_Pack.txt').write_text(text, encoding='ascii', newline='\n')
    return name, res


def restore(job):
    name, info, minfo = job
    d, w, h = layout(name)
    pack = J / f'{name}_Pack.txt'
    if (int(info[1]), int(info[2])) == (w, h) or not pack.exists():
        return name, None
    rows = [tuple(map(int, r.split())) for r in pack.read_text().split('\n') if r]
    W, H = rows[0]
    assert (int(info[1]), int(info[2])) == (W, H), name
    moves = []
    for r, (X, Y) in zip(d['frameRects'], rows[1:]):
        q = window((r['x'], r['y'], r['width'], r['height']), w, h)
        moves.append((q[0] - r['x'] + X, q[1] - r['y'] + Y, q[2], q[3], q[0], q[1]))
    res = {}
    for n, i, half, unit in parts(name, info, minfo):
        path = blob_path(n)
        new = move(gzip.decompress(path.read_bytes()), W // half, H // half, w // half, h // half, unit, STEP // half,
                   [tuple(v // half for v in m) for m in moves])
        path.write_bytes(gzip.compress(new, 9, mtime=0))
        res[n] = (w // half, h // half, 0, len(new), 0, 0)
    return name, res


def require_grid(name):
    """For tools that read or patch the installed sheet cell by cell."""
    d, w, h = layout(name)
    row = next(r for r in manifest()[1] if r[0] == 'Monsters/HD/' + name)
    if (int(row[1]), int(row[2])) != (w, h):
        raise SystemExit(f'{name} is packed: run "python Tools/pack_monster_atlases.py {name} --unpack" first, and --install after')


def main():
    names = [a for a in sys.argv[1:] if not a.startswith('--')] or sorted(p.stem for p in J.glob('*.json'))
    install, unpack = '--install' in sys.argv, '--unpack' in sys.argv
    nl, rows = manifest()
    by = {r[0]: r for r in rows}
    key = lambda n: by.get('Monsters/HD/' + n)
    total = np.zeros(4)
    jobs = [(n, key(n), key(n + '_VariantMask')) + (() if unpack else (install,)) for n in names]
    with Pool(min(6, len(jobs))) as pool:
        for name, res in pool.imap_unordered(restore if unpack else work, jobs):
            if not res:
                print(name, 'skipped')
                continue
            for n, (W, H, *b) in res.items():
                total += b
                r = key(n)
                print(f'{n}: {r[1]}x{r[2]} -> {W}x{H}')
                if install or unpack:
                    r[1], r[2] = str(W), str(H)
                    side = E.INFO / f'Monsters/HD/{n}.dxt5z.info'
                    if side.exists():
                        s = side.read_text().split('\t')
                        s[0], s[1] = str(W), str(H)
                        side.write_text('\t'.join(s))
            if install or unpack:  # after each monster, so an interrupted run leaves matching files
                E.MANIFEST.write_bytes(nl.join('\t'.join(r) for r in rows).encode('utf-8'))
    print('GPU %.0f -> %.0f MB, download %.1f -> %.1f MB' % tuple(total / 1e6))


if __name__ == '__main__':
    main()
