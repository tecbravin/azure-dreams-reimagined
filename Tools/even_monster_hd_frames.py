"""Evens the cels of Dragon, Death, Maximum, Tyrant, Dreamin and Saber HD, whose sheets were drawn one by one.

The head of a reference cel is searched in the other cels of the same view (position and size). From that: one size per view, the
head on one line while standing and walking, a limit on how far a step lowers the body, and the same brightness on every sheet.
Cycles follow the original (DUNGEON.BIN groups 0 and 5). What each species needed is in PLAN.
  python Tools/even_monster_hd_frames.py [Name ...] [--install]
Starts from ArtExperiments/<Name>HD/EvenV1/Before (the first installed version, kept there). After repack_monster_hd_uniform.py or a
DefeatV2/pack.py of one of these species, delete that Before and run this again.
"""
import json, shutil, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import cv2, numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, str(Path(__file__).parent))
import monster_hd_pose as P
ROOT = P.ROOT; VIEWS = 5; PAD = 60


def every(first, step, ids): return [first + step * v + i for v in range(VIEWS) for i in ids]


# ref: reference cel of each view. head: rows of its silhouette searched. sized: cels whose measured size is trusted (minimum match).
# line: cels kept on the head line. cap: pixels a step may lower or raise the head. waist: rows that take up the difference.
# fixed: size by hand (divided by it). hops: head height over the reference. bob: standing cels made from the reference.
def dragon_cast(v):
    # Fold the neck, exhale with the extended jaw, close before returning to idle.
    # 57 and 71 face straight back, so keep the diagonal silhouette on 69.
    closed = (62, 65, 68, 56, 74)[v]
    breath = (51, 53, 55, 69, 59)[v]
    return [closed, breath, closed], [8, 21, 7]


PLAN = {
    'Dragon': dict(ref=[29, 34, 39, 44, 49], head=(0, .3), overall=.97, sized=(every(25, 5, range(5)), .85), line=every(25, 5, range(5)), cap=4, waist=(.35, .7), shift=[0, 16, 5, 18, 2],
                   bob=([0, 1, 2], [0, -2, -4], 5), sheets=[range(25, 50), range(50, 75), range(75, 100)],
                   # The second sheet has a whole walk; the first one, a different body, had supplied half of the steps.
                   cycles=dict(magic=dragon_cast, idle=lambda v: ([5 * v, 5 * v + 1, 5 * v + 2, 5 * v + 1], None), walk=lambda v: ([26 + 5 * v, 27 + 5 * v, 28 + 5 * v, 25 + 5 * v], [18, 14, 18, 14])),
                   swap={'attack': {57: 69}, 'magic': {71: 70}}),  # drawn from straight behind
    # Three sheets with three head sizes; the scythe hand and the legs keep their drawing.
    'Death': dict(ref=[0, 3, 6, 9, 12], head=(0, .27), sized=([], 1), line=range(25), cap=5, waist=(.45, .8), sheets=[],
                  # Helmet width of the second and third sheets against the first, per view.
                  fixed={f: z for v, (z2, z3) in enumerate(((1.035, 1.11), (1.09, 1.19), (1.10, 1.24), (1.0, 1.16), (1.06, 1.13)))
                         for z, ids in ((z2, (25 + 3 * v, 26 + 3 * v, 27 + 3 * v, 40 + 2 * v, 41 + 2 * v)), (z3, (50 + 3 * v, 51 + 3 * v, 52 + 3 * v, 65 + 2 * v, 66 + 2 * v))) for f in ids}),
    'Maximum': dict(ref=[0, 15, 30, 45, 60], head=(0, .45), sized=(every(0, 15, range(9)), .85), line=every(0, 15, range(9)), cap=8, waist=(.45, .75), sheets=[[f for f in range(75) if f % 15 < 5], [f for f in range(75) if 5 <= f % 15 < 10], [f for f in range(75) if f % 15 >= 10]]),
    'Tyrant': dict(ref=[0, 5, 10, 15, 20], head=(.3, .8), sized=(range(25), .6), line=range(25), cap=9, waist=(.70, .88), fixed={**{f: .9 for f in range(25, 50)}, 8: .93, 9: .91, 12: 1.0, 13: 1.0, 14: 1.0}, sheets=[range(25), range(25, 50), range(50, 75)]),
    'Dreamin': dict(ref=[0, 15, 30, 45, 60], head=(0, .5), sized=(range(75), .92), line=every(0, 15, range(7)), cap=99, waist=(.4, .7), hops={3: -9, 4: 34, 5: 78, 6: 34}, sheets=[range(75)]),
    'Saber': dict(ref=[5, 20, 35, 50, 65], head=(0, .42), sized=(every(0, 15, range(5, 9)), .85), line=every(0, 15, range(5, 9)), cap=4, waist=(.5, .8), bob=([0, 1, 2], [0, -4, -7], 15), sheets=[[f for f in range(75) if 5 <= f % 15 < 10], [f for f in range(75) if f % 15 >= 10]],
                  cycles=dict(idle=lambda v: ([15 * v, 15 * v + 1, 15 * v + 2, 15 * v + 1], None))),
}


