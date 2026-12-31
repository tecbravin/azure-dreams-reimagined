"""Keeps only the used box of every HD page of the rooms (Town/InteriorObjects) and of the town (Town/BuildingExteriors).

  1. Tools/interior_pages/ScanRooms.cs.txt (Unity, Edit Mode) writes Tools/interior_pages/uv.txt: the UV box every finished
     room samples of each page. Run it again after changing a room, its UVs or which page a surface uses.
     Tools/interior_pages/ScanTown.cs.txt (MODE -> scan) writes uv_exteriors.txt: the same for the town and its buildings.
  2. python Tools/crop_interior_pages.py            measure and check only
     python Tools/crop_interior_pages.py --install  crop; whole pages are kept in "../Old Files/Interior HD whole pages"
     python Tools/crop_interior_pages.py --restore  whole pages again
UVs stay those of the whole page: the shader takes the box out of them (_PageCrop, from Town/page_crops.txt), so nothing
that edits UVs or measures them changes. No recompression: whole DXT blocks are copied (mips 0-4). An art tool that writes a
whole page over a cropped one is safe: run --install again (the file itself says whether it is whole).
"""
import gzip
import hashlib
import sys
from collections import defaultdict
from multiprocessing import Pool

import numpy as np

import pack_monster_atlases as P

E = P.E
STEP, MARGIN = 64, 32
HERE = P.ROOT / 'Tools/interior_pages'
WHOLE = P.ROOT.parent / 'Old Files/Interior HD whole pages'
BASE = P.ROOT / 'Assets/AzureDreams/Resources/BaseGameData'
CROPS = P.ROOT / 'Assets/AzureDreams/Resources/Reimagined/Town/page_crops.txt'
PREFIX = ('Town/InteriorObjects/', 'Town/BuildingExteriors/')


def file_of(name):
    p = BASE / f'{name}.bytes'
    return p if p.exists() else E.OUT / f'{name}.dxt5z'


