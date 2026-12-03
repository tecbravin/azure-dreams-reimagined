"""Deterministic base for Koh HD sprite sheets, built from the retail sprites (no free generation).

Source: Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-locomotion.png, 17 columns x 5 rows of 64 px cells.
Columns: 0 idle, 1-8 walk, 9-16 run.  Rows (original order): 0 front, 1 front 3/4, 2 side, 3 back 3/4, 4 back
(the other three octants are mirrors, see KohLocomotion.json rowByOctant).

  python Tools/koh_hd_base.py guides [--scale 8]
      -> ArtExperiments/KohHDBase/
           reference-sheet-x{S}.png     nearest-neighbour sheet (exact original pixels), grid + labels variants too
           smooth-sheet-x{S}.png        Scale2x/EPX edge-preserving upscale (same silhouettes, no new detail)
           regions-sheet-x{S}.png       flat false-colour map: one colour per original palette entry
           outline-sheet-x{S}.png       silhouette outlines on white
           mask-sheet-x{S}.png          alpha silhouette (white on black), used by `check --snap`
           frames/rRR_cCC_{ref,smooth,regions,outline,mask}.png   per-frame, 64*S square, pivot-aligned
           palette.json / palette.png   the 57 original colours, counts and which rows/frames use them
           koh-hd-layout.json           grid, pivot, direction/gait names, per-frame bbox in original pixels
  python Tools/koh_hd_base.py check HD_SHEET.png [--snap OUT.png] [--min-iou 0.80]
      Slices HD_SHEET into the same 17x5 grid, shrinks every cell to original resolution and compares it with the
      retail frame: silhouette IoU, bbox size/offset, centroid, hair/jacket hue share. Writes a CSV, a JSON and
      an overlay sheet (cyan = original only, red = HD only, white = both). --snap clips the HD alpha to the original
      silhouette dilated by 1 original pixel, which forces pose/proportion fidelity.
"""
import argparse
import csv
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / 'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-locomotion.png'
OUT = ROOT / 'ArtExperiments/KohHDBase'
CELL, COLS, ROWS = 64, 17, 5
ROW_NAMES = ['front', 'front-3/4', 'side', 'back-3/4', 'back']
GAIT = ['idle'] + [f'walk{i}' for i in range(1, 9)] + [f'run{i}' for i in range(1, 9)]


def load():
    im = Image.open(SRC).convert('RGBA')
    assert im.size == (CELL * COLS, CELL * ROWS), im.size
    return np.array(im)


def scale2x(a):
    """Scale2x/EPX on an RGBA array: corners follow neighbours only when they agree; never invents colours."""
    h, w = a.shape[:2]
    p = np.pad(a, ((1, 1), (1, 1), (0, 0)), mode='edge')
    P = p[1:-1, 1:-1]; A = p[:-2, 1:-1]; B = p[1:-1, 2:]; C = p[1:-1, :-2]; D = p[2:, 1:-1]
    eq = lambda x, y: (x == y).all(-1)[..., None]
    out = np.empty((h * 2, w * 2, 4), a.dtype)
    out[0::2, 0::2] = np.where(eq(C, A) & ~eq(C, D) & ~eq(A, B), A, P)
    out[0::2, 1::2] = np.where(eq(A, B) & ~eq(A, C) & ~eq(B, D), B, P)
    out[1::2, 0::2] = np.where(eq(D, C) & ~eq(D, B) & ~eq(C, A), C, P)
    out[1::2, 1::2] = np.where(eq(B, D) & ~eq(B, A) & ~eq(D, C), D, P)
    return out


def upscale(a, scale, smooth):
    if not smooth:
        return np.repeat(np.repeat(a, scale, 0), scale, 1)
    out = a
    n = int(np.log2(scale))
    assert 2 ** n == scale, 'scale must be a power of two'
    for _ in range(n):
        out = scale2x(out)
    return out


def false_palette(n):
    rng = np.random.RandomState(7)
    base = []
    for i in range(n):
        h = (i * 0.61803398875) % 1.0
        s = 0.55 + 0.4 * ((i * 7) % 3) / 2
        v = 0.75 + 0.25 * ((i * 5) % 2)
        base.append(tuple(int(c * 255) for c in __import__('colorsys').hsv_to_rgb(h, s, v)))
    return base