def load(name, here):
    before = here / 'Before'; O = ROOT / 'Validation/HdMove/Originals/Monsters/HD'; J = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
    if not (before / f'{name}.png').exists():
        before.mkdir(parents=True, exist_ok=True)
        for f in (O / f'{name}.png', O / f'{name}_VariantMask.png', J / f'{name}.json'): shutil.copy(f, before)
    s = P.Sheet.__new__(P.Sheet); s.name = name; s.d = json.loads((before / f'{name}.json').read_text(encoding='utf-8-sig'))
    s.art = Image.open(before / f'{name}.png').convert('RGBA'); s.mask = Image.open(before / f'{name}_VariantMask.png').convert('RGBA')
    assert s.art.height == s.d['rows'] * P.CELL, name; return s


def dragon_standing(s):
    """The standing cels of the walking sheet were never used and stayed squeezed: taken again from the drawing, as their neighbours."""
    import monster_hd_scale as M
    raw = {(sheet, i): im for sheet, i, im in M.raw_cells('Dragon') if 'batch-1' in sheet}; new = {}
    for v in range(VIEWS):
        side, _ = s.cut(27 + 5 * v); like = side.getbbox(); drawn = next(im for (sheet, i), im in raw.items() if i == 5 * v + 2); z = (like[3] - like[1]) / drawn.height
        a = next(im for (sheet, i), im in raw.items() if i == 5 * v + 4); a = a.resize((round(a.width * z), round(a.height * z)), Image.LANCZOS); old, mask = s.cut(29 + 5 * v); box = old.getbbox(); m = mask.crop(box).resize(a.size, Image.BILINEAR); m.putalpha(a.getchannel('A'))
        q = s.d['frameRects'][29 + 5 * v]; new[29 + 5 * v] = (a, m, dict(q, pivotX=(q['pivotX'] * old.width - box[0]) / (box[2] - box[0]), pivotY=0.0, width=a.width, height=a.height))
    cut = s.cut; s.cut = lambda i: new[i][:2] if i in new else cut(i)
    for i, (_, _, q) in new.items(): s.d['frameRects'][i] = q


def flat(a, pad):
    c = Image.new('RGBA', (a.width + 2 * pad, a.height + 2 * pad), (110, 110, 110, 255)); c.alpha_composite(a, (pad, pad)); return cv2.GaussianBlur(np.asarray(c.convert('RGB')).astype(np.float32), (0, 0), 1.2)


