"""Repacks HD monster atlases from their raw sheets at one scale per species, without squeezing any pose.

See monster_hd_scale.py for the defect. Every shipped frame is matched to its raw drawing; the drawing is pasted with its own
proportions. The raw sheets hold one scale except for a few cels: their size is measured against the other poses of the same
view (SIFT features, needs opencv) and evened out. Frames without a raw drawing keep their pixels, resized to the new density.
Kept from the shipped atlas: average standing size in the world, height above the ground, layout, actions, cell grid and blob
size, and the colour-variant mask (moved with its art). Before/ keeps the first shipped version; later runs start from it.
  python Tools/repack_monster_hd_uniform.py Name... [--install]
"""
import gzip, json, shutil, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, str(Path(__file__).parent))
import monster_hd_scale as M
from build_streamed_hd_art import bleed, encode_chain
from convert_opaque_dxt1 import to_dxt1

WORK = M.ROOT / 'ArtExperiments/MonsterUniformScale'
ORIGINALS = M.ROOT / 'Validation/HdMove/Originals/Monsters/HD'
# Raw size of a cel that the feature match cannot see (flipped, foreshortened): (sheet part, cell) -> size to divide by.
MANUAL = json.loads((WORK / 'manual.json').read_text()) if (WORK / 'manual.json').exists() else {}

# Cels drawn for another direction: the attack of Barong's side and rear views borrows its magic cels of the right view.
SWAP = {'Barong': {58: 56, 59: 71, 60: 72, 61: 71, 62: 73, 63: 74, 64: 73}}


def cel_sizes(pics, views, steady):
    """Relative drawn size of each raw cel within its view: 1 = like the idle/walk cels."""
    import cv2
    cv2.setNumThreads(1); sift = cv2.SIFT_create(700, contrastThreshold=.02); feats = {}
    for i, im in pics.items():
        flat = Image.new('RGBA', (im.width + 16, im.height + 16), (128, 128, 128, 255)); flat.alpha_composite(im, (8, 8))
        g = cv2.resize(np.asarray(flat.convert('L')), None, fx=2, fy=2, interpolation=cv2.INTER_CUBIC); feats[i] = sift.detectAndCompute(g, None)
    size = {i: 1.0 for i in pics}; seen = {}; bf = cv2.BFMatcher()
    for v in set(views.values()):
        ids = [i for i in pics if views[i] == v]; edges = []
        for a in range(len(ids)):
            for b in range(a + 1, len(ids)):
                (ka, da), (kb, db) = feats[ids[a]], feats[ids[b]]
                if da is None or db is None or len(ka) < 8 or len(kb) < 8: continue
                good = [m for m, n in (p for p in bf.knnMatch(da, db, k=2) if len(p) == 2) if m.distance < .78 * n.distance]
                if len(good) < 8: continue
                T, inl = cv2.estimateAffinePartial2D(np.float32([ka[m.queryIdx].pt for m in good]), np.float32([kb[m.trainIdx].pt for m in good]), method=cv2.RANSAC, ransacReprojThreshold=5)
                n = 0 if inl is None else int(inl.sum())
                if n < 10 or n < .4 * len(good): continue
                s = float(np.hypot(T[0, 0], T[0, 1]))
                if .6 < s < 1.7: edges.append((a, b, np.log(s), n))
        if not edges: continue
        # Only direct evidence counts: several idle/walk cels must agree on the size of a pose.
        for k, i in enumerate(ids):
            v_ = [(l if a != k else -l, n) for a, b, l, n in edges if k in (a, b) and ids[b if a == k else a] in steady]
            if len(v_) < 2: continue
            m = np.array([x[0] for x in v_]); mid = float(np.median(m)); near = np.abs(m - mid) < .05
            seen[i] = int(near.sum())
            if near.sum() >= max(2, .6 * len(m)) and sum(x[1] for x in v_) >= 30 and abs(mid) > .05: size[i] = float(np.exp(mid))
    return size, seen


def extra_frames(d, im, fr):
    out = {}; H = im.height; known = [np.asarray(v[1].resize((32, 32))).astype(int) for v in fr.values()]
    for i in range(d['columns'] * d['rows']):
        if i in fr: continue
        r = d['frameRects'][i]; c = im.crop((r['x'], H - r['y'] - r['height'], r['x'] + r['width'], H - r['y'])); b = M.solid(c)
        if not b: continue
        art = c.crop(b); t = np.asarray(art.resize((32, 32))).astype(int)
        if min(np.abs(t - k).mean() for k in known) > 6: out[i] = ('extra', art, b)
    return out


