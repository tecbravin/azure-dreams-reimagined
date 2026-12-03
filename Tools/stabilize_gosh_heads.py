"""Gosh: for each direction group (front 0-6, 3/4 front 7-13, side 14-20, back-diag 21-27, back 28-34) replace every cel's head
with the idle cel's head, registered at the neck seam by a shift+scale search. Blink cels (3, 10) keep their own eyes.
Usage: <in.png> <out.png> [frameCount]"""
import sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1:3]
atlas = Image.open(src).convert("RGBA"); CS = 432
def rect(f): return (f % 8 * CS, f // 8 * CS, f % 8 * CS + CS, f // 8 * CS + CS)
JOBS = [(2, [0, 1, 3, 4, 5, 6], 149), (9, [7, 8, 10, 11, 12, 13], 160), (16, [14, 15, 17, 18, 19, 20], 160),
        (23, [21, 22, 24, 25, 26, 27], 159), (30, [28, 29, 31, 32, 33, 34], 158)]
BLINK = {3: (85, 135), 10: (85, 135)}
for ref, frames, cut in JOBS:
    refc = atlas.crop(rect(ref))
    for f in frames:
        tgt = atlas.crop(rect(f)); ta = np.asarray(tgt).astype(float); best = None
        for k in (0.94, 0.97, 1.0, 1.03, 1.06):
            for dy in range(-10, 11, 2):
                for dx in range(-10, 11, 2):
                    inv = (1 / k, 0, 216 - (216 + dx) / k, 0, 1 / k, cut - (cut + dy) / k)
                    al = np.asarray(refc.transform((CS, CS), Image.Transform.AFFINE, inv, Image.Resampling.BILINEAR)).astype(float)
                    y0 = cut - 20
                    cost = np.abs(al[y0:cut, :, 3] / 255 - ta[y0:cut, :, 3] / 255).sum()
                    cost += 0.5 * (abs(k - 1) * 100 + abs(dy) * .2 + abs(dx) * .2)
                    if best is None or cost < best[0]: best = (cost, k, dy, dx)
        _, k, dy, dx = best
        inv = (1 / k, 0, 216 - (216 + dx) / k, 0, 1 / k, cut - (cut + dy) / k)
        al = np.asarray(refc.transform((CS, CS), Image.Transform.AFFINE, inv, Image.Resampling.BICUBIC)).astype(float)
        if f in BLINK:
            r0, r1 = BLINK[f]
            diff = np.abs(al[..., :3] - ta[..., :3]).sum(-1) * (ta[..., 3] > 100) * (al[..., 3] > 100)
            m = np.zeros((CS, CS)); m[r0:r1] = (diff[r0:r1] > 90)
            m = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(3))
            m = np.asarray(m).astype(float)[..., None] / 255
            al = al * (1 - m) + ta * m
        w = np.ones(cut)
        for i in range(3): w[cut - 1 - i] = i / 3.0
        w = w[:, None, None]; out = ta.copy()
        out[:cut] = al[:cut] * w + ta[:cut] * (1 - w)
        out[:cut, :, 3] = np.where(w[..., 0] >= 1, al[:cut, :, 3], np.maximum(al[:cut, :, 3] * w[..., 0], ta[:cut, :, 3] * (1 - w[..., 0])))
        atlas.paste(Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA"), rect(f)[:2])
        print(f, "ref", ref, "scale", k, "shift", dy, dx, flush=True)
atlas.save(dst)
