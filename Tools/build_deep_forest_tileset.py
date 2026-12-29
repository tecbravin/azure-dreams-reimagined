"""Generates the Deep Forest biome tileset (Classic and Reimagined) using floor 20 of the
first tower (tiles_v21.png) as a visual reference while shifting it into a distinct deeper
emerald-jade and mossy-cedar ancient forest palette, and copies tiles_v21.bytes ->
tiles_deep_forest.bytes.

Usage:
  python Tools/build_deep_forest_tileset.py
"""
import shutil
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
PAIRS = [
    (
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_v21.png",
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_deep_forest.png",
    ),
    (
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_v21.png",
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_deep_forest.png",
    ),
]


def make_tiles_seamless(arr: np.ndarray, tile_size: int, border: int = 4) -> np.ndarray:
    out = arr.copy()
    h, w, _ = out.shape
    for y in range(0, h, tile_size):
        for x in range(0, w, tile_size):
            tile = out[y:y + tile_size, x:x + tile_size]
            if tile.shape[0] != tile_size or tile.shape[1] != tile_size:
                continue
            if (tile[..., 3] > 200).mean() < 0.85:
                continue
            for b in range(border):
                t = 0.5 * (1.0 - b / border)
                left = tile[:, b, :3].copy()
                right = tile[:, tile_size - 1 - b, :3].copy()
                tile[:, b, :3] = left * (1.0 - t) + right * t
                tile[:, tile_size - 1 - b, :3] = right * (1.0 - t) + left * t
                top = tile[b, :, :3].copy()
                bottom = tile[tile_size - 1 - b, :, :3].copy()
                tile[b, :, :3] = top * (1.0 - t) + bottom * t
                tile[tile_size - 1 - b, :, :3] = bottom * (1.0 - t) + top * t
            out[y:y + tile_size, x:x + tile_size] = tile
    return out


def convert_to_deep_forest(src: Path, dst: Path) -> None:
    img = Image.open(src).convert("RGBA")
    arr = np.asarray(img, dtype=np.float32)
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]

    # Preserve non-forest bright marker/UI pixels (e.g., pure magenta/green/red/cyan mask pixels)
    is_leaf_or_stone = a > 16
    lum = np.clip((0.299 * r + 0.587 * g + 0.114 * b) / 255.0, 0.0, 1.0)
    green_dom = np.clip((g - np.maximum(r, b)) / 90.0, 0.0, 1.0)
    warm_bark = np.clip((r - b) / 80.0 * (1.0 - green_dom * 0.7), 0.0, 1.0)

    H, W = r.shape
    yy, xx = np.mgrid[0:H, 0:W]
    dapple = 0.5 + 0.5 * np.sin(xx * 0.015 + np.cos(yy * 0.019) * 1.2)

    # Deeper, richer canopy shadows with emerald-teal undertones on moss and warm dark cedar on bark/earth.
    depth_curve = np.clip(lum ** 1.12 * 0.90, 0.0, 1.0)

    # Lush emerald-jade palette for foliage/moss
    jade_r = 16.0 + depth_curve * 78.0 + dapple * 12.0 * depth_curve
    jade_g = 46.0 + depth_curve * 138.0 + dapple * 14.0 * depth_curve
    jade_b = 34.0 + depth_curve * 88.0 + (1.0 - dapple) * 14.0 * depth_curve

    # Damp ancient cedar-brown palette for bark/stone crevices
    cedar_r = 34.0 + depth_curve * 92.0
    cedar_g = 38.0 + depth_curve * 82.0
    cedar_b = 26.0 + depth_curve * 50.0

    # Blend original detail (45%) with new deep-forest grading (55%) so stone/bark/leaf texture stays crisp
    # while clearly reading as a darker, distinct emerald ancient forest rather than exact floor 20.
    target_r = jade_r * (1.0 - warm_bark * 0.65) + cedar_r * (warm_bark * 0.65)
    target_g = jade_g * (1.0 - warm_bark * 0.65) + cedar_g * (warm_bark * 0.65)
    target_b = jade_b * (1.0 - warm_bark * 0.65) + cedar_b * (warm_bark * 0.65)

    out_r = np.where(is_leaf_or_stone, r * 0.35 + target_r * 0.65, r)
    out_g = np.where(is_leaf_or_stone, g * 0.35 + target_g * 0.65, g)
    out_b = np.where(is_leaf_or_stone, b * 0.35 + target_b * 0.65, b)

    out = np.stack([out_r, out_g, out_b, a], axis=-1)
    tile_size = 128 if img.size[0] >= 2048 else 64
    out = make_tiles_seamless(out, tile_size=tile_size, border=4)
    out_img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    dst.parent.mkdir(parents=True, exist_ok=True)
    out_img.save(dst, optimize=True)
    print(f"Saved {dst.relative_to(ROOT)} ({out_img.size[0]}x{out_img.size[1]})")


def main() -> None:
    for src, dst in PAIRS:
        if not src.exists():
            raise FileNotFoundError(src)
        convert_to_deep_forest(src, dst)

    bytes_src = ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_v00.bytes"
    bytes_dst = ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_deep_forest.bytes"
    shutil.copy2(bytes_src, bytes_dst)
    print(f"Copied {bytes_src.relative_to(ROOT)} -> {bytes_dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
