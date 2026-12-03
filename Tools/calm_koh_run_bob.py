"""Reduce the vertical bob of Koh's HD run cels on the up diagonals (rows 3 and 5, cols 9-16) by shifting each whole cel
toward the mean head height (FACTOR of the deviation). Usage: calm_koh_run_bob.py <in.png> <out.png> [factor]"""
import sys
import numpy as np
from PIL import Image
src, dst = sys.argv[1:3]; F = float(sys.argv[3]) if len(sys.argv) > 3 else 0.75
im = Image.open(src).convert("RGBA"); CS = 192
for r in (3, 5):
    tops = {}
    for c in range(9, 17):
        a = np.asarray(im.crop((c * CS, r * CS, (c + 1) * CS, (r + 1) * CS)))[..., 3] > 40
        tops[c] = np.nonzero(a.any(1))[0].min()
    mean = np.mean(list(tops.values()))
    for c in range(9, 17):
        dy = int(round((mean - tops[c]) * F))
        if dy == 0: continue
        cell = im.crop((c * CS, r * CS, (c + 1) * CS, (r + 1) * CS))
        new = Image.new("RGBA", (CS, CS), (0, 0, 0, 0)); new.paste(cell, (0, dy))
        im.paste(new, (c * CS, r * CS))
        print("row", r, "col", c, "top", tops[c], "dy", dy)
im.save(dst)
