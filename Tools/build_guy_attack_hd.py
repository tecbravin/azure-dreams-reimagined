"""Extract the 3x5 Guy Seraphim sword attack sprite sheet onto 324x324 cells matching gy.json.

Source: generated HD sheet (flat #00E5FF cyan background) stored in ArtExperiments/GuyAttack/source.jpg.
Output: Assets/AzureDreams/Resources/Reimagined/Tower/GuyAttack.png (972x1620 RGBA, 3 cols x 5 rows).

Cell geometry matches Resources/Reimagined/Town/Residents/Retail/gy.json:
  cellSize = 324, pivotX = 0.5, pivotY = 0.35185185185185186, groundingPixels = 12.0.
  Row order (matching KohActionsHD/attack.png):
    0 = front, 1 = front-left, 2 = left profile, 3 = back-left, 4 = back.
  Col order:
    0 = windup, 1 = slash, 2 = follow-through.
"""
import shutil
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
EXP = ROOT / "ArtExperiments/GuyAttack"
SRC_GENERATED = Path(
    r"C:\Users\tecbr\.gemini\antigravity\brain\9b27b620-bf66-4165-9a0f-d95d60d28da6\guy_seraphim_attack_sheet_v3_1798406778706.jpg"
)
SRC = EXP / "source.jpg"
OUT = ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/GuyAttack.png"

CELL = 324
COLS, ROWS = 3, 5
# Measured from gy_idle_0..4: top ~70, bottom ~226, body height ~158 px in a 324x324 cell.
TARGET_FOOT_Y = 226
TARGET_BODY_HEIGHT = 158
PIVOT_X = 162


