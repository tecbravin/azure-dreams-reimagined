"""Packs the HD sheets of the townspeople: the drawings move together and the empty margin of every cell disappears.

Same rules as pack_monster_atlases.py: the bank JSON is NOT touched (it keeps the grid the art tools work on), the packed
sheet has its own size in hd_streamed.txt, and <bank>_Pack.txt next to the JSON says where every frame went
(ResidentAtlasPack in HdAtlasPack.cs reads it only when the sheet is not the grid size, so a tool that writes a grid
sheet again simply undoes the packing). No picture is recompressed: whole DXT blocks are copied (mips 0-2).

  python Tools/pack_resident_atlases.py [bank ...] --install   (without --install: measure and check only)
  python Tools/pack_resident_atlases.py [bank ...] --unpack    grid sheets again (before a tool that READS the .bytes)
Run it again with --install after any tool that installs a resident sheet; packed sheets are skipped.
"""
import gzip
import json
import sys
from multiprocessing import Pool

import numpy as np

import pack_monster_atlases as P

E, STEP, PAD = P.E, P.STEP, P.PAD
BLOBS = P.ROOT / 'Assets/AzureDreams/Resources/BaseGameData/Town/Residents'
BANKS = P.ROOT / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents'
SKIP = set()  # Koh's bath draws kiku and narder itself and reads the pack too (HomeBathRoom)


