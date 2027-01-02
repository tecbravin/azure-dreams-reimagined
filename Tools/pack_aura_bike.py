"""Aura Bike sheet without its empty cells and without twelve cels (SW, W, NW) that are exact mirrors of others.

The 20 drawings that are left are moved by whole 16x16 blocks (no pixel changes); in the JSON the mirrored frames point at
their twin with "flip": true, and AuraBikeSpriteView turns the picture around. The grid sheet and its JSON are kept in
../Old Files/Sheets with empty cells 2026-12-30.

  python Tools/pack_aura_bike.py [--install]
"""
import json
import shutil
import sys

import numpy as np

import pack_sheets as K

NAME = 'BaseGameData/Town/AuraBike/Bike'


def main():
    png, js = K.RES / f'{NAME}.png', K.RES / f'{NAME}.json'
    raw = js.read_text(encoding='utf-8-sig')
    d, a = json.loads(raw), K.read(png)
    if a.shape[1] != d['columns'] * d['cellSize']:
        sys.exit('already packed')
    cut = lambda f: a[f['rect'][1]:f['rect'][1] + f['rect'][3], f['rect'][0]:f['rect'][0] + f['rect'][2]]
    own, twin = [], {}
    for i, f in enumerate(d['frames']):
        f['rect'] = [int(v) for v in f['rect']]
        for j in own:
            if f['rect'][2:] == d['frames'][j]['rect'][2:] and np.array_equal(cut(f), cut(d['frames'][j])[:, ::-1]):
                twin[i] = j
                break
        else:
            own.append(i)
    # Unity only compresses a sheet with mipmaps when both sides are powers of two: exactly 2048x2048, as much air as fits.
    rects = [tuple(d['frames'][i]['rect']) for i in own]
    for pad in (16, 12, 10, 8):
        out, to = K.pack(a, rects, True, 2048, pad)
        if out is not None:
            break
    else:
        sys.exit('does not fit in 2048x2048')
    out = np.pad(out, ((0, 2048 - out.shape[0]), (0, 2048 - out.shape[1]), (0, 0)))
    where = dict(zip(own, to))
    for i, f in enumerate(d['frames']):
        j = twin.get(i, i)
        if i in twin:
            assert abs(f['pivot'][0] + d['frames'][j]['pivot'][0] - 1) < 1e-6 and abs(f['pivot'][1] - d['frames'][j]['pivot'][1]) < 1e-6
    for i, f in enumerate(d['frames']):
        j = twin.get(i, i)
        f['rect'] = [int(where[j][0]), int(where[j][1]), *f['rect'][2:]]
        f['flip'] = i in twin
        if i in twin:
            f['pivot'] = d['frames'][j]['pivot']
    print(f'{len(own)} drawings, {len(twin)} mirrors, {pad} px of air; {a.shape[1]}x{a.shape[0]} -> {out.shape[1]}x{out.shape[0]} ({100 * out.size / a.size:.0f}%)')
    if '--install' in sys.argv:
        keep = K.OLD / f'{NAME}.json'
        keep.parent.mkdir(parents=True, exist_ok=True)
        if not keep.exists():
            shutil.copy2(js, keep)
        K.write(png, out)
        js.write_text(json.dumps(d, separators=(',', ':')), encoding='utf-8', newline='\n')


if __name__ == '__main__':
    main()
