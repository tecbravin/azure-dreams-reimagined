"""Shrink only the head (hair, face, topknot) of each Weedy HD field pose to the original proportion.

At world scale the approved HD Weedy matched the Classic height, but her head was ~20% wider than the
native sprite (20.5 vs 17 native px). Each pose is split at the neck (narrowest row in the middle band);
the part above is scaled by HEAD_SCALE around the neck centre and the untouched body is composited over
it, so feet, pivots, clips and timings are unchanged.

Run: python Tools/scale_weedy_hd_head.py <source.png> <output.png> [--blob <out.dxt5z>]
     Other banks: --frames N --cell PX --cols N --scale K (Vivian: --frames 39 --scale 0.865)
"""
import argparse, gzip, json, sys
from pathlib import Path
import numpy as np
from PIL import Image

CELL, COLS, FRAMES = 324, 8, 45
HEAD_SCALE = 17.0 / 20.5


def neck_row(alpha):
    rows = np.where((alpha >= 128).any(1))[0]
    top, bottom = rows[0], rows[-1]
    height = bottom - top
    widths = (alpha >= 128).sum(1)
    band = range(top + int(0.42 * height), top + int(0.66 * height))
    return min(band, key=lambda r: (widths[r], r))


def shrink(cell, HEAD_SCALE=HEAD_SCALE, CELL=CELL):
    arr = np.array(cell)
    alpha = arr[..., 3]
    neck = neck_row(alpha)
    head = cell.crop((0, 0, CELL, neck))
    body = Image.new('RGBA', (CELL, CELL)); body.paste(cell.crop((0, neck, CELL, CELL)), (0, neck))
    lower = alpha[max(0, neck - 12):neck] >= 128
    xs = np.where(lower.any(0))[0]
    cx = (xs[0] + xs[-1]) / 2 if len(xs) else CELL / 2
    w, h = round(CELL * HEAD_SCALE), max(1, round(neck * HEAD_SCALE))
    small = head.resize((w, h), Image.Resampling.LANCZOS)
    out = Image.new('RGBA', (CELL, CELL))
    out.alpha_composite(small, (round(cx - cx * HEAD_SCALE), neck - h))
    out.alpha_composite(body)
    return out, int(neck)


def main():
    p = argparse.ArgumentParser(); p.add_argument('source'); p.add_argument('output'); p.add_argument('--blob')
    p.add_argument('--frames', type=int, default=FRAMES); p.add_argument('--cell', type=int, default=CELL)
    p.add_argument('--cols', type=int, default=COLS); p.add_argument('--scale', type=float, default=HEAD_SCALE)
    a = p.parse_args()
    sheet = Image.open(a.source).convert('RGBA')
    result = sheet.copy(); necks = []
    C, N, K = a.cell, a.cols, a.scale
    for f in range(a.frames):
        box = (f % N * C, f // N * C, (f % N + 1) * C, (f // N + 1) * C)
        cell, neck = shrink(sheet.crop(box), K, C)
        result.paste(cell, box[:2]); necks.append(neck)
    result.save(a.output)
    if a.blob:
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        from build_streamed_hd_art import meta_settings, load_source, encode_chain
        st = meta_settings(Path(a.output))
        arr = load_source(Path(a.output), st)
        Path(a.blob).write_bytes(gzip.compress(encode_chain(np.ascontiguousarray(np.flipud(arr)), st['mip']), 6))
    print(json.dumps({'frames': a.frames, 'headScale': a.scale, 'necks': necks}))


if __name__ == '__main__':
    main()