def remove_cyan_background(rgb: np.ndarray) -> np.ndarray:
    """Flood-fill flat cyan (#00E5FF) background from image borders, then feather and despill 1-2px edge."""
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    # Border median cyan color
    border = np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]], axis=0)
    bg_col = np.median(border, axis=0)
    dist = np.linalg.norm(f - bg_col, axis=-1)

    # Strong cyan match for flood-fill (keeps dark outlines and interior sword/gem untouched)
    is_bg_cand = (dist < 115.0) & (f[..., 1] > 140) & (f[..., 2] > 160) & (f[..., 0] < 115)
    bg = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and is_bg_cand[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
    out = rgb.copy().astype(np.float32)

    # Also remove any small enclosed cyan gaps (e.g., between legs/arm/sword) that strongly match bg_col
    inner_cyan = (~bg) & (dist < 62.0) & (f[..., 0] < 80) & (f[..., 1] > 180) & (f[..., 2] > 200)
    alpha[inner_cyan] = 0.0
    bg |= inner_cyan

    # Soften & despill 1-px fringe touching removed background
    fringe = np.zeros((h, w), dtype=bool)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        shifted = np.zeros_like(bg)
        sy0, sy1 = max(0, dy), h + min(0, dy)
        sx0, sx1 = max(0, dx), w + min(0, dx)
        ty0, ty1 = max(0, -dy), h + min(0, -dy)
        tx0, tx1 = max(0, -dx), w + min(0, -dx)
        shifted[ty0:ty1, tx0:tx1] = bg[sy0:sy1, sx0:sx1]
        fringe |= (~bg) & shifted

    # Anti-aliased cyan-tinted edge pixels: attenuate alpha and clamp cyan excess
    fd = dist[fringe]
    fringe_alpha = np.clip((fd - 45.0) / 95.0, 0.0, 1.0)
    # Only fade pixels that actually lean cyan (keep dark outlines solid!)
    lean_cyan = (out[fringe, 2] > out[fringe, 0] + 25.0) & (out[fringe, 1] > out[fringe, 0] + 15.0)
    a_vals = alpha[fringe]
    a_vals[lean_cyan] = np.minimum(a_vals[lean_cyan], fringe_alpha[lean_cyan] * 255.0)
    alpha[fringe] = a_vals

    # Despill cyan halo on remaining edge pixels
    rgb_f = out[fringe]
    mask = lean_cyan
    # Pull G/B excess down toward max(R, dark outline luminance)
    lim = np.maximum(rgb_f[mask, 0], 12.0)
    rgb_f[mask, 1] = np.minimum(rgb_f[mask, 1], lim + 20.0)
    rgb_f[mask, 2] = np.minimum(rgb_f[mask, 2], lim + 25.0)
    out[fringe] = rgb_f

    rgba = np.dstack([np.clip(out, 0, 255).astype(np.uint8), np.clip(alpha, 0, 255).astype(np.uint8)])
    return rgba


def body_bbox(rgba: np.ndarray):
    """Find Guy's body bbox excluding the bright yellow-green/purple Seraphim blade so scale matches idle."""
    r, g, b, a = [rgba[..., i].astype(np.int32) for i in range(4)]
    op = a >= 128
    # Red hair/vest, tan pants, brown boots, skin, white headband: exclude lime blade & violet guard
    is_blade = (g > r - 18) & (g > b + 20) & (r > 130) & (g > 150)  # pale yellow-green crystal
    is_emerald = (g > r + 25) & (g > b + 20)
    is_guard = (b > r + 15) & (b > g + 20) & (r < 140)
    # Keep red/skin/brown/tan/white hair+vest+pants+boots
    is_body = op & ~(is_blade | is_emerald | is_guard)
    # Remove any isolated tiny pixel clumps
    ys, xs = np.where(is_body)
    if len(ys) < 200:
        ys, xs = np.where(op)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def body_center_x(rgba: np.ndarray) -> float:
    """Horizontal center of Guy's torso/head/boots (ignoring outstretched sword)."""
    x0, y0, x1, y1 = body_bbox(rgba)
    # Use upper-head + torso band (10%..55% of body height) to avoid ponytail/sword bias
    h = y1 - y0
    r, g, b, a = [rgba[..., i].astype(np.int32) for i in range(4)]
    # Red vest & hair center or lower boots center
    is_boots = (a >= 128) & (np.arange(rgba.shape[0])[:, None] >= y0 + int(h * 0.86))
    ys, xs = np.where(is_boots)
    if len(xs) > 30:
        return float(xs.min() + xs.max()) / 2.0
    return float(x0 + x1) / 2.0


def main():
    EXP.mkdir(parents=True, exist_ok=True)
    if SRC_GENERATED.exists() and not SRC.exists():
        shutil.copy2(SRC_GENERATED, SRC)
    src_im = Image.open(SRC).convert("RGB")
    rgba = remove_cyan_background(np.asarray(src_im))
    full_h, full_w, _ = rgba.shape
    print("source:", full_w, "x", full_h)

    # Split cleanly using the actual row/col empty cyan valleys
    op = rgba[..., 3] >= 64
    row_proj = op.sum(axis=1)
    col_proj = op.sum(axis=0)

    def find_bands(proj, expected):
        bands = []
        in_b = False
        start = 0
        for i, v in enumerate(proj):
            if v > 4 and not in_b:
                in_b = True
                start = i
            elif v <= 4 and in_b:
                in_b = False
                if i - start > 30:
                    bands.append((start, i))
        if in_b and len(proj) - start > 30:
            bands.append((start, len(proj)))
        assert len(bands) == expected, f"expected {expected} bands, got {len(bands)}: {bands}"
        return bands

    row_bands = find_bands(row_proj, ROWS)
    print("row bands:", row_bands)

    # First pass: crop each of the 15 sprites using per-row column gaps
    cells_raw = []
    body_heights = []
    for r, (y0, y1) in enumerate(row_bands):
        row_op = op[y0:y1]
        col_bands = find_bands(row_op.sum(axis=0), COLS)
        print(f"row {r} col bands:", col_bands)
        for c, (x0, x1) in enumerate(col_bands):
            pad = 4
            cx0, cy0 = max(0, x0 - pad), max(0, y0 - pad)
            cx1, cy1 = min(full_w, x1 + pad), min(full_h, y1 + pad)
            crop = rgba[cy0:cy1, cx0:cx1]
            # Trim tightly around opaque pixels in this cell
            cop = crop[..., 3] >= 32
            ys, xs = np.where(cop)
            crop = crop[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            bx0, by0, bx1, by1 = body_bbox(crop)
            body_heights.append(by1 - by0)
            cells_raw.append((r, c, crop))

    # One shared uniform scale from median body height so every pose keeps exact natural crouch/stretch
    med_h = float(np.median(body_heights))
    scale = TARGET_BODY_HEIGHT / med_h
    print(f"body heights: {body_heights}, median={med_h:.1f}, uniform scale={scale:.4f}")

    atlas = Image.new("RGBA", (COLS * CELL, ROWS * CELL), (0, 0, 0, 0))
    for r, c, crop in cells_raw:
        im = Image.fromarray(crop, "RGBA")
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        im_s = im.resize((nw, nh), Image.Resampling.LANCZOS)
        arr_s = np.asarray(im_s)
        # Align feet (bottom of body/boots) and horizontal center of boots/stance
        bx0, by0, bx1, by1 = body_bbox(arr_s)
        cx = body_center_x(arr_s)
        foot_y = by1
        px = round(c * CELL + PIVOT_X - cx)
        py = round(r * CELL + TARGET_FOOT_Y - foot_y)
        # Clamp safely inside this 324x324 cell (never bleed into neighbors!)
        x_min, x_max = c * CELL + 2, (c + 1) * CELL - nw - 2
        y_min, y_max = r * CELL + 2, (r + 1) * CELL - nh - 2
        px = max(x_min, min(x_max, px))
        py = max(y_min, min(y_max, py))
        if px == x_min or px == x_max or py == y_min or py == y_max:
            print(f"  WARN clamped r{r} c{c}: size=({nw}x{nh}) pos=({px-c*CELL},{py-r*CELL})")
        atlas.alpha_composite(im_s, (px, py))

    OUT.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(OUT, optimize=True)
    print("saved", OUT, atlas.size)

    # Preview against gy_idle_0..4 on a grey canvas with pivot crosshair & foot baseline
    prev = Image.new("RGB", ((COLS + 1) * CELL, ROWS * CELL), (68, 72, 86))
    pen = ImageDraw.Draw(prev)
    for r in range(ROWS):
        idle_path = EXP / f"guy_idle_{r}.png"
        if idle_path.exists():
            idle = Image.open(idle_path).convert("RGBA")
            prev.paste(idle, (0, r * CELL), idle)
        pen.line((0, r * CELL + TARGET_FOOT_Y, (COLS + 1) * CELL, r * CELL + TARGET_FOOT_Y), fill=(110, 210, 140))
        pen.line((PIVOT_X, r * CELL, PIVOT_X, (r + 1) * CELL), fill=(120, 120, 180))
        pen.text((6, r * CELL + 6), f"idle r{r}", fill="yellow")
        for c in range(COLS):
            cell = atlas.crop((c * CELL, r * CELL, (c + 1) * CELL, (r + 1) * CELL))
            dx = (c + 1) * CELL
            prev.paste(cell, (dx, r * CELL), cell)
            pen.line((dx + PIVOT_X, r * CELL, dx + PIVOT_X, (r + 1) * CELL), fill=(120, 120, 180))
            pen.text((dx + 6, r * CELL + 6), f"atk r{r} c{c}", fill="cyan")
    prev.save(EXP / "guy_attack_preview.png")
    print("saved preview", EXP / "guy_attack_preview.png")


if __name__ == "__main__":
    main()
