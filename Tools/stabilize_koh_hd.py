"""Stabilises Koh's HD locomotion atlas (17 columns x 8 rows, cell 192) against 'morphing'.

Per row (facing) and gait group (columns 0-8 walk/idle, 9-16 run) each frame gets:
  * head width pulled toward the row median (all gaits) (scale about the feet, only if >4% off, half correction, clamp 0.96-1.04),
  * head centroid moved to the group's median x,
  * mean RGB pulled toward the group median (gain clamp 0.90-1.10).
Vertical placement is untouched (run frames really are airborne). JSON unchanged.
Usage: stabilize_koh_hd.py <atlas.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image

CS, COLS, ROWS = 192, 17, 8
GROUPS = [range(0, 9), range(9, 17)]

def measure(cell):
    m = cell[..., 3] > 128
    if m.sum() < 50: return None
    ys = np.where(m.any(1))[0]; top, bot = ys[0], ys[-1]; h = bot - top
    band = m[top:top + max(2, int(h * .30))]
    hx = np.where(band.any(0))[0]
    cols = np.arange(m.shape[1])
    cx = (band.sum(0) * cols).sum() / max(1, band.sum())
    return dict(head_w=hx[-1] - hx[0] + 1, cx=cx, bot=bot, rgb=cell[m][:, :3].mean(0))

def main(src, dst):
    im = Image.open(src).convert("RGBA"); out = im.copy()
    for r in range(ROWS):
        row_w = []
        for c in range(COLS):
            mm = measure(np.asarray(im.crop((c * CS, r * CS, (c + 1) * CS, (r + 1) * CS))).astype(float))
            if mm: row_w.append(mm["head_w"])
        rw = float(np.median(row_w))
        for g in GROUPS:
            cells, ms = {}, {}
            for c in g:
                cell = im.crop((c * CS, r * CS, (c + 1) * CS, (r + 1) * CS))
                mm = measure(np.asarray(cell).astype(float))
                if mm: cells[c], ms[c] = cell, mm
            if len(ms) < 3: continue
            rx = float(np.median([m["cx"] for m in ms.values()]))
            rc = np.median(np.array([m["rgb"] for m in ms.values()]), 0)
            for c, cell in cells.items():
                m = ms[c]
                s = rw / m["head_w"]
                s = 1.0 if abs(s - 1) < .04 else float(np.clip(1 + (s - 1) * .5, .96, 1.04))  # half correction
                a = np.asarray(cell).astype(np.float32)
                gain = np.clip(rc / np.maximum(m["rgb"], 1), .90, 1.10)
                a[..., :3] = np.clip(a[..., :3] * gain, 0, 255)
                cell = Image.fromarray(a.astype(np.uint8), "RGBA")
                bot = m["bot"]; cx = m["cx"]
                if s != 1.0:
                    n = round(CS * s)
                    cell = cell.resize((n, n), Image.LANCZOS)
                    bot *= s; cx *= s
                dx = int(round(rx - cx)); dy = int(round(m["bot"] - bot))
                canvas = Image.new("RGBA", (CS, CS), (0, 0, 0, 0))
                canvas.paste(cell, (dx, dy), cell)
                out.paste(canvas, (c * CS, r * CS))
    out.save(dst)

if __name__ == "__main__":
    main(*sys.argv[1:3])
