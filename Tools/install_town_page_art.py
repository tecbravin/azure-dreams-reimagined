"""Paints islands of the 1024 px pages of the town and of the rooms (Town/BuildingExteriors, Town/InteriorObjects).

  python Tools/install_town_page_art.py jobs.json            check only
  python Tools/install_town_page_art.py jobs.json --install  then: python Tools/crop_interior_pages.py --install <page> ...

jobs.json: [{"page": "Town/...", "native": "Assets/....png" (only for a page that does not exist yet),
             "patches": [{"box": [x0, y0, x1, y1], "png": "art.png"}]}]
Boxes are in pixels of the original 256 px page, y counted from the BOTTOM (as UVs); the PNG is upright, 4x the box.
Only the DXT blocks the island touches are written again, in every mip; all the others stay byte-identical. A page that
is cropped is painted whole and written whole over the cropped file: the crop tool must run next. New pages also need
their line in Tools/interior_pages/uv*.txt, and those of the town an entry in Town/BuildingExteriors/Catalog.asset.
"""
import gzip
import json
import shutil
import sys

import numpy as np
from PIL import Image

import crop_interior_pages as C

P, E = C.P, C.P.E
SIDE = 1024


def levels(img):
    out = [img]
    while max(out[-1].shape[:2]) > 1:
        out.append(E.downsample(out[-1]))
    return out


def paint(raw, side, unit, mips, patches):
    """-> new bytes. patches = [(x0, y0, x1, y1 in texels, bottom-up RGBA)]"""
    old = P.split(raw, side, side, unit) if mips else [np.frombuffer(raw, np.uint8).reshape(side // 4, side // 4, unit)]
    img = P.decode(old[0], side, side).copy()
    for x0, y0, x1, y1, art in patches:
        img[y0:y1, x0:x1] = art
    chain = levels(img) if mips else [img]
    out = []
    for k, (level, blocks) in enumerate(zip(chain, old)):
        new, h, w = blocks.copy(), *blocks.shape[:2]
        touched = np.zeros((h, w), bool)
        q = 4 << k
        for x0, y0, x1, y1, _ in patches:
            touched[y0 // q:-(-y1 // q), x0 // q:-(-x1 // q)] = True
        ys, xs = np.nonzero(touched)
        a, b, c, d = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
        part = P.encode(np.ascontiguousarray(level[a * 4:b * 4, c * 4:d * 4]), unit)
        mask = touched[a:b, c:d]
        new[a:b, c:d][mask] = part[mask]
        assert np.array_equal(new[~touched], blocks[~touched])
        out.append(new.tobytes())
    return b''.join(out)


def main():
    jobs = json.load(open(sys.argv[1], encoding='utf-8'))
    install = '--install' in sys.argv
    nl, rows = P.manifest()
    page = {r[0]: r for r in rows}
    crops = {c[0]: c for c in (l.split('\t') for l in C.CROPS.read_text().splitlines() if l)}
    writes = []
    for job in jobs:
        name = job['page']
        if name in page:
            r = page[name]
            side = int(crops[name][5]) if name in crops else int(r[1])
            unit, mips = 8 if r[7].strip() == '1' else 16, r[3] == '1'
            blob = C.file_of(name).read_bytes()
            raw = gzip.decompress(blob)
            if len(raw) != C.length(side, side, mips, unit):
                raw = gzip.decompress((C.WHOLE / f'{name}.gz').read_bytes())
            assert len(raw) == C.length(side, side, mips, unit), name
        else:
            native = np.asarray(Image.open(C.P.ROOT / job['native']).convert('RGBA'))[::-1]
            assert native.shape[:2] == (256, 256), name
            side, mips, unit = SIDE, True, 8 if (native[..., 3] == 255).all() else 16
            raw = b''.join(P.encode(l, unit).tobytes() for l in levels(native.repeat(4, 0).repeat(4, 1).copy()))
            r = page[name] = [name, str(side), str(side), '1', '2', '1', '0', '1' if unit == 8 else '0']
            rows.insert(next((i for i, o in enumerate(rows) if o[0] > name and o[0].startswith('Town/')), len(rows) - 1), r)
        s, todo = side // 256, []
        for p in job['patches']:
            x0, y0, x1, y1 = (v * s for v in p['box'])
            art = Image.open(p['png']).convert('RGBA')
            if s != 4:  # a few pages are not 1024
                art = art.resize((x1 - x0, y1 - y0), Image.LANCZOS)
            art = np.asarray(art)[::-1]
            assert art.shape[:2] == (y1 - y0, x1 - x0) and not (x0 | y0 | x1 | y1) & 3, (name, p, art.shape)
            todo.append((x0, y0, x1, y1, art))
        writes.append((name, side, gzip.compress(paint(raw, side, unit, mips, todo), 9, mtime=0)))
        print(name, side, 'DXT1' if unit == 8 else 'DXT5', len(todo))
    if not install:
        return
    for name, side, blob in writes:
        path = C.file_of(name)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(blob)
        page[name][1] = page[name][2] = str(side)
        C.sidecar(name, side, side)
        crops.pop(name, None)
    C.CROPS.write_text('\n'.join('\t'.join(c) for _, c in sorted(crops.items())) + '\n', encoding='ascii', newline='\n')
    E.MANIFEST.write_bytes(nl.join('\t'.join(r) for r in rows).encode('utf-8'))


if __name__ == '__main__':
    main()
