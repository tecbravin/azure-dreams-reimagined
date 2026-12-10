"""Restore Patty's HD town sheet to the original-like look.

The 2026-11-30 HD art (ArtExperiments/PattyHD/FullSheet-v1) predates the head
stabilisations (StableFrontHair-v2 and the 2026-12-02 side/back pass) that pasted one
head onto every walking cel, which left the head frozen while the body moved. This
rebuilds the runtime sheet from that art at the runtime cell size, restores the native
60 ticks/s cadence and native clips, and only rescales the cels whose height ratio to
the Classic cel strays more than 5% from the median (feet kept where they were).

Run: python Tools/restore_patty_original_hd.py
"""
import gzip, json, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'ArtExperiments/PattyHD/FullSheet-v1/Patty-HD-complete.png'
CLASSIC_PNG = ROOT / 'Assets/AzureDreams/Resources/Town/Residents/Retail/paty.png'
CLASSIC_JSON = ROOT / 'Assets/AzureDreams/Resources/Town/Residents/Retail/paty.json'
OUT_PNG = ROOT / 'Validation/HdMove/Originals/Town/Residents/Retail/paty.png'
OUT_BLOB = ROOT / 'Assets/StreamingAssets/HdArt/Town/Residents/Retail/paty.dxt5z'
OUT_JSON = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/paty.json'
COLS, CELL, TOLERANCE = 8, 324, 0.05


def downscale(sheet, cell):
    # Premultiplied resize so transparent fringes do not darken the edges.
    a = np.asarray(sheet, dtype=np.float32) / 255.0
    pm = a.copy(); pm[..., :3] *= pm[..., 3:4]
    src_cell = sheet.width // COLS
    rows = sheet.height // src_cell
    out = np.zeros((rows * cell, COLS * cell, 4), np.float32)
    for r in range(rows):
        for c in range(COLS):
            tile = pm[r * src_cell:(r + 1) * src_cell, c * src_cell:(c + 1) * src_cell]
            chans = [np.asarray(Image.fromarray(tile[..., k]).resize((cell, cell), Image.LANCZOS)) for k in range(4)]
            out[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = np.clip(np.stack(chans, -1), 0, 1)
    alpha = out[..., 3:4]
    rgb = np.where(alpha > 1e-4, out[..., :3] / np.maximum(alpha, 1e-4), 0)
    return Image.fromarray((np.concatenate([np.clip(rgb, 0, 1), alpha], -1) * 255 + .5).astype(np.uint8), 'RGBA')


def bounds(alpha, cell, i):
    s = alpha[(i // COLS) * cell:(i // COLS + 1) * cell, (i % COLS) * cell:(i % COLS + 1) * cell] >= 128
    ys = np.where(s.any(1))[0]
    return ys[0], ys[-1]


def main():
    sheet = downscale(Image.open(SOURCE).convert('RGBA'), CELL)
    hd = np.asarray(sheet)[..., 3]
    cl = np.asarray(Image.open(CLASSIC_PNG).convert('RGBA'))[..., 3]
    classic = json.loads(CLASSIC_JSON.read_text(encoding='utf-8'))
    current = json.loads(OUT_JSON.read_text(encoding='utf-8'))
    count = classic['frameCount']
    ratio = []
    for i in range(count):
        t, b = bounds(hd, CELL, i); ct, cb = bounds(cl, 64, i)
        ratio.append((b - t + 1) / CELL / ((cb - ct + 1) / 64))
    med = float(np.median(ratio))
    default_py = current['pivotY'] - current['groundingPixels'] / CELL
    scales, pivots, fixed = [], [], {}
    for i in range(count):
        s = 1.0
        if abs(ratio[i] / med - 1) > TOLERANCE:
            s = med / ratio[i]
        foot = bounds(hd, CELL, i)[1] + 1  # first row below the lowest opaque row
        piv_row = (1 - default_py) * CELL
        piv_row = foot + (piv_row - foot) / s  # keep the foot's height above the anchor
        scales.append(s)
        pivots.append({'x': 0.5, 'y': 1 - piv_row / CELL})
        if s != 1.0: fixed[i] = round(s, 4)
    data = dict(current)
    data['ticksPerSecond'] = classic['ticksPerSecond']
    data['clips'] = classic['clips']
    data['frameScales'] = scales
    data['framePivots'] = pivots
    OUT_JSON.write_text(json.dumps(data, indent=2), encoding='utf-8')
    sheet.save(OUT_PNG)
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from build_streamed_hd_art import meta_settings, load_source, encode_chain
    st = meta_settings(OUT_PNG)
    arr = load_source(OUT_PNG, st)
    OUT_BLOB.write_bytes(gzip.compress(encode_chain(np.ascontiguousarray(np.flipud(arr)), st['mip']), 6))
    print(json.dumps({'size': sheet.size, 'median': med, 'rescaled': fixed, 'ticksPerSecond': data['ticksPerSecond']}))


if __name__ == '__main__':
    main()