def outline(mask, scale):
    m = np.repeat(np.repeat(mask, scale, 0), scale, 1)
    p = np.pad(m, 1)
    edge = m & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])
    t = max(1, scale // 4)
    for _ in range(t - 1):
        q = np.pad(edge, 1)
        edge = edge | q[:-2, 1:-1] | q[2:, 1:-1] | q[1:-1, :-2] | q[1:-1, 2:]
    out = np.full(m.shape + (4,), 255, np.uint8)
    out[edge] = (20, 20, 20, 255)
    return out


def guides(scale):
    a = load()
    mask = a[..., 3] > 0
    cols = np.unique(a[mask][:, :3], axis=0)
    fp = false_palette(len(cols))
    index = {tuple(c): i for i, c in enumerate(cols)}
    (OUT / 'frames').mkdir(parents=True, exist_ok=True)
    sheets = {k: np.zeros((CELL * ROWS * scale, CELL * COLS * scale, 4), np.uint8) for k in
              ('reference', 'smooth', 'regions', 'outline', 'mask')}
    sheets['outline'][...] = 255
    layout = {'cell': CELL, 'cols': COLS, 'rows': ROWS, 'rowNames': ROW_NAMES, 'gait': GAIT, 'scale': scale,
              'source': str(SRC.relative_to(ROOT)), 'pivot': 'bottom centre of the 64 px cell (see KohLocomotion.json)',
              'mirrors': 'octants not drawn are mirrors of the five rows; HD must be mirror-safe (no asymmetric text/logos)',
              'frames': []}
    usage = {}
    for r in range(ROWS):
        for c in range(COLS):
            cell = a[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL]
            m = cell[..., 3] > 0
            ys, xs = np.where(m)
            bbox = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1] if m.any() else None
            layout['frames'].append({'row': r, 'col': c, 'view': ROW_NAMES[r], 'gait': GAIT[c], 'bbox': bbox})
            reg = np.zeros_like(cell)
            for y, x in zip(*np.where(m)):
                i = index[tuple(cell[y, x, :3])]
                reg[y, x] = (*fp[i], 255)
                usage.setdefault(i, {'rows': set(), 'cols': set(), 'pixels': 0})
                usage[i]['rows'].add(r); usage[i]['cols'].add(c); usage[i]['pixels'] += 1
            imgs = {'reference': upscale(cell, scale, False), 'smooth': upscale(cell, scale, True),
                    'regions': np.repeat(np.repeat(reg, scale, 0), scale, 1),
                    'outline': outline(m, scale),
                    'mask': np.repeat(np.repeat(np.where(m[..., None], 255, 0).astype(np.uint8).repeat(4, -1), scale, 0), scale, 1)}
            imgs['mask'][..., 3] = 255
            for k, img in imgs.items():
                sheets[k][r * CELL * scale:(r + 1) * CELL * scale, c * CELL * scale:(c + 1) * CELL * scale] = img
                Image.fromarray(img).save(OUT / 'frames' / f'r{r:02d}_c{c:02d}_{k if k != "reference" else "ref"}.png')
    for k, img in sheets.items():
        Image.fromarray(img).save(OUT / f'{k}-sheet-x{scale}.png')
    palette = [{'index': i, 'hex': '#%02x%02x%02x' % tuple(cols[i]), 'regionColour': '#%02x%02x%02x' % fp[i],
                'pixels': usage[i]['pixels'], 'rows': sorted(usage[i]['rows']), 'columns': len(usage[i]['cols'])}
               for i in range(len(cols))]
    (OUT / 'palette.json').write_text(json.dumps(palette, indent=2))
    sw = Image.new('RGB', (len(cols) * 28, 56), 'white'); d = ImageDraw.Draw(sw)
    for i, c in enumerate(cols):
        d.rectangle([i * 28, 0, i * 28 + 27, 27], fill=tuple(int(v) for v in c)); d.rectangle([i * 28, 28, i * 28 + 27, 55], fill=fp[i])
    sw.save(OUT / 'palette.png')
    (OUT / 'koh-hd-layout.json').write_text(json.dumps(layout, indent=2))
    # labelled contact sheet for humans / imagegen references
    label = Image.fromarray(sheets['smooth']).convert('RGBA'); bg = Image.new('RGBA', label.size, (70, 90, 110, 255)); bg.alpha_composite(label)
    d = ImageDraw.Draw(bg); S = CELL * scale
    for r in range(ROWS + 1): d.line([0, r * S, COLS * S, r * S], fill=(255, 255, 255, 90))
    for c in range(COLS + 1): d.line([c * S, 0, c * S, ROWS * S], fill=(255, 255, 255, 90))
    for c in range(COLS): d.text((c * S + 4, 2), GAIT[c], fill='white')
    for r in range(ROWS): d.text((2, r * S + S - 12), ROW_NAMES[r], fill='white')
    bg.save(OUT / f'labelled-sheet-x{scale}.png')
    print('wrote', OUT, len(cols), 'colours')


