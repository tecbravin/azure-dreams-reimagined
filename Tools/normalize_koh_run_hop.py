"""Plants Koh's HD run frames (columns 9-16) on the ground: shifts each frame down so its lowest
opaque pixel matches the walk cycle (row 158), removing the airborne hop of the run cycle."""
import sys
import numpy as np
from PIL import Image
path = sys.argv[1]
CELL, GROUND, FIRST, LAST = 192, 158, 9, 16
im = np.array(Image.open(path).convert('RGBA'))
for r in range(im.shape[0] // CELL):
    for k in range(FIRST, LAST + 1):
        y0, x0 = r * CELL, k * CELL
        cell = im[y0:y0 + CELL, x0:x0 + CELL].copy()
        rows = np.where((cell[:, :, 3] > 20).any(1))[0]
        if len(rows) == 0: continue
        shift = GROUND - rows.max()
        if shift <= 0: continue
        out = np.zeros_like(cell)
        out[shift:] = cell[:CELL - shift]
        im[y0:y0 + CELL, x0:x0 + CELL] = out
Image.fromarray(im).save(path)
