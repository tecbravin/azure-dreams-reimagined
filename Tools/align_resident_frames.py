"""Aligns the frames of one resident atlas inside each facing group (head size, head/torso x, feet y).

Usage: align_resident_frames.py <atlas.png> <atlas.json> <first:last> [<first:last> ...]
Each group is normalised against its own median: head width -> scale about the feet, head+shoulder
centroid -> x, lowest opaque row -> y. Cell size, pivot and the JSON stay unchanged.
"""
import json, sys
import numpy as np
from PIL import Image

def measure(cell):
    a = cell[..., 3] > 10
    ys = np.where(a.any(1))[0]; xs = np.where(a.any(0))[0]
    top, bot = ys[0], ys[-1]
    h = bot - top
    band = a[top:top + max(2, int(h * 0.30))]
    hx = np.where(band.any(0))[0]
    head_w = hx[-1] - hx[0] + 1
    upper = a[top:top + max(2, int(h * 0.40))]
    cols = np.arange(a.shape[1])
    cx = (upper.sum(0) * cols).sum() / max(1, upper.sum())
    return dict(top=top, bot=bot, head_w=head_w, cx=cx, h=h)

def main(png, js, groups):
    d = json.load(open(js)); cs, cols = d["cellSize"], d["columns"]
    im = Image.open(png).convert("RGBA"); out = im.copy()
    for g in groups:
        first, last = map(int, g.split(":"))
        idx = list(range(first, last + 1))
        cells = {}
        for i in idx:
            x0, y0 = (i % cols) * cs, (i // cols) * cs
            cells[i] = im.crop((x0, y0, x0 + cs, y0 + cs))
        m = {i: measure(np.asarray(cells[i])) for i in idx}
        ref_w = float(np.median([m[i]["head_w"] for i in idx]))
        ref_cx = float(np.median([m[i]["cx"] for i in idx]))
        ref_bot = float(np.median([m[i]["bot"] for i in idx]))
        for i in idx:
            s = ref_w / m[i]["head_w"]
            s = 1.0 if abs(s - 1) < 0.04 else float(np.clip(s, 0.9, 1.1))
            c = cells[i]
            if s != 1.0:
                c = c.resize((round(cs * s), round(cs * s)), Image.LANCZOS)
            # position of the measured anchors after scaling
            cx = m[i]["cx"] * s; bot = m[i]["bot"] * s
            dx = round(ref_cx - cx); dy = round(ref_bot - bot)
            canvas = Image.new("RGBA", (cs, cs), (0, 0, 0, 0))
            canvas.alpha_composite(c, (dx, dy)) if dx >= 0 and dy >= 0 else canvas.paste(c, (dx, dy), c)
            x0, y0 = (i % cols) * cs, (i // cols) * cs
            out.paste(canvas, (x0, y0))
            print(i, "scale %.3f dx %d dy %d" % (s, dx, dy))
    out.save(png)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3:])
