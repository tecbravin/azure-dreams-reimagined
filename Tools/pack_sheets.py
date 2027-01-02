"""Packs grid sheets that Unity imports as PNG (Koh's banks and equipment, the Pulunpa's leap, the Classic
townspeople and the Classic monster sheets of Monsters/RetailActions, Monsters/Community and the racetrack): the drawings
move together and the empty part of every cell disappears.

Same rules as pack_resident_atlases.py: the layout JSON and the code keep thinking in cells, and <sheet>_Pack.txt says
where every drawing went (ResidentAtlasPack in HdAtlasPack.cs reads it only when the sheet is not the grid size, so a
tool that writes a grid sheet again simply undoes the packing). Not one pixel of a drawing changes, and drawings move by
whole 4x4 blocks (16 px for sheets with mipmaps), so the GPU compression sees the same blocks as before.
The Aura Bike has its own tool (pack_aura_bike.py).

  python Tools/pack_sheets.py [name ...] --install   (without --install: measure and check only)
  python Tools/pack_sheets.py [name ...] --unpack    grid sheets again (before a tool that READS the PNG)
Run it again with --install after any tool that installs one of these sheets; packed sheets are skipped.
The grid files of the first packing are in ../Old Files/Sheets with empty cells 2026-12-30.
"""
import json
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


