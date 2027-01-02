"""Beldo's Classic fight sheet with its frames close together: Boss.json already lists tight rectangles, so only their
places change (no pixel does). Safe to run again; Tools/extract_beldo_boss.py writes the loose sheet.

  python Tools/pack_beldo_boss.py [--install]
"""
import json
import shutil
import sys

import numpy as np

import pack_monster_atlases as P
import pack_sheets as K

NAME = 'Tower/Retail/Beldo/Boss'


def main():
    png, js = K.RES / f'{NAME}.png', K.RES / f'{NAME}.json'
    d, a = json.loads(js.read_text(encoding='utf-8-sig')), K.read(png)
    rects = [(f['x'], f['y'], f['w'], f['h']) for f in d['frames']]
    out, best = None, a.shape[0] * a.shape[1]
    for limit in (512, 768, 1024, 2048):
        P.STEP, P.PAD, P.LIMIT = 2, 1, limit
        try:
            W, H, moves, to = P.plan({'frameRects': [dict(zip(('x', 'y', 'width', 'height'), r)) for r in rects]},
                                     a.shape[1], a.shape[0])
        except TypeError:  # does not fit
            continue
        H = -(-H // 4) * 4
        if W * H < best:
            best, places, out = W * H, to, np.zeros((H, W, 4), np.uint8)
            for x, y, n, m, X, Y in moves:
                out[Y:Y + m, X:X + n] = a[y:y + m, x:x + n]
    if out is None:
        sys.exit('nothing to gain')
    for r, f, (X, Y) in zip(rects, d['frames'], places):
        assert np.array_equal(a[r[1]:r[1] + r[3], r[0]:r[0] + r[2]], out[Y:Y + r[3], X:X + r[2]])
        f['x'], f['y'] = int(X), int(Y)
    print(f'{len(rects)} frames, {a.shape[1]}x{a.shape[0]} -> {out.shape[1]}x{out.shape[0]} ({100 * out.size / a.size:.0f}%)')
    if '--install' in sys.argv:
        keep = K.OLD / f'{NAME}.json'
        keep.parent.mkdir(parents=True, exist_ok=True)
        if not keep.exists():
            shutil.copy2(js, keep)
        K.write(png, out)
        js.write_text(json.dumps(d, separators=(',', ':')), encoding='utf-8', newline='\n')


if __name__ == '__main__':
    main()
