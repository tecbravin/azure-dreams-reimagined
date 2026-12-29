"""Replaces HD monster cels that were drawn in the wrong direction or as another monster, using only approved cels of the same view.

  python Tools/fix_monster_hd_cels.py [Name ...] [--install]
Starts from ArtExperiments/<Name>HD/CelFixV1/Before (first installed version, kept there). After repack_monster_hd_uniform.py or a
DefeatV2/pack.py of one of these species, delete that Before and run this again. Writes CelFixV1/preview.png.
`match` measures a cel against the standing one, `bright` evens two sheets. Ops: tilt (degrees, + leans to the right: backwards for a monster that looks left), low (pixels the body sinks into its legs), size.
"""
import json, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import cv2, numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
import even_monster_hd_frames as E
import monster_hd_pose as P
ROOT = P.ROOT


def placed(s, i):
    a, m = s.cut(i); r = s.d['frameRects'][i]; return a, m, r['pivotX'] * a.width, (1 - r['pivotY']) * a.height


def pose(s, src, tilt=0, low=0, size=1., waist=(.72, .92), about=0., gain=1.):
    """A cel of the same view leaned around its feet (or around a point `about` of its height above them)."""
    a, m, px, foot = placed(s, src)
    if size != 1: a, m = E.resized(a, size), E.resized(m, size); px *= size; foot *= size
    if low: a, m = E.stretch(a, -low, waist), E.stretch(m, -low, waist)
    if tilt:
        n = 90; out = []
        for im in (a, m):
            c = Image.new('RGBA', (im.width + 2 * n, im.height + 2 * n)); c.paste(im, (n, n))
            out.append(c.convert('RGBa').rotate(-tilt, Image.BICUBIC, center=(px + n, foot + n - about * a.height)).convert('RGBA'))
        a, m = out; px += n; foot += n; foot = max(foot, np.where((np.asarray(a)[..., 3] > 127).any(1))[0][-1] + 1) if not about else foot
    if gain != 1: q = np.asarray(a).astype(float).copy(); q[..., :3] *= gain; a = Image.fromarray(np.clip(q, 0, 255).astype(np.uint8), 'RGBA')
    return a, m, px, foot


def cycles(s, action, **views):
    """New order for an action: v0..v4 = front, front diagonal, side, back diagonal, back; ticks kept."""
    x = next(a for a in s.d['actions'] if a['name'] == action)
    for k, c in enumerate(x['directions']):
        f = views.get(f'v{abs(4 - k)}')
        if f: assert len(f) == len(c['frames']), (s.name, action, k); c['frames'] = list(f)


def recoil(s, pairs, a=9, b=4): return {c + j: pose(s, src, t) for c, src in pairs for j, t in enumerate((a, b))}


def griffon(s):
    # Struck: three views showed another direction. The wings of the back diagonal were orange only while standing and walking.
    cels = recoil(s, ((52, 5), (54, 10), (56, 15))); cels[58] = pose(s, 20, low=9); cels[59] = pose(s, 20, low=4)
    for i in range(15, 20): cels[i] = (red_wing(cels.get(i, placed(s, i))[0]), *placed(s, i)[1:])
    for c, t in ((56, 9), (57, 4)):
        a = red_wing(placed(s, 15)[0]); keep = s.cut; s.cut = lambda i, a=a: (a, keep(i)[1]) if i == 15 else keep(i); cels[c] = pose(s, 15, t); s.cut = keep
    return cels


def red_wing(im):
    q = np.asarray(im).astype(np.float32).copy(); r, g, b = q[..., 0], q[..., 1], q[..., 2]; h, w = r.shape; xs = np.arange(w)[None]
    k = np.clip((g / np.maximum(r, 1) - .34) / .12, 0, 1) * (r > g * 1.12) * (g > b * 1.15)
    k = np.maximum(k, (r > 170) * (b > 95) * (r > g * 1.04)) * (xs > w * .48) * (np.arange(h)[:, None] < h * .66)  # its white glints too
    _, tag, stat, _ = cv2.connectedComponentsWithStats((k > .3).astype(np.uint8)); k = k * (stat[tag, 4] > 500) * (tag > 0)  # the wing, not a glint on the hip
    t = np.clip((.3 * r + .59 * g + .11 * b) / 190, 0, 1.15) ** 1.25; red = np.stack([16 + 170 * t, 8 + 56 * t, 14 + 54 * t], -1)
    q[..., :3] = q[..., :3] * (1 - k[..., None]) + red * k[..., None]; return Image.fromarray(np.clip(q, 0, 255).astype(np.uint8), 'RGBA')


