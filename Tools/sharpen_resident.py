"""Mild unsharp mask on the colour inside the silhouette (alpha untouched). Usage: sharpen_resident.py <in.png> <out.png> [radius percent]"""
import sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1:3]; r = float(sys.argv[3]) if len(sys.argv) > 3 else 1.2; pct = int(sys.argv[4]) if len(sys.argv) > 4 else 60
im = Image.open(src).convert("RGBA"); a = np.asarray(im)
sh = np.asarray(im.convert("RGB").filter(ImageFilter.UnsharpMask(radius=r, percent=pct, threshold=2)))
out = a.copy(); m = a[..., 3] > 128; out[..., :3] = np.where(m[..., None], sh, a[..., :3])
Image.fromarray(out, "RGBA").save(dst)