def best_shift(ref, a):
    f = np.fft.rfft(ref.astype(np.float32), 2048, 1); g = np.fft.rfft(a.astype(np.float32), 2048, 1)
    c = np.fft.irfft((f * np.conj(g)).sum(0), 2048); d = np.arange(2048); d[d > 1024] -= 2048; c[np.abs(d) > 120] = -1
    return int(d[c.argmax()])


def run(name, install):
    if install: import pack_monster_atlases; pack_monster_atlases.require_grid(name)
    out = WORK / name; before = out / 'Before'; before.mkdir(parents=True, exist_ok=True)
    files = [M.JSONS / f'{name}.json', M.BLOBS / f'{name}.dxt5z', M.BLOBS / f'{name}_VariantMask.dxt5z']
    for f in files:
        if f.exists() and not (before / f.name).exists(): shutil.copy(f, before / f.name)
    M.JSONS = M.BLOBS = before
    d, fr = M.frames(name); raw = {(r[0], r[1]): r[2] for r in M.raw_cells(name)}; _, match = M.match(name)
    extra = extra_frames(d, M.atlas(name, d), fr); fr.update(extra)  # cels only the code uses (Killer's special strike)
    cell, cols, rows, ppu = d['cellSize'], d['columns'], d['rows'], d['pixelsPerUnit']; H = cell * rows
    good = {i: m for i, m in match.items() if m[5] < 14}; view = {}; first = {}
    for a in d['actions']:
        for k in (4, 3, 2, 1, 0, 5, 6, 7):
            for f in a['directions'][k]['frames']: view.setdefault(f, k)
    for v in set(view.values()): first[v] = next(f for f in d['actions'][0]['directions'][v]['frames'])
    steady = {i for i in fr if fr[i][0] in ('idle', 'walk')}
    pics = {i: raw[m[1:3]] for i, m in good.items()}
    size, seen = cel_sizes(pics, {i: view[i] for i in pics}, steady)
    posed = any('FullSheet' in str(m[1]) for m in good.values())  # packed 1:1 from single poses: only MANUAL sizes change, pivots stay
    if posed: size = dict.fromkeys(size, 1.0)
    for i, m in good.items():
        key = str(i)
        if key in MANUAL.get(name, {}): size[i] = MANUAL[name][key]
    # New density: the standing cels keep their average area in the world.
    area = lambda im: float((np.asarray(im)[..., 3] >= 128).sum()) ** .5
    ratio = np.median([area(pics[i]) / size[i] / area(fr[i][1]) for i in good if i in steady])
    K = 1.0
    for i, (_, im, _) in fr.items():
        w, h = (pics[i].width / size[i], pics[i].height / size[i]) if i in good else (im.width * ratio, im.height * ratio)
        K = min(K, (cell - 8) / max(w, h))
    density = ppu * ratio * K
    canvasW, ground = 900, 700; placed = {}; old = {}
    for i, (_, im, box) in fr.items():
        r = d['frameRects'][i]; art = pics[i] if i in good else im; f = K / size[i] if i in good else ratio * K
        art = art if abs(f - 1) < .004 else art.resize((max(1, round(art.width * f)), max(1, round(art.height * f))), Image.LANCZOS)
        old[i] = dict(px=r['pivotX'] * r['width'] - box[0], gap=(r['height'] - box[3] - r['pivotY'] * r['height']) / ppu, box=box)
        placed[i] = art
    hover = np.median([old[i]['gap'] for i in steady]) > .07
    def silhouette(i):
        c = np.zeros((900, canvasW), bool); a = np.asarray(placed[i])[..., 3] >= 128; y = 800 - a.shape[0]; x = (canvasW - a.shape[1]) // 2; c[y:800, x:x + a.shape[1]] = a; return c
    refs = {v: silhouette(first[v]) for v in first}; pivot = {}
    for i in placed:
        if i in extra: pivot[i] = old[i]['px'] * ratio * K; continue
        if posed: pivot[i] = old[i]['px'] / fr[i][1].width * placed[i].width; continue
        v = view[i]; f0 = first[v]; im0 = fr[f0][1]; at = (canvasW - placed[f0].width) / 2 + old[f0]['px'] / im0.width * placed[f0].width
        if i == f0: dx = 0
        else:
            h0 = placed[f0].height; a = silhouette(i); ref = refs[v]
            if i in steady and not hover: rows_ = slice(800 - int(h0 * .9), 800 - int(h0 * .35))
            else: rows_ = slice(0, 900)
            dx = best_shift(ref[rows_], a[rows_])
        pivot[i] = at - dx - (canvasW - placed[i].width) // 2
    atlas = Image.new('RGBA', (cell * cols, H)); rects = [dict(r) for r in d['frameRects']]; mask = None
    mf = before / f'{name}_VariantMask.dxt5z'
    if mf.exists():
        mw, mh = cell * cols // 2, H // 2; rawm = gzip.decompress(mf.read_bytes()); oldMask = Image.frombytes('RGBA', (mw, mh), rawm[:mw * mh // 2], 'bcn', 1).transpose(Image.FLIP_TOP_BOTTOM).convert('RGB'); mask = Image.new('RGB', (mw, mh))
    pad = 2
    for i in range(cols * rows):
        j = i if i in placed else min(placed); art = placed[j]
        x = i % cols * cell + (cell - art.width) // 2; y = i // cols * cell + cell - 4 - art.height
        atlas.paste(art, (x, y)); l = min(pad, x % cell); w = art.width + 2 * pad; h = art.height + 2 * pad
        gap = max(0.0, old[j]['gap']) * density; b = y + art.height + pad  # lower edge of the rect, from the top
        h = max(h, int(np.ceil(2.1 * (gap - pad))))  # the loader takes pivots down to -0.5: a high small cel gets empty rows on top
        assert b - h >= y // cell * cell, (name, i)
        rects[i] = dict(x=x - pad, y=H - b, width=w, height=h, pivotX=float(np.clip((pivot[j] + pad) / w, 0, 1)), pivotY=float((pad - gap) / h))
        if rects[i]['pivotY'] < -.5: raise ValueError(f'{name} {i} pivot')
        if mask:
            r = d['frameRects'][j]; bx = old[j]['box']; m = 3; ox = r['x'] + bx[0]; oy = H - r['y'] - r['height'] + bx[1]; ow, oh = bx[2] - bx[0], bx[3] - bx[1]
            a = np.asarray(art)[..., 3] >= 128; ys, xs = np.where(a); nx0, ny0, nw, nh = x + int(xs.min()), y + int(ys.min()), int(xs.max() - xs.min()) + 1, int(ys.max() - ys.min()) + 1
            sx, sy = nw / ow, nh / oh; box = ((ox - m) / 2, (oy - m) / 2, (ox + ow + m) / 2, (oy + oh + m) / 2)
            tw, th = max(1, round((ow + 2 * m) * sx / 2)), max(1, round((oh + 2 * m) * sy / 2))
            mask.paste(oldMask.resize((tw, th), Image.BILINEAR, box=box), (round((nx0 - m * sx) / 2), round((ny0 - m * sy) / 2)))
    actions = json.loads(json.dumps(d['actions']))
    for a in actions:
        for x in a['directions']: x['frames'] = [SWAP.get(name, {}).get(f, f) for f in x['frames']] if a['name'] == 'attack' else x['frames']
    layout = dict(d, actions=actions, pixelsPerUnit=round(float(density), 3), frameRects=rects)
    colour = encode_chain(np.ascontiguousarray(bleed(np.asarray(atlas))[::-1]), 1)
    blobs = {name: colour}
    if mask:
        ma = np.dstack([np.asarray(mask), np.full((mask.height, mask.width), 255, np.uint8)]); blobs[name + '_VariantMask'] = to_dxt1(encode_chain(np.ascontiguousarray(ma[::-1]), 1))
    for n, data in blobs.items():
        assert len(data) == len(gzip.decompress((before / (n + '.dxt5z')).read_bytes())), n
        (out / (n + '.dxt5z')).write_bytes(gzip.compress(data, 9, mtime=0))
    text = (before / f'{name}.json').read_text(encoding='utf-8-sig'); (out / f'{name}.json').write_text(json.dumps(layout, indent=2 if '\n' in text.strip() else None), encoding='utf-8')
    atlas.save(out / f'{name}.png')
    if mask: Image.fromarray(ma).save(out / f'{name}_VariantMask.png')
    if install:
        shutil.copy(out / f'{name}.json', M.ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD')
        for n in blobs: shutil.copy(out / (n + '.dxt5z'), M.ROOT / 'Assets/StreamingAssets/HdArt/Monsters/HD'); shutil.copy(out / (n + '.png'), ORIGINALS)
    preview(name, layout, d, fr, view, out); all_views(name, layout, view, out)
    odd = {i: round(s, 2) for i, s in size.items() if s != 1}; extras = sorted(extra); lost = len([i for i in good if seen.get(i, 0) <= 1])
    info = {str(i): dict(old=[old[i]['px'] , old[i]['gap'], *old[i]['box'], ppu], new=[pivot[i], max(0, old[i]['gap']), placed[i].width, placed[i].height, density]) for i in placed}
    (out / 'info.json').write_text(json.dumps(info))
    return f'{name:13} density {ppu:g}->{density:.0f} K{K:.2f} hover {hover} kept {sorted(set(fr) - set(good))} evened {odd} unmeasured {lost} extra {extras}'


def all_views(name, new, view, out):
    H = new['cellSize'] * new['rows']; dec = Image.open(out / f'{name}.png'); line = Image.new('RGB', (1880, 5 * 74 + 12), (66, 70, 82)); dr = ImageDraw.Draw(line); dr.text((2, 0), name, fill='yellow')
    zoom = 56 / np.median([new['frameRects'][f]['height'] for f in new['actions'][0]['directions'][4]['frames']])
    for k, v in enumerate((4, 5, 6, 7, 0)):
        ids = []
        for a in new['actions']:
            if a['name'] != 'defeated': ids += [f for f in a['directions'][v]['frames'] if f not in ids]
        step = min(94, 1880 // len(ids)); gy = 12 + k * 74 + 70
        for q, f in enumerate(ids):
            r = new['frameRects'][f]; c = dec.crop((r['x'], H - r['y'] - r['height'], r['x'] + r['width'], H - r['y'])); c = c.resize((max(1, round(c.width * zoom)), max(1, round(c.height * zoom))), Image.LANCZOS)
            line.paste(c, (round(q * step + step / 2 - r['pivotX'] * c.width), round(gy - (1 - r['pivotY']) * c.height)), c); dr.text((q * step + 2, gy - 68), str(f), fill='white')
    line.save(out / 'views.png')


def preview(name, new, d, fr, view, out):
    """Two rows per view (front and side), at the game's proportions: shipped above, repacked below."""
    cell, H = new['cellSize'], new['cellSize'] * new['rows']; dec = Image.open(out / f'{name}.png'); sheets = []
    unit = 96; line = Image.new('RGB', (1880, 4 * 100 + 14), (66, 70, 82)); dr = ImageDraw.Draw(line); dr.text((2, 1), name, fill='yellow')
    tall = np.median([im.height for a, im, _ in fr.values() if a in ('idle', 'walk')]) / d['pixelsPerUnit']; zoom = 74 / tall
    before = M.atlas(name, d)
    for k, v in enumerate((4, 6)):
        ids = []
        for a in d['actions']:
            if a['name'] != 'defeated': ids += [f for f in a['directions'][v]['frames'] if f not in ids]
        step = min(100, 1880 // len(ids))
        for n, (lay, src) in enumerate(((d, before), (new, dec))):
            gy = 14 + k * 200 + n * 100 + 94
            dr.line((0, gy, 1880, gy), fill=(92, 96, 108))
            for q, f in enumerate(ids):
                r = lay['frameRects'][f]; s = zoom / lay['pixelsPerUnit']; c = src.crop((r['x'], H - r['y'] - r['height'], r['x'] + r['width'], H - r['y'])); c = c.resize((max(1, round(c.width * s)), max(1, round(c.height * s))), Image.LANCZOS)
                line.paste(c, (round(q * step + step / 2 - r['pivotX'] * c.width), round(gy - (1 - r['pivotY']) * c.height)), c)
                if n == 0 and k == 0: dr.text((q * step + 2, 14), f'{fr[f][0][:2]}{f}', fill='white')
    line.save(out / 'preview.png')


def guarded(a):
    try: return run(*a)
    except Exception as e:
        import traceback; return f'{a[0]:13} FAILED {type(e).__name__}: {e} {traceback.format_exc().splitlines()[-3].strip()}'


if __name__ == '__main__':
    names = [a for a in sys.argv[1:] if not a.startswith('--')]
    with ProcessPoolExecutor(8, max_tasks_per_child=1) as pool:
        for line in pool.map(guarded, [(n, '--install' in sys.argv) for n in names]): print(line, flush=True)