def residents():
    """Classic sheets of the townspeople: the bank JSON says the grid (banks sharing a picture share its pack too)."""
    root = RES / 'Town/Residents'
    for f in [*sorted((root / 'Retail').glob('*.png')), *sorted(root.glob('*.png')), *sorted((root / 'Prologue').glob('*.png'))]:
        bank = f.with_suffix('.json')
        name = f.relative_to(RES).as_posix()[:-4]
        if f.stem in ('Kim', 'Vivian') or not (bank.exists() or name in SHARED_JSON):  # no loader with a pack
            continue
        d = json.loads((RES / f'{SHARED_JSON[name]}.json' if name in SHARED_JSON else bank).read_text(encoding='utf-8-sig'))
        yield name, (d['cellSize'], d['columns'], -(-d['frameCount'] // d['columns']), False)


T = 'Town/Residents/'
SHARED_JSON = {T + 'ArcadeGirl': T + 'ArcadeBoy', T + 'CasinoGambler': T + 'CasinoBroke', T + 'RouletteAttendant': T + 'CasinoOldMan'}
W = 'Reimagined/Tower/KohWeaponsHD/'
SHEETS.update({f'Monsters/Authored/{n}': (96, 20, 5, False) for n in ('FrogActions', 'KewneIndexedActions', 'BeldoActions', 'GhoshActions')})
SHEETS.update({'Tower/KohEquipment': (64, 5, 32, False), 'Tower/KohWandEquipment': (32, 20, 45, False),
               'Tower/KohSandWeapons': (64, 8, 21, False), 'Tower/KohSandShields': (64, 8, 11, False)})
SHEETS.update({W + f.stem: (128, 20, 5, False) if f.stem.startswith('WandMotion') else (256, 5, 1, False)
               for f in sorted((RES / W).glob('*.png'))})
SHEETS.update(indexed())
SHEETS.update(residents())
SHEETS.update({'Reimagined/Title/RetailEffects/Crystals': (512, 7, 2, False), 'Reimagined/Tower/GuyAttack': (324, 3, 5, False),
               'Monsters/NativeEffects/KillerSpecial': (128, 6, 5, False), 'Monsters/NativeEffects/GolemRocketPunch': (96, 4, 4, False),
               'Monsters/NativeEffects/PulunpaCollarJack': (128, 7, 5, False)})


def boxed():
    """Sheets cut by a list of boxes instead of a grid: name -> (scale, grid size, boxes as x, y from the bottom, w, h).
    The cell field of the pack holds the scale."""
    goods = json.loads((RES / 'Town/Home/Goods/koh_goods.json').read_text(encoding='utf-8-sig'))['items']
    s = next(i['sprite'] for i in goods if i.get('sprite') and i['sprite'].get('texture') == 'goods_18_Something')
    for layer, k in (('', 1), ('Reimagined/', 4)):
        yield f'{layer}Town/Home/Goods/goods_18_Something', (k, (1020 * k, 200 * k), [
            (f['x'] * k, (200 - f['y'] - s['height']) * k, s['width'] * k, s['height'] * k) for f in s['frames']])
    boxes = [(5, 27, 35, 48), (5, 51, 34, 73), (5, 75, 34, 98), (6, 99, 34, 122), (5, 3, 34, 24),  # TownCatAndBirds.cs
             (77, 7, 91, 17), (94, 6, 106, 16), (113, 6, 122, 16), (128, 6, 138, 16),
             (80, 24, 91, 32), (95, 22, 106, 33), (110, 21, 124, 33), (128, 21, 138, 33)]
    yield 'Reimagined/Town/Critters/CatBird', (8, (1176, 1200), [
        (x0 * 8, (149 - y1) * 8, (x1 - x0 + 1) * 8, (y1 - y0 + 1) * 8) for x0, y0, x1, y1 in boxes])


BOXED = dict(boxed())


def read(path):
    return np.array(Image.open(path).convert('RGBA'))[::-1]  # rows bottom-up, like Unity's rectangles


def write(path, a):
    keep = OLD / path.relative_to(RES)
    if not keep.exists():
        keep.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, keep)
    Image.fromarray(np.ascontiguousarray(a[::-1])).save(path, optimize=True, compress_level=9)


def pack(a, rects, mips, limit=2048, pad=20):
    P.STEP, P.PAD, P.LIMIT = (*((16, pad) if mips else (4, 4)), limit)
    h, w = a.shape[:2]
    big = np.zeros((-(-h // P.STEP) * P.STEP, -(-w // P.STEP) * P.STEP, 4), np.uint8)
    big[:h, :w] = a
    d = {'frameRects': [dict(zip(('x', 'y', 'width', 'height'), r)) for r in rects]}
    try:
        W, H, moves, to = P.plan(d, big.shape[1], big.shape[0])
    except TypeError:  # nothing fits in the limit
        return None, None
    out = np.zeros((H, W, 4), np.uint8)
    for x, y, n, m, X, Y in moves:
        out[Y:Y + m, X:X + n] = big[y:y + m, x:x + n]
    for r, (X, Y) in zip(rects, to):
        assert np.array_equal(a[r[1]:r[1] + r[3], r[0]:r[0] + r[2]], out[Y:Y + r[3], X:X + r[2]])
        assert (X - r[0]) % 4 == 0 and (Y - r[1]) % 4 == 0
    return out, to


def cells(a, spots):
    """The drawn part of every cell (4 px of air, never outside the cell) and where it sits in it."""
    out = []
    for x, y, cw, ch in spots:
        on = a[y:y + ch, x:x + cw, 3] > 0
        if not on.any():
            out.append((x, y, 4, 4, 0, 0))
            continue
        ys, xs = np.flatnonzero(on.any(1)), np.flatnonzero(on.any(0))
        x0, y0, x1, y1 = max(0, xs[0] - 4), max(0, ys[0] - 4), min(cw, xs[-1] + 5), min(ch, ys[-1] + 5)
        out.append(tuple(int(v) for v in (x + x0, y + y0, x1 - x0, y1 - y0, x0, y0)))
    return out


def frames(name, cells_in_grid):
    """A bank may leave the last cells of its grid unused: the game checks the number of frames."""
    f = RES / f'{SHARED_JSON.get(name, name)}.json'
    return json.loads(f.read_text(encoding='utf-8-sig')).get('frameCount') or cells_in_grid if name.startswith(T) else cells_in_grid


def main():
    names = [x for x in sys.argv[1:] if not x.startswith('--')]
    install, unpack = '--install' in sys.argv, '--unpack' in sys.argv
    before = after = 0
    for name in [*SHEETS, *BOXED]:
        if names and name.rsplit('/', 1)[1] not in names:
            continue
        png = RES / f'{name}.png'
        a = read(png)
        h, w = a.shape[:2]
        if name in BOXED:
            c, size, spots = BOXED[name]
            mips = False
        else:
            c, cols, rows, mips = SHEETS[name]
            size, spots = (c * cols, c * rows), [(i % cols * c, (rows - 1 - i // cols) * c, c, c) for i in range(cols * rows)]
        txt = RES / f'{name}_Pack.txt'
        grid = (w, h) == size
        if unpack:
            if grid:
                print(name, 'already a grid')
                continue
            out = np.zeros((size[1], size[0], 4), np.uint8)
            for i, line in enumerate(txt.read_text().split('\n')[1:]):
                if not line:
                    continue
                x, y, fw, fh, ox, oy = map(int, line.split())
                X, Y = spots[i][0] + ox, spots[i][1] + oy
                out[Y:Y + fh, X:X + fw] = a[y:y + fh, x:x + fw]
        elif not grid:
            print(name, 'already packed' if txt.exists() else 'NOT PACKED: unexpected size %dx%d' % (w, h))
            continue
        else:
            rects = cells(a, spots)
            out, to = pack(a, rects, mips)
            if mips:  # Unity compresses a sheet with mipmaps only when both sides are powers of two
                W, H = (1 << int(v - 1).bit_length() for v in (out.shape[1], out.shape[0]))
                out = np.pad(out, ((0, H - out.shape[0]), (0, W - out.shape[1]), (0, 0)))
        if install or unpack:
            write(png, out)
            if not unpack:
                lines = ['%d %d %d %d %d %d' % (x, y, *r[2:]) for r, (x, y) in zip(rects, to)][:frames(name, len(rects))]
                txt.write_text(f'{out.shape[1]} {out.shape[0]} {c}\n' + '\n'.join(lines) + '\n',
                               encoding='ascii', newline='\n')
        before += w * h
        after += out.shape[0] * out.shape[1]
        print('%-55s %dx%d -> %dx%d (%.0f%%)' % (name, w, h, out.shape[1], out.shape[0], 100 * out.size / a.size))
    print('GPU (without mipmaps) %.1f -> %.1f MB' % (before / 1e6, after / 1e6))


if __name__ == '__main__':
    main()
