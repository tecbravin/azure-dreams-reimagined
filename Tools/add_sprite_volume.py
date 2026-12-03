"""Adds soft volume shading to HD resident atlases (cell by cell).

Height field = blurred alpha; light from upper-left-front; multiplicative shade on RGB only,
so colours, alpha, layout and the JSON stay untouched. Usage: add_sprite_volume.py <atlas.png> <atlas.json>
"""
import json, sys
import numpy as np
from PIL import Image

def box(a, r):
    k = 2 * r + 1
    p = np.pad(a, ((r, r), (r, r)), mode="edge")
    c = np.cumsum(np.cumsum(p, 0), 1)
    c = np.pad(c, ((1, 0), (1, 0)))
    return (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)

def blur(a, r, passes=3):
    for _ in range(passes): a = box(a, r)
    return a

def shade_cell(rgb, alpha, strength=1.1):
    h = blur(alpha, 22) * 0.5 + blur(alpha, 10) * 0.3 + blur(alpha, 4) * 0.2
    gy, gx = np.gradient(h)
    k = 70.0
    nx, ny, nz = -gx * k, -gy * k, np.ones_like(h)
    n = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx, ny, nz = nx / n, ny / n, nz / n
    lx, ly, lz = -0.45, -0.55, 0.70
    l = np.sqrt(lx * lx + ly * ly + lz * lz)
    s = (nx * lx + ny * ly + nz * lz) / l
    flat = lz / l
    f = 1.0 + strength * (s - flat)
    ys = np.linspace(0, 1, alpha.shape[0])[:, None]
    # Rows are normalised to the sprite's own height so the underside darkens, not the cell bottom.
    rows = np.where(alpha.max(1) > 0.05)[0]
    if len(rows):
        top, bot = rows[0], rows[-1]
        t = np.clip((np.arange(alpha.shape[0]) - top) / max(1, bot - top), 0, 1)[:, None]
        f = f * (1.04 - 0.10 * t)
    f = np.clip(f, 0.68, 1.22)
    out = rgb * f[..., None]
    return np.clip(out, 0, 255)

def main(png, js):
    d = json.load(open(js)); cs, cols, n = d["cellSize"], d["columns"], d["frameCount"]
    im = np.asarray(Image.open(png).convert("RGBA")).astype(np.float32)
    for i in range(n):
        x0, y0 = (i % cols) * cs, (i // cols) * cs
        cell = im[y0:y0 + cs, x0:x0 + cs]
        alpha = cell[..., 3] / 255.0
        if alpha.max() <= 0: continue
        cell[..., :3] = np.where(alpha[..., None] > 0, shade_cell(cell[..., :3], alpha), cell[..., :3])
        im[y0:y0 + cs, x0:x0 + cs] = cell
    Image.fromarray(im.astype(np.uint8), "RGBA").save(png)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
