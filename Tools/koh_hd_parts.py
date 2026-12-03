"""Semantic part maps for the retail Koh sheet (hair, skin, vest, shirt/gloves, belt, trousers, boots, pouch, eyes, outline).

The 57 retail colours are shading ramps, so the part of a pixel is decided from hue/saturation/value plus its height inside
the frame's bounding box (rules in classify()).  Output (ArtExperiments/KohHDBase/parts/):
  parts-sheet-x{S}.png     whole 17x5 sheet in flat part colours (what GPT should receive as the 'colour key')
  parts-labelled-x{S}.png  five idle frames (one per view) with part names printed on a legend strip
  frames/rRR_cCC_parts.png per-frame part map, 64*S px, same framing as the other guides
  parts-index.png          raw 64x64-cell index map (1 channel = part id) for tools
  parts.json               part ids, colours, per-part pixel counts
Usage: python Tools/koh_hd_parts.py [--scale 8]
"""
import argparse, colorsys, json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

import koh_hd_base as base

PARTS = [  # id, name, flat colour (RGB), meaning
    (0, 'background', (0, 0, 0), 'transparent'),
    (1, 'outline', (30, 30, 30), 'near-black contour and deep shadow lines'),
    (2, 'hair', (255, 120, 0), 'spiky red-orange hair, ponytail and bangs'),
    (3, 'skin', (255, 200, 150), 'face, neck, hands where bare'),
    (4, 'eyes', (0, 140, 255), 'blue eyes/brows (front views only)'),
    (5, 'vest', (220, 0, 90), 'crimson-magenta vest/scarf collar'),
    (6, 'shirt', (230, 230, 210), 'grey-white sleeves, gloves and wraps'),
    (7, 'belt', (255, 220, 0), 'gold belt/buckle and trim'),
    (8, 'trousers', (150, 90, 30), 'brown trousers'),
    (9, 'boots', (110, 40, 20), 'dark brown boots'),
    (10, 'pouch', (30, 200, 60), 'green backpack/pouch'),
]
ID = {n: i for i, n, _, _ in PARTS}


SKIN = {(0xce, 0x84, 0x52), (0xce, 0x73, 0x4a), (0xce, 0xad, 0x6b), (0xd6, 0x6b, 0x39), (0x94, 0x52, 0x29),
        (0x73, 0x42, 0x18), (0xbd, 0x52, 0x21), (0x94, 0x63, 0x10), (0xa5, 0x73, 0x29)}


def classify(rgb, yf, dy=0, view=0):
    face = view <= 2 and 10 <= dy <= 16   # face window: front, front-3/4 and side views only
    if face and tuple(rgb) in SKIN: return ID['skin']
    r, g, b = [c / 255 for c in rgb]
    h, s, v = colorsys.rgb_to_hsv(r, g, b); h *= 360
    if s < 0.08 and v < 0.12: return ID['outline']
    if 90 <= h <= 135 and s > 0.6 and v > 0.15:
        return ID['pouch']
    if 180 <= h <= 220: return ID['eyes'] if face else ID['outline']
    if s < 0.28 and v >= 0.12:
        if face: return ID['eyes']
        return ID['shirt'] if v >= 0.28 else ID['outline']
    if v < 0.12: return ID['outline']
    if h >= 336:  # crimson ramp: vest below the head, dark hair shading inside it
        return ID['hair'] if yf < (0.45 if view >= 3 else 0.27) else ID['vest']
    if 40 <= h <= 56 and s > 0.6 and yf >= 0.30 and v >= 0.5: return ID['belt']
    # skin: light peach, only in the head zone or on bare hands
    if s <= 0.66 and v >= 0.78 and 15 <= h <= 45 and 0.38 > 0 : return ID['skin']
    warm = h <= 56
    if yf >= 0.86: return ID['boots']
    if yf < 0.52 and v >= 0.2 and (h <= 26 or s > 0.9): return ID['hair']
    if yf >= 0.52:
        if h <= 12 and s > 0.9: return ID['vest'] if v > 0.2 and yf < 0.66 else ID['trousers']
        return ID['trousers']
    return ID['hair'] if warm else ID['vest']


def build(scale):
    a = base.load(); out = base.OUT / 'parts'; (out / 'frames').mkdir(parents=True, exist_ok=True)
    idx = np.zeros(a.shape[:2], np.uint8)
    for r in range(base.ROWS):
        for c in range(base.COLS):
            cell = a[r * 64:(r + 1) * 64, c * 64:(c + 1) * 64]
            m = cell[..., 3] > 0
            if not m.any(): continue
            ys = np.where(m.any(1))[0]; top, bot = ys.min(), ys.max() + 1
            for y, x in zip(*np.where(m)):
                yf = (y - top) / max(1, bot - top)
                idx[r * 64 + y, c * 64 + x] = classify(tuple(int(v) for v in cell[y, x, :3]), yf, y - top, r)
    Image.fromarray(idx).save(out / 'parts-index.png')
    lut = np.array([p[2] for p in PARTS], np.uint8)
    rgb = lut[idx]; alpha = np.where(idx > 0, 255, 0).astype(np.uint8)
    flat = np.dstack([rgb, alpha])
    big = np.repeat(np.repeat(flat, scale, 0), scale, 1)
    Image.fromarray(big).save(out / f'parts-sheet-x{scale}.png')
    S = 64 * scale
    for r in range(base.ROWS):
        for c in range(base.COLS):
            Image.fromarray(big[r * S:(r + 1) * S, c * S:(c + 1) * S]).save(out / 'frames' / f'r{r:02d}_c{c:02d}_parts.png')
    # labelled idle strip: reference | parts for each view + legend
    ref = base.upscale(a, scale, True)
    w = 44 * scale; h = 60 * scale
    strip = Image.new('RGBA', (w * 5, h * 2 + 70), (70, 90, 110, 255)); d = ImageDraw.Draw(strip)
    for r in range(5):
        for k, src in enumerate((ref, big)):
            t = Image.fromarray(src[r * S + 2 * scale:r * S + 62 * scale, 10 * scale:54 * scale])
            strip.alpha_composite(t, (r * w, k * h))
    x = 4
    for pid, name, col, _ in PARTS[1:]:
        d.rectangle([x, h * 2 + 8, x + 18, h * 2 + 26], fill=col); d.text((x + 22, h * 2 + 10), name, fill='white'); x += 22 + 8 * len(name) + 14
    strip.convert('RGB').save(out / f'parts-labelled-x{scale}.png')
    counts = {n: int((idx == i).sum()) for i, n, _, _ in PARTS}
    (out / 'parts.json').write_text(json.dumps({'parts': [{'id': i, 'name': n, 'rgb': list(c), 'meaning': m} for i, n, c, m in PARTS],
                                               'pixelCounts': counts, 'cell': 64, 'cols': base.COLS, 'rows': base.ROWS}, indent=2))
    print('wrote', out, counts)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('--scale', type=int, default=8)
    build(ap.parse_args().scale)
