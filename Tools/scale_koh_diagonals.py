"""Scales whole rows of Koh's HD locomotion atlas about the foot pivot so the diagonals match their cardinal neighbours.
Row heights (standing, median of columns 0-8) were: front 119, front-diag 123, side 130, back-diag 123, back 128.
Front diagonals (rows 1, 7) -> x0.967 (match front); back diagonals (rows 3, 5) -> x1.04 (match back).
Usage: scale_koh_diagonals.py <atlas.png>  (in place)
"""
import sys
from PIL import Image
CS, COLS = 192, 17
PIVOT = (96, 192 - 33)   # pivotX 96, pivotY 33 px from the cell bottom
SCALES = {1: 119 / 123, 7: 119 / 123, 3: 128 / 123, 5: 128 / 123}
def main(p):
    im = Image.open(p).convert("RGBA"); out = im.copy()
    for r, s in SCALES.items():
        for c in range(COLS):
            cell = im.crop((c * CS, r * CS, (c + 1) * CS, (r + 1) * CS))
            n = round(CS * s); big = cell.resize((n, n), Image.LANCZOS)
            canvas = Image.new("RGBA", (CS, CS), (0, 0, 0, 0))
            canvas.paste(big, (round(PIVOT[0] - PIVOT[0] * s), round(PIVOT[1] - PIVOT[1] * s)), big)
            out.paste(canvas, (c * CS, r * CS))
    out.save(p)
if __name__ == "__main__": main(sys.argv[1])