def find(ref, box, a):
    """(match, size, x, y) of the reference's head inside another cel."""
    x0, y0, x1, y1 = box; t = flat(ref, 0)[y0:y1, x0:x1]; m = (np.asarray(ref)[y0:y1, x0:x1, 3] > 127).astype(np.float32); big = flat(a, PAD); best = (-1, 1, 0, 0)
    for z in np.arange(.80, 1.16, .02):
        w, h = round((x1 - x0) * z), round((y1 - y0) * z); T = cv2.resize(t, (w, h), interpolation=cv2.INTER_AREA); M = np.repeat(cv2.resize(m, (w, h))[..., None], 3, 2)
        r = cv2.matchTemplate(big[:max(h + 1, int(big.shape[0] * .85))], T, cv2.TM_CCOEFF_NORMED, mask=M); r[~np.isfinite(r)] = -1; _, v, _, at = cv2.minMaxLoc(r)
        if v > best[0]: best = (v, z, at[0] - PAD + w / 2, at[1] - PAD + h / 2)
    return best


def stretch(im, n, waist):
    """Everything above the waist n pixels higher (lower when negative); the rows of the waist take up the difference."""
    if not n: return im
    q = P.premul(im); up = max(n, 0); q = np.pad(q, ((up, 0), (0, 0), (0, 0))); h, w = q.shape[:2]; y0, y1 = up + (h - up) * waist[0], up + (h - up) * waist[1]
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32); return P.straight(P.sample(q, xs, np.where(ys < y0 - n, ys + n, np.where(ys < y1, y0 + (ys - y0 + n) * (y1 - y0) / (y1 - y0 + n), ys))))


def brightness(s, group, refs):
    """Mean brightness of each colour region (red, green, blue of the variant mask) over a sheet, against the reference cels."""
    def mean(ids):
        out = []
        for ch in range(3):
            v = []
            for i in ids:
                a, m = s.cut(i); a = np.asarray(a).astype(float); k = (np.asarray(m)[..., ch] > 150) & (a[..., 3] > 200)
                if k.sum() > 300: v.append((a[..., :3] @ (.299, .587, .114))[k].mean())
            out.append(np.mean(v) if len(v) >= 3 else None)
        return out
    return [float(np.clip(r / g, .85, 1.18)) if r and g and abs(r / g - 1) > .03 else 1. for r, g in zip(mean(refs), mean(group))]


def lit(a, m, gain):
    if max(abs(g - 1) for g in gain) == 0: return a
    q = np.asarray(a).astype(float).copy(); k = np.asarray(m).astype(float)[..., :3] / 255; q[..., :3] *= 1 + (k * (np.array(gain) - 1)).sum(-1, keepdims=True); return Image.fromarray(np.clip(q, 0, 255).astype(np.uint8), 'RGBA')


def resized(im, f): return im if abs(f - 1) < .004 else im.resize((max(1, round(im.width * f)), max(1, round(im.height * f))), Image.LANCZOS)


