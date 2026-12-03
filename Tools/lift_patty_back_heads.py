"""Patty back cels: raise the head DY px relative to the body so it no longer sinks into the shoulders. Piecewise vertical remap:
output rows above (cut-A) take source rows shifted by DY (head moves up); rows in [cut-A, cut+B] stretch the shoulder band; rows below keep.
Usage: <in.png> <json> <out.png> [DY]"""
import json, sys
import numpy as np
from PIL import Image
src, js, dst = sys.argv[1:4]; DY = float(sys.argv[4]) if len(sys.argv) > 4 else 10
atlas = Image.open(src).convert("RGBA"); d = json.load(open(js)); CS = 432
def rect(f): return (f % 8 * CS, f // 8 * CS, f % 8 * CS + CS, f // 8 * CS + CS)
def feet(f): return 432 - d["framePivots"][f]["y"] * 432
FRAMES = [14, 15, 16, 17, 18, 19, 20, 31, 32, 33, 34]
REF = 17; CUT_REF = 155; A, B = 12, 60
for f in FRAMES:
    k = d["frameScales"][f] / d["frameScales"][REF]
    cut = feet(f) + (CUT_REF - feet(REF)) / k
    a, b = cut - A, cut + B; dy = DY * k
    ys = np.arange(CS, dtype=float)
    old = np.where(ys <= a, ys + dy, np.where(ys >= b, ys, a + dy + (ys - a) * (b - a - dy) / (b - a)))
    t = np.asarray(atlas.crop(rect(f))).astype(float)
    t = t * np.stack([t[..., 3] / 255] * 3 + [np.ones_like(t[..., 3])], -1)   # premultiply
    i0 = np.clip(np.floor(old).astype(int), 0, CS - 1); i1 = np.clip(i0 + 1, 0, CS - 1); fr = (old - np.floor(old))[:, None, None]
    o = t[i0] * (1 - fr) + t[i1] * fr
    al = o[..., 3:4]; rgb = np.where(al > 1e-3, o[..., :3] / np.maximum(al / 255, 1e-3), 0)
    res = np.concatenate([np.clip(rgb, 0, 255), al], -1).astype(np.uint8)
    atlas.paste(Image.fromarray(res, "RGBA"), rect(f)[:2]); print(f, "cut", round(cut), "dy", round(dy, 1))
atlas.save(dst)