def length(w, h, mips, unit):
    return sum((a + 3) // 4 * ((b + 3) // 4) * unit for a, b in (P.sizes(w, h) if mips else [(w, h)]))


def whole(job):
    """-> name, side of the whole page, its hash, whether the installed file is the whole page."""
    name, info, side = job  # side: of the page this one was cropped from, or 0
    mips, unit = info[3] == '1', 8 if info[7] == '1' else 16
    raw = gzip.decompress(file_of(name).read_bytes())
    sides = [side] if side else [int(info[1])]
    if len(raw) == length(sides[0], sides[0], mips, unit):
        return name, sides[0], hashlib.sha256(raw).hexdigest(), True
    raw = gzip.decompress((WHOLE / f'{name}.gz').read_bytes())
    assert len(raw) == length(sides[0], sides[0], mips, unit), name
    return name, sides[0], hashlib.sha256(raw).hexdigest(), False


def crop(job):
    name, info, side, installed_whole, box, install = job
    mips, unit = info[3] == '1', 8 if info[7] == '1' else 16
    path = file_of(name)
    kept = WHOLE / f'{name}.gz'
    blob = path.read_bytes() if installed_whole else kept.read_bytes()
    raw = gzip.decompress(blob)
    x, y, w, h = box
    if mips:
        new = P.move(raw, side, side, w, h, unit, STEP, [(x, y, w, h, 0, 0)])
        a, b = P.split(raw, side, side, unit), P.split(new, w, h, unit)
        for k in range(5):
            q = 4 << k
            assert np.array_equal(a[k][y // q:(y + h) // q, x // q:(x + w) // q], b[k]), name
    else:
        a = np.frombuffer(raw, np.uint8).reshape(side // 4, side // 4, unit)
        new = a[y // 4:(y + h) // 4, x // 4:(x + w) // 4].tobytes()
    packed = gzip.compress(new, 9, mtime=0)
    if install:
        if installed_whole:
            kept.parent.mkdir(parents=True, exist_ok=True)
            kept.write_bytes(blob)
            assert kept.read_bytes() == blob
        path.write_bytes(packed)
    return name, box, side, len(raw), len(new), len(blob), len(packed)


def sidecar(name, w, h):
    f = E.INFO / f'{name}.dxt5z.info'
    if f.exists():
        s = f.read_text().split('\t')
        s[0], s[1] = str(w), str(h)
        f.write_text('\t'.join(s))


def main():
    install, restore = '--install' in sys.argv, '--restore' in sys.argv
    nl, rows = P.manifest()
    old = {}
    if CROPS.exists():
        old = {c[0]: c for c in (l.split('\t') for l in CROPS.read_text().splitlines() if l)}
    pages = {r[0]: r for r in rows if r[0].startswith(PREFIX) and (r[1] == r[2] or r[0] in old)}  # square pages only
    only = [a for a in sys.argv[1:] if not a.startswith('--')]
    use, why = {}, {}
    for line in ((HERE / 'uv.txt').read_text(encoding='utf-8') + (HERE / 'uv_exteriors.txt').read_text(encoding='utf-8')).splitlines():
        c = line.split('\t')
        use[c[0]] = tuple(map(float, c[1:5]))
        if len(c) > 5 and c[5]:
            why[c[0]] = c[5]
    with Pool(6) as pool:
        ask = [(n, tuple(r), int(old[n][5]) if n in old else 0) for n, r in pages.items()]
        state = {n: (s, d, f) for n, s, d, f in pool.imap_unordered(whole, ask, 16)}
        if restore:
            for n, (s, _, is_whole) in state.items():
                if not is_whole:
                    file_of(n).write_bytes((WHOLE / f'{n}.gz').read_bytes())
                pages[n][1] = pages[n][2] = str(s)
                sidecar(n, s, s)
            CROPS.write_text('', encoding='ascii')
            E.MANIFEST.write_bytes(nl.join('\t'.join(r) for r in rows).encode('utf-8'))
            return
        # Identical pages get the same box, so they stay one download and one texture.
        same, jobs = defaultdict(list), []
        for n, (s, d, _) in state.items():
            u = use.get(n)
            if u and n not in why and min(u) > -.001 and max(u) < 1.001:
                same[d].append(n)
        for group in same.values():
            if only and not any(o in n for n in group for o in only):
                continue
            s = state[group[0]][0]
            low = [max(0, int((min(use[n][i] for n in group) * s - MARGIN) // STEP) * STEP) for i in (0, 1)]
            top = [min(s, -int(-(max(use[n][i] for n in group) * s + MARGIN) // STEP) * STEP) for i in (2, 3)]
            w, h = top[0] - low[0], top[1] - low[1]
            if w * h <= .75 * s * s:
                jobs += [(n, tuple(pages[n]), s, state[n][2], (*low, w, h), install) for n in group]
        done = {j[0] for j in jobs}
        lines, total = ['\t'.join(c) for n, c in old.items() if n not in done], np.zeros(4)
        for n, box, s, *sums in pool.imap_unordered(crop, jobs, 8):
            total += sums
            lines.append('%s\t%d\t%d\t%d\t%d\t%d' % (n, *box, s))
            if install:
                pages[n][1], pages[n][2] = str(box[2]), str(box[3])
                sidecar(n, box[2], box[3])
    if install:
        CROPS.write_text('\n'.join(sorted(lines)) + '\n', encoding='ascii', newline='\n')
        E.MANIFEST.write_bytes(nl.join('\t'.join(r) for r in rows).encode('utf-8'))
    print('%d of %d pages, GPU %.0f -> %.0f MB, download %.1f -> %.1f MB; unused by any room: %d; whole on purpose: %d' % (
        len(jobs), len(pages), *(total / 1e6), sum(n not in use for n in pages), len(why)))


if __name__ == '__main__':
    main()