def run(name, install):
    here = ROOT / 'ArtExperiments' / f'{name}HD' / 'EvenV1'; s = load(name, here); d, plan, log = s.d, PLAN[name], []; view = {}
    for a in d['actions']:
        for k in (4, 5, 6, 7, 0):
            for f in a['directions'][k]['frames']: view.setdefault(f, 4 - k if k == 4 else k - 4 if k else 4)
    for v, r in enumerate(plan['ref']): view[r] = v
    if name == 'Dragon': dragon_standing(s)
    trust, least = plan['sized']; todo = set(plan['line']) | set(trust) | set(plan.get('fixed', {})); gains = {}
    for g in plan['sheets']:
        gain = brightness(s, list(g), plan['ref'])
        for f in g: gains[f] = gain
        if max(abs(x - 1) for x in gain): log.append(f'  sheet {min(g)}.. brightness {[round(x, 2) for x in gain]}'); todo |= {f for f in g if f in view}
    overall = plan.get('overall', 1.); cels = {}; steps = {}
    for v, r in enumerate(plan['ref']):
        a, m = s.cut(r); R = d['frameRects'][r]; feet = (1 - R['pivotY']) * a.height; solid = np.asarray(a)[..., 3] > 127; ys = np.where(solid.any(1))[0]; tall = ys[-1] - ys[0]
        y0, y1 = int(ys[0] + tall * plan['head'][0]), int(ys[0] + tall * plan['head'][1]); xs = np.where(solid[y0:y1].any(0))[0]; box = (int(xs[0]), y0, int(xs[-1]) + 1, y1)
        headx = ((box[0] + box[2]) / 2 - R['pivotX'] * a.width + plan.get('shift', [0] * 5)[v]) * overall; heady = (feet - (y0 + y1) / 2) * overall
        for f in sorted(x for x in todo | {r} if view.get(x) == v):
            b, k = s.cut(f); q = d['frameRects'][f]; px, foot = q['pivotX'] * b.width, (1 - q['pivotY']) * b.height; hit = find(a, box, b) if f in trust or f in plan['line'] else (0, 1, 0, 0)
            size = plan.get('fixed', {}).get(f, hit[1] if f in trust and hit[0] >= least and abs(hit[1] - 1) >= .03 else 1.); z = (overall if f in plan['line'] else 1.) / size
            z = min(z, (P.CELL - 6) / max(b.width, b.height)); b, k = resized(lit(b, k, gains.get(f, [1.] * 3)), z), resized(k, z); px *= z; foot *= z; n = 0
            if f in plan['line'] and hit[0] >= .55:
                px = hit[2] * z - headx; drop = heady - (foot - hit[3] * z); hop = plan.get('hops', {}).get((f - 15 * v) if name == 'Dreamin' else None)
                if hop is not None: foot += drop + hop
                elif abs(drop) > plan['cap']: n = round(drop - np.sign(drop) * plan['cap']); b, k = stretch(b, n, plan['waist']), stretch(k, n, plan['waist']); foot += max(n, 0)
                steps[f] = (round(size, 2), round(drop), n)
            cels[f] = (b, k, px, foot)
        if 'bob' in plan:
            ids, dips, step = plan['bob']; b, k, px, foot = cels[r]
            for i, n in zip(ids, dips): cels[i + step * v] = (stretch(b, n, plan['waist']), stretch(k, n, plan['waist']), px, foot)
        log.append(f'  view {v} size/drop/stretch {steps}'); steps = {}
    for a in d['actions']:
        for k, x in enumerate(a['directions']):
            v = abs(4 - k); new = plan.get('cycles', {}).get(a['name'])
            if new: f, t = new(v); x['frames'] = f; x['ticks'] = t or x['ticks'][:len(f)]
            x['frames'] = [plan.get('swap', {}).get(a['name'], {}).get(f, f) for f in x['frames']]
    if install: s.replace(cels, here)
    sheet(s, cels, here / 'preview.png'); return name + '\n' + '\n'.join(log)


def sheet(s, cels, path):
    """Each view: every cel in the order it plays, on the actor's axis and the floor."""
    d = s.d; rows = []
    for v, k in enumerate((4, 5, 6, 7, 0)):
        row = []
        for a in d['actions']:
            if a['name'] != 'defeated': row += [(a['name'], f) for f in a['directions'][k]['frames'] if (a['name'], f) not in row]
        rows.append(row)
    o = Image.new('RGB', (max(map(len, rows)) * 170, VIEWS * 215), (80, 85, 100)); pen = ImageDraw.Draw(o)
    for y, row in enumerate(rows):
        g = y * 215 + 205; pen.line((0, g, o.width, g), fill=(130, 135, 145))
        for x, (name, f) in enumerate(row):
            if f in cels: im, _, px, feet = cels[f]
            else: im, _ = s.cut(f); r = d['frameRects'][f]; px, feet = r['pivotX'] * im.width, (1 - r['pivotY']) * im.height
            z = .72; c = im.resize((round(im.width * z), round(im.height * z)), Image.LANCZOS); cx = x * 170 + 85; pen.line((cx, g - 190, cx, g), fill=(100, 105, 120)); o.paste(c, (round(cx - px * z), round(g - feet * z)), c); pen.text((x * 170 + 3, y * 215 + 2), f'{name} {f}', fill='white')
    o.save(path)


if __name__ == '__main__':
    names = [a for a in sys.argv[1:] if not a.startswith('--')] or list(PLAN)
    with ProcessPoolExecutor(5) as pool:
        for text in pool.map(run, names, ['--install' in sys.argv] * len(names)): print(text)
