"""Packs grid sheets that Unity imports as PNG (Koh's Redesigned banks, the Pulunpa's leap and the
Classic monster sheets of Monsters/RetailActions, Monsters/Community and the racetrack): the drawings
move together and the empty part of every cell disappears.

Same rules as pack_resident_atlases.py: the layout JSON and the code keep thinking in cells, and <sheet>_Pack.txt says
where every drawing went (ResidentAtlasPack in HdAtlasPack.cs reads it only when the sheet is not the grid size, so a
tool that writes a grid sheet again simply undoes the packing). Not one pixel of a drawing changes, and drawings move by
whole 4x4 blocks (16 px for sheets with mipmaps), so the GPU compression sees the same blocks as before.
The Aura Bike was measured and left alone (its sheet would only shrink to 81%).

  python Tools/pack_sheets.py [name ...] --install   (without --install: measure and check only)
  python Tools/pack_sheets.py [name ...] --unpack    grid sheets again (before a tool that READS the PNG)
Run it again with --install after any tool that installs one of these sheets; packed sheets are skipped.
The grid files of the first packing are in ../Old Files/Sheets with empty cells 2026-12-30.
"""
import shutil
import sys

import numpy as np
from PIL import Image

import pack_monster_atlases as P

RES = P.ROOT / 'Assets/AzureDreams/Resources'
OLD = P.ROOT.parent / 'Old Files/Sheets with empty cells 2026-12-30'
R = 'Reimagined/Tower/KohActionsHD/'
# sheet: cell, columns, rows, mipmaps. bath.png stays a grid (HomeBathRoom cuts its cells itself).
SHEETS = {
    'Reimagined/Tower/KohLocomotion': (192, 17, 8, False),
    R + 'attack': (192, 3, 5, False), R + 'bag': (192, 8, 2, False), R + 'dining': (240, 8, 5, False),
    R + 'hit': (192, 9, 5, False), R + 'lift': (192, 19, 5, False), R + 'return': (192, 6, 5, False),
    R + 'rider': (288, 8, 2, False), R + 'sand': (192, 8, 1, False), R + 'sleep': (192, 8, 5, False),
    R + 'swimming': (192, 7, 5, False), R + 'swimsuit': (192, 17, 5, False), R + 'warming': (192, 16, 3, False),
    'Reimagined/Monsters/NativeEffects/PulunpaCollarJack': (512, 7, 5, True),
}


def indexed():
    """The Classic monster sheets (red = palette index): five rows, square cells."""
    for f in [*sorted((RES / 'Monsters/RetailActions').glob('*.png')), *sorted((RES / 'Monsters/Community').glob('*.png')),
              RES / 'Town/Racetrack/NyuelIndexed.png']:
        txt = f.with_name(f.stem + '_Pack.txt')
        w, h = Image.open(f).size
        if h in (480, 640) and w in (h // 5 * 20, h // 5 * 21):
            cell, cols = h // 5, w // (h // 5)
        elif txt.exists():
            n = txt.read_text().split()
            cell, cols = int(n[2]), (len(n) - 3) // 6 // 5
        else:
            continue
        yield f.relative_to(RES).as_posix()[:-4], (cell, cols, 5, False)


SHEETS.update(indexed())


def read(path):
    return np.array(Image.open(path).convert('RGBA'))[::-1]  # rows bottom-up, like Unity's rectangles


def write(path, a):
    keep = OLD / path.relative_to(RES)
    if not keep.exists():
        keep.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, keep)
    Image.fromarray(np.ascontiguousarray(a[::-1])).save(path, optimize=True, compress_level=9)


def pack(a, rects, mips):
    P.STEP, P.PAD, P.LIMIT = (*((16, 20) if mips else (4, 4)), 2048)
    h, w = a.shape[:2]
    big = np.zeros((-(-h // P.STEP) * P.STEP, -(-w // P.STEP) * P.STEP, 4), np.uint8)
    big[:h, :w] = a
    d = {'frameRects': [dict(zip(('x', 'y', 'width', 'height'), r)) for r in rects]}
    W, H, moves, to = P.plan(d, big.shape[1], big.shape[0])
    out = np.zeros((H, W, 4), np.uint8)
    for x, y, n, m, X, Y in moves:
        out[Y:Y + m, X:X + n] = big[y:y + m, x:x + n]
    for r, (X, Y) in zip(rects, to):
        assert np.array_equal(a[r[1]:r[1] + r[3], r[0]:r[0] + r[2]], out[Y:Y + r[3], X:X + r[2]])
        assert (X - r[0]) % 4 == 0 and (Y - r[1]) % 4 == 0
    return out, to


def cells(a, c, cols, n):
    h, out = a.shape[0], []
    for i in range(n):
        x, y = i % cols * c, h - (i // cols + 1) * c
        on = a[y:y + c, x:x + c, 3] > 0
        if not on.any():
            out.append((x, y, 4, 4, 0, 0))
            continue
        ys, xs = np.flatnonzero(on.any(1)), np.flatnonzero(on.any(0))
        x0, y0, x1, y1 = max(0, xs[0] - 4), max(0, ys[0] - 4), min(c, xs[-1] + 5), min(c, ys[-1] + 5)
        out.append(tuple(int(v) for v in (x + x0, y + y0, x1 - x0, y1 - y0, x0, y0)))
    return out


def main():
    names = [x for x in sys.argv[1:] if not x.startswith('--')]
    install, unpack = '--install' in sys.argv, '--unpack' in sys.argv
    before = after = 0
    for name in SHEETS:
        if names and name.rsplit('/', 1)[1] not in names:
            continue
        png = RES / f'{name}.png'
        a = read(png)
        h, w = a.shape[:2]
        c, cols, rows, mips = SHEETS[name]
        txt = RES / f'{name}_Pack.txt'
        grid = (w, h) == (c * cols, c * rows)
        if unpack:
            if grid:
                print(name, 'already a grid')
                continue
            out = np.zeros((c * rows, c * cols, 4), np.uint8)
            for i, line in enumerate(txt.read_text().split('\n')[1:cols * rows + 1]):
                x, y, fw, fh, ox, oy = map(int, line.split())
                X, Y = i % cols * c + ox, c * rows - (i // cols + 1) * c + oy
                out[Y:Y + fh, X:X + fw] = a[y:y + fh, x:x + fw]
        elif not grid:
            print(name, 'already packed' if txt.exists() else 'NOT PACKED: unexpected size %dx%d' % (w, h))
            continue
        else:
            rects = cells(a, c, cols, cols * rows)
            out, to = pack(a, rects, mips)
        if install or unpack:
            write(png, out)
            if not unpack:
                lines = ['%d %d %d %d %d %d' % (x, y, *r[2:]) for r, (x, y) in zip(rects, to)]
                txt.write_text(f'{out.shape[1]} {out.shape[0]} {c}\n' + '\n'.join(lines) + '\n',
                               encoding='ascii', newline='\n')
        before += w * h
        after += out.shape[0] * out.shape[1]
        print('%-55s %dx%d -> %dx%d (%.0f%%)' % (name, w, h, out.shape[1], out.shape[0], 100 * out.size / a.size))
    print('GPU (without mipmaps) %.1f -> %.1f MB' % (before / 1e6, after / 1e6))


if __name__ == '__main__':
    main()