def mandara(s):
    # Asleep from behind it was walking; the shield and the staff changed hands in the last attack and casting cels.
    cels = {c + j: pose(s, src, low=n) for c, src in ((59, 59), (62, 62)) for j, n in enumerate((9, 12, 14))}
    cels.update({71: pose(s, 15, 8), 72: pose(s, 15, 3)})
    cycles(s, 'attack', v0=(25, 26, 25), v1=(28, 29, 28), v2=(31, 32, 31), v3=(15, 35, 36)); cycles(s, 'magic', v1=(42, 28), v2=(44, 10)); return cels


def baloon(s):
    # Asleep it stood up on two legs: now it lies as in its first sleeping cel (the original sleeps in its idle pose) and breathes.
    cels = {c + j: pose(s, src, low=n, waist=(.45, .72)) for c, src in ((70, 70), (73, 73), (76, 8), (79, 12), (82, 16)) for j, n in enumerate((0, 3, 6))}
    cycles(s, 'sleep', v2=(76, 77, 78)); cycles(s, 'walk', v1=(4, 5, 24, 5, 4, 6, 7, 6)); return cels


def blume(s):
    # Struck from behind: the petals close and open again as from the front, instead of being gone all the time.
    body, mask, px, foot = placed(s, 77); f, fm, fx, ff = placed(s, 56); q = np.asarray(f).astype(int); red = ((q[..., 0] > q[..., 1] * 1.5) & (q[..., 3] > 0)).astype(np.uint8) * 255; red = cv2.morphologyEx(red, cv2.MORPH_CLOSE, np.ones((13, 13), np.uint8))
    cels = {}
    top = np.where((np.asarray(body)[..., 3] > 127).any(1))[0][0]
    for c, z, rise in ((76, .78, 15), (78, .9, 27)):
        n = 40; out = []
        for back, im in ((body, f), (mask, fm)):
            p = im.copy(); p.putalpha(Image.fromarray(np.minimum(red, np.asarray(im)[..., 3]))); ys = np.where(red.any(1))[0]; p = p.resize((round(p.width * z), round(p.height * z)), Image.LANCZOS)
            o = Image.new('RGBA', (body.width + 2 * n, body.height + 2 * n)); o.alpha_composite(p, (round(px + n - fx * z), round(top + n - rise - ys[0] * z))); o.alpha_composite(back, (n, n)); out.append(o)
        cels[c] = (*out, px + n, foot + n)
    cycles(s, 'hit', v3=(73, 72, 74)); return cels


def barong(s):
    # Side and back diagonal attacked from behind their own mane, or straight from the back; the front cast looking sideways.
    cels = {56: pose(s, 10, 5), 57: pose(s, 12, -5), 69: pose(s, 10, 7), 70: pose(s, 12, -3), 71: pose(s, 15, 5), 72: pose(s, 17, -5)}
    cels.update(recoil(s, ((94, 10), (96, 15)), 8, 3)); cycles(s, 'magic', v0=(52, 51)); return cels


def garuda(s):
    # Asleep it hangs from its chain: one drawing per view that sways, instead of three heads looking elsewhere.
    cels = {c + j: pose(s, src, t) for c, src in ((50, 52), (53, 54), (56, 57), (59, 59), (62, 62)) for j, t in enumerate((-4, 0, 4))}
    cels.update({68: pose(s, 67, 5), 73: pose(s, 74, 8), 48: pose(s, 49, size=.93)}); return cels


def match(s, ref, ids, head, least=.6, limits=(.84, 1.04)):
    """Cels of a view at the size of its reference cel, measured on the head (rows `head` of the silhouette)."""
    a, m = s.cut(ref); solid = np.asarray(a)[..., 3] > 127; ys = np.where(solid.any(1))[0]; t = ys[-1] - ys[0]; y0, y1 = int(ys[0] + t * head[0]), int(ys[0] + t * head[1])
    xs = np.where(solid[y0:y1].any(0))[0]; box = (int(xs[0]), y0, int(xs[-1]) + 1, y1); cels = {}; log = []
    for i in ids:
        v, z, _, _ = E.find(a, box, s.cut(i)[0]); size = float(np.clip(1 / z, *limits)) if v >= least else 1.
        log.append(f'{i}:{v:.2f}/{size:.2f}')
        if abs(size - 1) > .025: cels[i] = pose(s, i, size=size)
    print(s.name, ref, *log); return cels


