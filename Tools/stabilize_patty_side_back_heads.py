"""Patty: replace the head of walk/idle cels with the idle cel's head (side ref 10, back ref 17), registered to each
cel's own neck by a small shift search, respecting per-cel frameScales/framePivots. Side blink cel 27 keeps its own
closed eyes (patched onto the reference head). Input: unshaded atlas. Usage: <in.png> <json> <out.png>"""
import json, sys
import numpy as np
from PIL import Image
src, js, dst = sys.argv[1:4]
atlas = Image.open(src).convert("RGBA"); d = json.load(open(js)); CS = 432
def rect(f): return (f % 8 * CS, f // 8 * CS, f % 8 * CS + CS, f // 8 * CS + CS)
GROUPS = {10: [7, 8, 9, 11, 12, 13, 26, 27], 17: [14, 15, 16, 18, 19, 20, 31, 32]}
CUT_REF = 155
EYE_REF = (166, 98, 226, 142)   # eye box in the side reference cel (left, top, right, bottom)
def feet(f): return 432 - d["framePivots"][f]["y"] * 432
for ref, frames in GROUPS.items():
    refc = atlas.crop(rect(ref)); rs = d["frameScales"][ref]; feet_r = feet(ref)
    for f in frames:
        tgt = atlas.crop(rect(f)); s = d["frameScales"][f]; feet_t = feet(f); k = s / rs
        cut = int(round(feet_t + (CUT_REF - feet_r) / k)); ta = np.asarray(tgt).astype(float)
        def warp(dy, dx, res):
            inv = (k, 0, 216 - k * (216 + dx), 0, k, feet_r - k * (feet_t + dy))
            return refc.transform((CS, CS), Image.Transform.AFFINE, inv, res)
        best = None
        for dy in range(-16, 17):
            for dx in range(-8, 9):
                al = np.asarray(warp(dy, dx, Image.Resampling.BILINEAR)).astype(float)
                y0 = cut - 16
                cost = np.abs(al[y0:cut, :, 3] - ta[y0:cut, :, 3]).sum() / 255 + 0.1 * (abs(dy) + abs(dx))
                if best is None or cost < best[0]: best = (cost, dy, dx)
        _, dy, dx = best
        aligned = warp(dy, dx, Image.Resampling.BICUBIC); al = np.asarray(aligned).astype(float)
        if f == 27:   # keep this cel's closed eyes
            # eye box in target raw coordinates
            x0 = int(216 + (EYE_REF[0] - 216) / k + dx); x1 = int(216 + (EYE_REF[2] - 216) / k + dx)
            y0e = int(feet_t + (EYE_REF[1] - feet_r) / k + dy); y1 = int(feet_t + (EYE_REF[3] - feet_r) / k + dy)
            mask = np.zeros((CS, CS)); mask[y0e:y1, x0:x1] = 1
            from PIL import ImageFilter
            m = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(float)[..., None] / 255
            al = al * (1 - m) + ta * m
        w = np.ones(cut)
        for i in range(3): w[cut - 1 - i] = i / 3.0
        w = w[:, None, None]; out = ta.copy()
        out[:cut] = al[:cut] * w + ta[:cut] * (1 - w)
        out[:cut, :, 3] = np.where(w[..., 0] >= 1, al[:cut, :, 3], np.maximum(al[:cut, :, 3] * w[..., 0], ta[:cut, :, 3] * (1 - w[..., 0])))
        atlas.paste(Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA"), rect(f)[:2])
        print(f, "ref", ref, "k", round(k, 3), "cut", cut, "shift", dy, dx)
atlas.save(dst)
