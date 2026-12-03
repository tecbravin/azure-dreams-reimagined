"""Pool Cherrl front (0-6 <- 3), side (7-13 <- 10) and back (14-20 <- 17): replace each cel's head with the idle cel's head,
registered at the neck seam by a shift+scale search. Input must be the unshaded atlas. Usage: <in.png> <out.png>"""
import sys
import numpy as np
from PIL import Image
src, dst = sys.argv[1:3]
atlas = Image.open(src).convert("RGBA"); CS = 432
def rect(f): return (f % 8 * CS, f // 8 * CS, f % 8 * CS + CS, f // 8 * CS + CS)
JOBS = [(3, [0, 1, 2, 4, 5, 6], 138), (10, [7, 8, 9, 11, 12, 13], 150), (17, [14, 15, 16, 18, 19, 20], 150)]
for ref, frames, cut in JOBS:
    refc = atlas.crop(rect(ref))
    for f in frames:
        tgt = atlas.crop(rect(f)); ta = np.asarray(tgt).astype(float); best = None
        for k in (0.92, 0.96, 1.0, 1.04):
            for dy in range(-18, 19, 2):
                for dx in range(-12, 13, 2):
                    inv = (1 / k, 0, 216 - (216 + dx) / k, 0, 1 / k, cut - (cut + dy) / k)
                    al = np.asarray(refc.transform((CS, CS), Image.Transform.AFFINE, inv, Image.Resampling.BILINEAR)).astype(float)
                    y0 = cut - 18
                    cost = np.abs(al[y0:cut, :, 3] / 255 - ta[y0:cut, :, 3] / 255).sum()
                    # penalise very large heads/shifts slightly so ties pick the gentlest fit
                    cost += 0.5 * (abs(k - 1) * 100 + abs(dy) * .2 + abs(dx) * .2)
                    if best is None or cost < best[0]: best = (cost, k, dy, dx)
        _, k, dy, dx = best
        inv = (1 / k, 0, 216 - (216 + dx) / k, 0, 1 / k, cut - (cut + dy) / k)
        al = np.asarray(refc.transform((CS, CS), Image.Transform.AFFINE, inv, Image.Resampling.BICUBIC)).astype(float)
        w = np.ones(cut)
        for i in range(3): w[cut - 1 - i] = i / 3.0
        w = w[:, None, None]; out = ta.copy()
        out[:cut] = al[:cut] * w + ta[:cut] * (1 - w)
        out[:cut, :, 3] = np.where(w[..., 0] >= 1, al[:cut, :, 3], np.maximum(al[:cut, :, 3] * w[..., 0], ta[:cut, :, 3] * (1 - w[..., 0])))
        atlas.paste(Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA"), rect(f)[:2])
        print(f, "ref", ref, "scale", k, "shift", dy, dx)
atlas.save(dst)
