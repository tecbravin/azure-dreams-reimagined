"""Soften interior detail of an atlas: blur colour inside the silhouette (alpha preserved) and mix with the original.
Usage: soften_resident_shapes.py <in.png> <out.png> [radius mix]"""
import sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1:3]; r = float(sys.argv[3]) if len(sys.argv) > 3 else 1.6; mix = float(sys.argv[4]) if len(sys.argv) > 4 else 0.6
im = Image.open(src).convert("RGBA"); a = np.asarray(im).astype(float); al = a[..., 3:4] / 255
pre = Image.fromarray(np.clip(a[..., :3] * al, 0, 255).astype(np.uint8), "RGB").filter(ImageFilter.GaussianBlur(r))
aa = Image.fromarray(a[..., 3].astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(r))
pb = np.asarray(pre).astype(float); ab = np.maximum(np.asarray(aa).astype(float)[..., None] / 255, 1e-3)
soft = np.clip(pb / ab, 0, 255)
out = a.copy(); inside = al > 0.5
out[..., :3] = np.where(inside, a[..., :3] * (1 - mix) + soft * mix, a[..., :3])
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA").save(dst)