def up(n):
    return -(-n // STEP) * STEP


def bank(name):
    path = BANKS / f'{name}.json'
    if not path.exists():
        return None
    d = json.loads(path.read_text(encoding='utf-8-sig'))
    c, cols, n = d['cellSize'], d['columns'], d['frameCount']
    return c, cols, n, c * cols, c * -(-n // cols)


def chain(w, h):
    return sum((x + 3) // 4 * ((y + 3) // 4) * 16 for x, y in P.sizes(w, h))


def pad(raw, w, h):
    """The sheet with empty blocks up to a multiple of STEP (above and to the right: rows are bottom-up)."""
    old, out = P.split(raw, w, h, 16), []
    for k, (a, b) in enumerate(P.sizes(up(w), up(h))):
        lv = np.zeros(((b + 3) // 4, (a + 3) // 4, 16), np.uint8)
        if k < len(old):
            m, n = min(lv.shape[0], old[k].shape[0]), min(lv.shape[1], old[k].shape[1])
            lv[:m, :n] = old[k][:m, :n]
        out.append(lv.tobytes())
    return b''.join(out)


def rects(raw, w, h, c, cols, n):
    """Drawn part of every cell with 4 spare px around it, bottom-up: x, y, width, height, place in the cell."""
    alpha = P.decode(P.split(raw, w, h, 16)[0], w, h)[..., 3] > 0
    out = []
    for i in range(n):
        x, y = i % cols * c, h - (i // cols + 1) * c
        cell = alpha[y:y + c, x:x + c]
        if not cell.any():
            out.append((x, y, 4, 4, 0, 0))
            continue
        ys, xs = np.flatnonzero(cell.any(1)), np.flatnonzero(cell.any(0))
        x0, y0 = max(0, xs[0] - 4), max(0, ys[0] - 4)
        x1, y1 = min(c, xs[-1] + 5), min(c, ys[-1] + 5)
        out.append(tuple(int(v) for v in (x + x0, y + y0, x1 - x0, y1 - y0, x0, y0)))
    return out


def work(job):
    name, info, install = job
    b = bank(name)
    if not b or name in SKIP:
        return name, 'kept as a grid', None
    c, cols, n, w, h = b
    W0, H0 = int(info[1]), int(info[2])
    path = BLOBS / f'{name}.bytes'
    blob = path.read_bytes()
    raw = gzip.decompress(blob)
    # The file itself says what it is: an art tool may write a grid sheet again and leave the packed size in the list.
    if W0 < w or H0 < h:
        if len(raw) == chain(W0, H0) and len(raw) != chain(w, h):
            return name, 'already packed', None
        W0, H0 = w, h
    if info[3] != '1' or len(raw) != chain(W0, H0):
        return name, 'NOT PACKED: size does not match its bank', None
    fr = rects(raw, W0, H0, c, cols, n)
    big, w1, h1 = pad(raw, W0, H0), up(W0), up(H0)
    d = {'frameRects': [dict(zip(('x', 'y', 'width', 'height'), r)) for r in fr]}
    W, H, moves, to = P.plan(d, w1, h1)
    if W * H >= W0 * H0:
        return name, 'nothing to gain', None
    new = P.move(big, w1, h1, W, H, 16, STEP, moves)
    assert P.same(big, new, w1, h1, W, H, 16, 1, d, to), name + ' changed'
    packed = gzip.compress(new, 9, mtime=0)
    if install:
        path.write_bytes(packed)
        rows = ['%d %d %d %d %d %d' % (x, y, r[2], r[3], r[4], r[5]) for r, (x, y) in zip(fr, to)]
        (BANKS / f'{name}_Pack.txt').write_text(f'{W} {H} {c}\n' + '\n'.join(rows) + '\n', encoding='ascii', newline='\n')
    return name, None, (W, H, len(raw), len(new), len(blob), len(packed))


def restore(job):
    name, info, _ = job
    b, pack = bank(name), BANKS / f'{name}_Pack.txt'
    if not b or not pack.exists():
        return name, 'not packed', None
    c, cols, n, w, h = b
    rows = [tuple(map(int, r.split())) for r in pack.read_text().split('\n') if r]
    W, H, _ = rows[0]
    if (int(info[1]), int(info[2])) != (W, H):
        return name, 'already a grid', None
    path = BLOBS / f'{name}.bytes'
    raw = gzip.decompress(path.read_bytes())
    if len(raw) == chain(w, h) != chain(W, H):  # grid sheet with the packed size in the list
        return name, None, (w, h, 0, 0, 0, 0)
    old = P.split(raw, W, H, 16)
    out, prev = [], None
    for k, (a, bh) in enumerate(P.sizes(w, h)):
        f = 1 << k
        if STEP // f >= 4:
            lv = np.zeros(((bh + 3) // 4, (a + 3) // 4, 16), np.uint8)
            q = 4 * f
            for i, r in enumerate(rows[1:]):
                dx, dy = i % cols * c + r[4] - r[0], h - (i // cols + 1) * c + r[5] - r[1]
                assert dx % q == 0 and dy % q == 0, name
                x0, y0 = r[0] // q, r[1] // q
                x1 = min(-(-(r[0] + r[2]) // q), lv.shape[1] - dx // q, old[k].shape[1])
                y1 = min(-(-(r[1] + r[3]) // q), lv.shape[0] - dy // q, old[k].shape[0])
                lv[y0 + dy // q:y1 + dy // q, x0 + dx // q:x1 + dx // q] = old[k][y0:y1, x0:x1]
            prev = P.decode(lv, a, bh)
        else:
            prev = E.downsample(prev)
            lv = P.encode(prev, 16)
        out.append(lv.tobytes())
    path.write_bytes(gzip.compress(b''.join(out), 9, mtime=0))
    return name, None, (w, h, 0, sum(map(len, out)), 0, 0)


def require_grid(name):
    """For tools that read or patch the installed sheet cell by cell."""
    b, blob = bank(name), BLOBS / f'{name}.bytes'
    if b and blob.exists() and (BANKS / f'{name}_Pack.txt').exists() and len(gzip.decompress(blob.read_bytes())) != chain(b[3], b[4]):
        raise SystemExit(f'{name} is packed: run "python Tools/pack_resident_atlases.py {name} --unpack" first, and --install after')


def main():
    names = [a for a in sys.argv[1:] if not a.startswith('--')]
    names = [n if (BLOBS / f'{n}.bytes').exists() else 'Retail/' + n for n in names]
    names = names or sorted(p.relative_to(BLOBS).as_posix()[:-6] for p in BLOBS.rglob('*.bytes'))
    install, unpack = '--install' in sys.argv, '--unpack' in sys.argv
    nl, rows = P.manifest()
    by = {r[0]: r for r in rows}
    jobs = [(n, by['Town/Residents/' + n], install) for n in names if 'Town/Residents/' + n in by]
    total = np.zeros(4)
    with Pool(min(6, len(jobs))) as pool:
        for name, why, res in pool.imap_unordered(restore if unpack else work, jobs):
            if not res:
                print(name, why)
                continue
            total += res[2:]
            r = by['Town/Residents/' + name]
            if install or unpack:
                r[1], r[2] = str(res[0]), str(res[1])
                side = E.INFO / f'Town/Residents/{name}.dxt5z.info'
                if side.exists():
                    s = side.read_text().split('\t')
                    s[0], s[1] = r[1], r[2]
                    side.write_text('\t'.join(s))
                E.MANIFEST.write_bytes(nl.join('\t'.join(x) for x in rows).encode('utf-8'))
    print('%d sheets, GPU %.0f -> %.0f MB, download %.1f -> %.1f MB' % (len(jobs), *(total / 1e6)))


if __name__ == '__main__':
    main()