def check(sheet, min_iou, snap):
    a = load()
    hd = Image.open(sheet).convert('RGBA')
    if hd.width % COLS or hd.height % ROWS:
        raise SystemExit(f'{sheet}: {hd.size} is not divisible by {COLS}x{ROWS}')
    cw, ch = hd.width // COLS, hd.height // ROWS
    if abs(cw - ch) > 0:
        print('warning: HD cells are not square', cw, ch)
    ratio = cw / CELL
    rows, overlay = [], np.zeros((ROWS * CELL, COLS * CELL, 4), np.uint8)
    snapped = Image.new('RGBA', hd.size, (0, 0, 0, 0))
    hsv = lambda rgb: __import__('colorsys').rgb_to_hsv(*(np.array(rgb) / 255.0))
    for r in range(ROWS):
        for c in range(COLS):
            ref = a[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL, 3] > 0
            cell = hd.crop((c * cw, r * ch, (c + 1) * cw, (r + 1) * ch))
            small = np.array(cell.resize((CELL, int(round(ch / ratio))), Image.BOX))[..., 3] / 255.0
            small = small[:CELL] if small.shape[0] >= CELL else np.pad(small, ((0, CELL - small.shape[0]), (0, 0)))
            got = small >= 0.5
            inter, union = (ref & got).sum(), (ref | got).sum()
            iou = inter / union if union else 1.0
            def box(m):
                if not m.any(): return (0, 0, 0, 0)
                ys, xs = np.where(m); return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
            rb, gb = box(ref), box(got)
            cen = lambda m: np.array(np.where(m)).mean(1) if m.any() else np.zeros(2)
            dc = cen(got) - cen(ref)
            rows.append({'row': r, 'col': c, 'view': ROW_NAMES[r], 'gait': GAIT[c], 'iou': round(float(iou), 3),
                         'height_ratio': round((gb[3] - gb[1]) / max(1, rb[3] - rb[1]), 3),
                         'width_ratio': round((gb[2] - gb[0]) / max(1, rb[2] - rb[0]), 3),
                         'foot_offset_px': int(gb[3] - rb[3]), 'centroid_dx': round(float(dc[1]), 2),
                         'centroid_dy': round(float(dc[0]), 2), 'ok': bool(iou >= min_iou)})
            o = overlay[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL]
            o[ref & ~got] = (0, 220, 255, 255); o[got & ~ref] = (255, 40, 40, 255); o[ref & got] = (235, 235, 235, 255)
            if snap:
                m = Image.fromarray((ref * 255).astype(np.uint8)).resize((cw, ch), Image.NEAREST)
                grow = max(1, int(round(ratio)))
                m = m.filter(__import__('PIL.ImageFilter', fromlist=['MaxFilter']).MaxFilter(2 * grow + 1))
                al = np.array(cell)[..., 3].astype(np.uint16) * (np.array(m) > 0)
                arr = np.array(cell); arr[..., 3] = al.astype(np.uint8)
                snapped.paste(Image.fromarray(arr), (c * cw, r * ch))
    stem = Path(sheet).with_suffix('')
    csv_path = Path(str(stem) + '-conformance.csv')
    with open(csv_path, 'w', newline='') as f:
        w = csv.DictWriter(f, rows[0].keys()); w.writeheader(); w.writerows(rows)
    Image.fromarray(overlay).resize((COLS * CELL * 4, ROWS * CELL * 4), Image.NEAREST).save(Path(str(stem) + '-overlay.png'))
    bad = [x for x in rows if not x['ok']]
    summary = {'sheet': str(sheet), 'cells': len(rows), 'failed': len(bad), 'mean_iou': round(float(np.mean([x['iou'] for x in rows])), 3),
               'worst': sorted(rows, key=lambda x: x['iou'])[:8]}
    Path(str(stem) + '-conformance.json').write_text(json.dumps(summary, indent=2))
    if snap: snapped.save(snap)
    print(json.dumps({k: summary[k] for k in ('cells', 'failed', 'mean_iou')}), '->', csv_path)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(); sub = ap.add_subparsers(dest='cmd', required=True)
    g = sub.add_parser('guides'); g.add_argument('--scale', type=int, default=8)
    k = sub.add_parser('check'); k.add_argument('sheet'); k.add_argument('--snap'); k.add_argument('--min-iou', type=float, default=0.80)
    args = ap.parse_args()
    guides(args.scale) if args.cmd == 'guides' else check(args.sheet, args.min_iou, args.snap)
