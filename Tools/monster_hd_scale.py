"""Finds HD monster cels that were stretched to different sizes when their atlas was packed.

Most packers fitted every pose to the width and height of the retail silhouette, so a body shrank when its arms or wings
opened. Each shipped frame is matched to its drawing in the raw sheets (ArtExperiments/<Name>HD/*/raw) by content, whatever
the packer's order was; the two boxes then give the stretch applied to it.
  python Tools/monster_hd_scale.py            # table of every species
"""
import gzip, json, runpy, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
JSONS = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
BLOBS = ROOT / 'Assets/StreamingAssets/HdArt/Monsters/HD'
THUMB = 40


def folder(name):
    if name.startswith('Troll'): return ROOT / 'ArtExperiments/TrollHD'
    return ROOT / 'ArtExperiments' / ({'NyuelMounted': 'Nyuel'}.get(name, name) + 'HD')


def layout(name): return json.loads((JSONS / (name + '.json')).read_text(encoding='utf-8-sig'))


def atlas(name, d):
    w, h = d['columns'] * d['cellSize'], d['rows'] * d['cellSize']
    raw = gzip.decompress((BLOBS / (name + '.dxt5z')).read_bytes())
    return Image.frombytes('RGBA', (w, h), raw[:w * h], 'bcn', 3).transpose(Image.FLIP_TOP_BOTTOM)


def solid(im):
    a = np.asarray(im)[..., 3] >= 128
    ys, xs = np.where(a)
    return (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1) if len(xs) else None


def thumb(im):
    x = np.asarray(im.resize((THUMB, THUMB), Image.BILINEAR)).astype(np.float32)
    x[..., :3] *= x[..., 3:] / 255
    return x.ravel()


def raw_cells(name):
    """Every separate drawing of the raw sheets: (sheet, index, cropped picture)."""
    split = runpy.run_path(str(ROOT / 'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
    out = []
    for p in sorted(folder(name).rglob('raw/*.png')):
        try: grid = split(p)[0]
        except Exception: continue
        for i, key in enumerate(np.ndindex(grid.shape) if hasattr(grid, 'shape') else sorted(grid)):
            im = grid[key]
            if im is None: continue
            b = solid(im)
            if b and b[2] - b[0] > 20 and b[3] - b[1] > 20: out.append((str(p.relative_to(folder(name))), i, im.crop(b)))
    if not out:  # no raw sheet kept: the single poses the atlas was packed from
        for p in sorted(folder(name).glob('FullSheet-v1/frames/*.png')):
            im = Image.open(p).convert('RGBA'); b = solid(im)
            if b: out.append((str(p.relative_to(folder(name))), 0, im.crop(b)))
    return out


def frames(name):
    d = layout(name); im = atlas(name, d); H = im.height; used = {}
    for a in d['actions']:
        for x in a['directions']:
            for f in x['frames']: used.setdefault(f, a['name'])
    out = {}
    for i in sorted(used):
        r = d['frameRects'][i]; c = im.crop((r['x'], H - r['y'] - r['height'], r['x'] + r['width'], H - r['y'])); b = solid(c)
        out[i] = (used[i], c.crop(b), b)
    return d, out


def match(name):
    """frame -> (action, sheet, cell, stretch x, stretch y, error)"""
    d, fr = frames(name); raw = raw_cells(name)
    if not raw: return d, {}
    T = np.stack([thumb(r[2]) for r in raw]); out = {}
    for i, (action, im, _) in fr.items():
        t = thumb(im); e = np.sqrt(((T - t) ** 2).mean(1)); k = int(e.argmin()); r = raw[k]
        out[i] = (action, r[0], r[1], im.width / r[2].width, im.height / r[2].height, float(e[k]))
    return d, out


def report(name):
    try:
        d, m = match(name)
        good = {i: v for i, v in m.items() if v[5] < 14}
        if len(good) < 8: return f'{name:13} matched {len(good)}/{len(m)} (errors {sorted(round(v[5]) for v in m.values())[:5]})'
        sx = np.array([v[3] for v in good.values()]); sy = np.array([v[4] for v in good.values()])
        size = np.sqrt(sx * sy); aspect = sx / sy; mid = np.median(size)
        text = f'{name:13} matched {len(good):3}/{len(m):3}  size {size.min() / mid:.2f}..{size.max() / mid:.2f}  aspect {aspect.min():.2f}..{aspect.max():.2f}'
        for a in ('idle', 'walk', 'attack', 'magic', 'sleep', 'hit'):
            s = [v for v in good.values() if v[0] == a]
            if s: text += f' | {a} {min((v[3] * v[4]) ** .5 for v in s) / mid:.2f}-{max((v[3] * v[4]) ** .5 for v in s) / mid:.2f} a{min(v[3] / v[4] for v in s):.2f}-{max(v[3] / v[4] for v in s):.2f}'
        return text
    except Exception as e: return f'{name:13} {type(e).__name__}: {e}'


if __name__ == '__main__':
    names = sys.argv[1:] or sorted(p.stem for p in BLOBS.glob('*.dxt5z') if '_' not in p.stem)
    with ProcessPoolExecutor(8) as pool:
        for line in pool.map(report, names): print(line, flush=True)