def bright(s, ids, refs, cels):
    """The colours of one drawing sheet as bright as those of another."""
    gain = E.brightness(s, list(ids), list(refs)); print(s.name, 'brightness', [round(g, 2) for g in gain])
    for i in ids: a, m, px, foot = cels.get(i) or placed(s, i); cels[i] = (E.lit(a, m, gain), m, px, foot)
    return cels


def uboat(s):
    # Standing it was larger than swimming, from the front and from behind; swimming to the front it sank.
    cels = {i: pose(s, i, size=.9) for i in (0, 1, 2, 3, 60, 61, 62, 63)}
    for i in (6, 7, 8): a, m, px, foot = placed(s, i); cels[i] = (a, m, px, foot + 16)
    return cels


def propellers(s, old, here, ids, size):
    """The spinning propeller is placed in the atlas: it follows the cels that were made smaller."""
    W, H = s.art.size; d = s.d
    for i in ids:
        q, a, b = old['propellerFrames'][i], old['frameRects'][i], d['frameRects'][i]; at = [r['x'] + r['pivotX'] * r['width'] for r in (a, b)]; up = [r['y'] + r['pivotY'] * r['height'] for r in (a, b)]
        d['propellerFrames'][i] = dict(x=(at[1] + (q['x'] * W - at[0]) * size) / W, y=(up[1] + (q['y'] * H - up[0]) * size) / H, z=q['z'] * size, w=q['w'] * size)
    (ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD/UBoat.json').write_text(json.dumps(d), encoding='utf-8')


def weadog(s): i = [15 * v + j for v in range(5) for j in range(4)]; return bright(s, i, [f for f in range(75) if f not in i and f % 15 != 4], {})


def grineut(s):
    cels = {}
    for v in range(5):
        def tall(i): a = np.asarray(s.cut(i)[0])[..., 3] > 127; y = np.where(a.any(1))[0]; return y[-1] - y[0] + 1
        like = np.median([tall(5 * v + j) for j in range(5)])
        for i in (25 + 3 * v, 26 + 3 * v, 27 + 3 * v, 40 + 2 * v, 41 + 2 * v): cels[i] = pose(s, i, size=float(np.clip(like / tall(i), .86, 1)))
    return cels


def kraken(s):
    cels = {k: c for v in (0, 1, 2, 4) for k, c in match(s, 15 * v, [15 * v + j for j in range(1, 15)], (0, .55), .9).items()}
    cels.update({i: pose(s, i, size=.95) for i in range(50, 54)}); return cels  # the helmet of this view turns too much to be measured


def ashra(s): return {k: c for v in range(5) for k, c in match(s, 15 * v, [15 * v + j for j in range(1, 14)], (0, .45)).items()}


def pulunpa(s):
    # Walking and casting the body was larger than standing.
    cels = {i: pose(s, i, size=z) for v, z in enumerate((.95, .92, .86, .9)) for i in (15 + 3 * v, 16 + 3 * v, 17 + 3 * v, 30 + 2 * v, 31 + 2 * v)}; return cels


def picket(s):
    # Owner fix: several walk, attack and hit cels were drawn taller/shorter than their neighbours, causing flicker.
    scales = {23: 1.12, 28: 1.16, 32: .93, 41: .81, 44: .92, 47: .87, 48: 1.17, 50: .93, 56: .92, 70: .92}
    return {i: pose(s, i, size=z) for i, z in scales.items()}


NAMES = dict(uboat='UBoat')
FIX = {NAMES.get(f.__name__, f.__name__.capitalize()): f for f in (griffon, mandara, baloon, blume, barong, garuda, uboat, weadog, grineut, kraken, ashra, pulunpa, picket)}


def run(name, install):
    here = ROOT / 'ArtExperiments' / f'{name}HD' / 'CelFixV1'; s = E.load(name, here); old = json.loads(json.dumps(s.d))
    if s.mask.size == s.art.size: s.mask = s.mask.convert('RGB').resize((s.art.width // 2, s.art.height // 2), Image.BOX).convert('RGBA')
    cels = FIX[name](s)
    if install:
        if name == 'UBoat': s.replace(dict(cels), here); propellers(s, old, here, (60, 61, 62, 63), .9)
        else: s.replace(dict(cels), here)
    E.sheet(s, cels, here / 'preview.png'); return f'{name}: {len(cels)} cels'


if __name__ == '__main__':
    names = [a for a in sys.argv[1:] if not a.startswith('--')] or list(FIX)
    with ProcessPoolExecutor(4) as pool:
        for text in pool.map(run, names, ['--install' in sys.argv] * len(names)): print(text)
