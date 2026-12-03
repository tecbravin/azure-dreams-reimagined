"""Re-does the volume shading of an HD resident atlas from its ORIGINAL (unshaded) PNG.

Fixes two problems of add_sprite_volume.py on mirrored residents:
  * the light came from the left only, so the dark side showed up on the left whenever the
    sprite was drawn mirrored -> shading is now left/right symmetric (top light + rim darkening);
  * frames of one facing differed in overall colour -> each frame's mean RGB is first pulled
    toward the median of its facing group (gain limited to +-12 %).
Usage: fix_resident_volume.py <original.png> <atlas.json> <out.png> [strength rim lo hi [keepmean]]
(defaults 1.1 0.9 0.70 1.18; children use 0.5 0.35 0.82 1.10)
"""
import json, sys
import numpy as np
from PIL import Image
sys.path.insert(0, __file__.rsplit("/", 1)[0] if "/" in __file__ else ".")
from add_sprite_volume import blur

def groups(d):
    parent = {}
    def find(x):
        while parent.setdefault(x, x) != x:
            parent[x] = parent[parent[x]]; x = parent[x]
        return x
    for clip in d["clips"]:
        for di, dr in enumerate(clip["directions"]):
            fr = dr["frames"]
            for f in fr: parent[find(f)] = find(fr[0])
            # same direction index shares a group across clips (walk/idle of one facing)
            parent[find(fr[0])] = find(("dir", di))
    out = {}
    for f in list(parent):
        if isinstance(f, tuple): continue
        out.setdefault(find(f), []).append(f)
    return list(out.values())

STRENGTH, RIM, LO, HI = 1.1, 0.9, .70, 1.18
KEEP_MEAN = False

def shade(rgb, alpha, strength=None):
    strength = STRENGTH if strength is None else strength
    h = blur(alpha, 22) * .5 + blur(alpha, 10) * .3 + blur(alpha, 4) * .2
    gy, gx = np.gradient(h); k = 70.0
    nx, ny, nz = -gx * k, -gy * k, np.ones_like(h)
    n = np.sqrt(nx * nx + ny * ny + nz * nz); nx, ny, nz = nx / n, ny / n, nz / n
    ly, lz = -.55, .70; l = np.sqrt(ly * ly + lz * lz)
    s = (ny * ly + nz * lz) / l; flat = lz / l
    f = 1.0 + strength * (s - flat)
    f = f - RIM * (1 - nz)          # symmetric rim darkening
    rows = np.where(alpha.max(1) > .05)[0]
    if len(rows):
        top, bot = rows[0], rows[-1]
        t = np.clip((np.arange(alpha.shape[0]) - top) / max(1, bot - top), 0, 1)[:, None]
        f = f * (1.04 - .10 * t)
    f = np.clip(f, LO, HI)
    return np.clip(rgb * f[..., None], 0, 255)

def main(src, js, dst):
    d = json.load(open(js)); cs, cols, n = d["cellSize"], d["columns"], d["frameCount"]
    im = np.asarray(Image.open(src).convert("RGBA")).astype(np.float32)
    def cell(i):
        x0, y0 = (i % cols) * cs, (i // cols) * cs
        return x0, y0
    means = {}
    for i in range(n):
        x0, y0 = cell(i); c = im[y0:y0 + cs, x0:x0 + cs]; m = c[..., 3] > 128
        if m.sum() > 50: means[i] = c[m][:, :3].mean(0)
    gain = {}
    for g in groups(d):
        ms = [means[f] for f in g if f in means]
        if len(ms) < 2: continue
        med = np.median(np.array(ms), 0)
        for f in g:
            if f in means: gain[f] = np.clip(med / np.maximum(means[f], 1), .88, 1.12)
    for i in range(n):
        x0, y0 = cell(i); c = im[y0:y0 + cs, x0:x0 + cs]
        a = c[..., 3] / 255.0
        if a.max() <= 0: continue
        rgb = c[..., :3]
        if i in gain: rgb = np.clip(rgb * gain[i], 0, 255)
        sh = shade(rgb, a)
        if KEEP_MEAN:                      # keep the cell's average brightness: volume without darkening the whole sprite
            m = a > .5
            if m.any(): sh = np.clip(sh * np.clip(rgb[m].mean() / max(1.0, sh[m].mean()), 1.0, 1.3), 0, 255)
        c[..., :3] = np.where(a[..., None] > 0, sh, c[..., :3])
        im[y0:y0 + cs, x0:x0 + cs] = c
    Image.fromarray(im.astype(np.uint8), "RGBA").save(dst)

if __name__ == "__main__":
    if len(sys.argv) >= 8: STRENGTH, RIM, LO, HI = map(float, sys.argv[4:8])
    if len(sys.argv) >= 9: KEEP_MEAN = sys.argv[8] == "keepmean"
    main(*sys.argv[1:4])
