"""Rescale the HD resident cels whose size strays from the Classic proportions.

For each cel, compares HD visible height (alpha >= 128, times any existing frameScale)
with the Classic cel of the same index. Cels more than TOLERANCE away from the bank's
median ratio get a frameScale that brings them back to the median; their pivot is moved
so the lowest foot row keeps its height above the actor anchor. Other cels are untouched.
Only the Reimagined JSON changes; pixels are not touched.

Run: python Tools/fix_resident_hd_frame_scales.py <bank> [<bank> ...] [--tolerance 0.05]
"""
import argparse, json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
HD_JSON = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
HD_PNG = ROOT / 'Validation/HdMove/Originals/Town/Residents/Retail'
CL = ROOT / 'Assets/AzureDreams/Resources/Town/Residents/Retail'


def bounds(alpha, cols, cell, i):
    s = alpha[(i // cols) * cell:(i // cols + 1) * cell, (i % cols) * cell:(i % cols + 1) * cell] >= 128
    ys = np.where(s.any(1))[0]
    return (int(ys[0]), int(ys[-1])) if len(ys) else None


def fix(bank, tolerance):
    path = HD_JSON / (bank + '.json')
    d = json.loads(path.read_text(encoding='utf-8'))
    cd = json.loads((CL / (bank + '.json')).read_text(encoding='utf-8'))
    hd = np.asarray(Image.open(HD_PNG / (bank + '.png')).convert('RGBA'))[..., 3]
    cl = np.asarray(Image.open(CL / (bank + '.png')).convert('RGBA'))[..., 3]
    cols, cell = d['columns'], d['cellSize']
    if hd.shape[1] != cols * cell: raise SystemExit(bank + ': source PNG cell differs from JSON cellSize')
    ccell = cl.shape[1] // cd['columns']
    n = d['frameCount']
    default_py = d['pivotY'] - d.get('groundingPixels', 0) / cell
    scales = list(d.get('frameScales') or [1.0] * n)
    pivots = list(d.get('framePivots') or [{'x': d['pivotX'], 'y': default_py} for _ in range(n)])
    ratio = [None] * n
    for i in range(min(n, cd['frameCount'])):
        h, c = bounds(hd, cols, cell, i), bounds(cl, cd['columns'], ccell, i)
        if h and c: ratio[i] = (h[1] - h[0] + 1) / cell * scales[i] / ((c[1] - c[0] + 1) / ccell)
    med = float(np.median([r for r in ratio if r]))
    changed = {}
    for i, r in enumerate(ratio):
        if not r or abs(r / med - 1) <= tolerance: continue
        old = scales[i]; new = old * med / r
        foot = bounds(hd, cols, cell, i)[1] + 1
        piv_row = (1 - pivots[i]['y']) * cell
        piv_row = foot + (piv_row - foot) * old / new
        scales[i] = new
        pivots[i] = {'x': pivots[i]['x'], 'y': 1 - piv_row / cell}
        changed[i] = round(new, 4)
    if changed:
        d['frameScales'] = scales
        d['framePivots'] = pivots
        path.write_text(json.dumps(d, indent=2), encoding='utf-8')
    return {'bank': bank, 'median': round(med, 4), 'rescaled': changed}


if __name__ == '__main__':
    p = argparse.ArgumentParser(); p.add_argument('banks', nargs='+'); p.add_argument('--tolerance', type=float, default=0.05)
    a = p.parse_args()
    for b in a.banks: print(json.dumps(fix(b, a.tolerance)))
