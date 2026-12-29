"""Generates the volcanic biome tileset (Classic and Reimagined) from tiles_t2.png.

Preserves exact UV layout, dimensions, and alpha channel so it fits geometry_2b directly:
- Water (blue/cyan dominant pixels) -> glowing lava (dark crimson crust -> orange -> yellow core)
- Other tiles (stone/floor/walls/foliage) -> dark basalt and volcanic rock with subtle warm ash tint

Usage:
  python Tools/build_volcanic_tileset.py
"""
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
PAIRS = [
    (
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_v00.png",
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_volcanic.png",
    ),
    (
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_v00.png",
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_volcanic.png",
    ),
]


def make_tiles_seamless(arr: np.ndarray, tile_size: int, border: int = 4) -> np.ndarray:
    """Blend opposite edges of each opaque tile so adjacent floor/lava blocks tile seamlessly."""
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
                # Horizontal edges (left <-> right)
                left = tile[:, b, :3].copy()
                right = tile[:, tile_size - 1 - b, :3].copy()
                tile[:, b, :3] = left * (1.0 - t) + right * t
                tile[:, tile_size - 1 - b, :3] = right * (1.0 - t) + left * t
                # Vertical edges (top <-> bottom)
                top = tile[b, :, :3].copy()
                bottom = tile[tile_size - 1 - b, :, :3].copy()
                tile[b, :, :3] = top * (1.0 - t) + bottom * t
                tile[tile_size - 1 - b, :, :3] = bottom * (1.0 - t) + top * t
            out[y:y + tile_size, x:x + tile_size] = tile
    return out


def convert_to_volcanic(src: Path, dst: Path) -> None:
    img = Image.open(src).convert("RGBA")
    arr = np.asarray(img, dtype=np.float32)
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]

    # Luminance (0..1)
    lum = np.clip((0.299 * r + 0.587 * g + 0.114 * b) / 255.0, 0.0, 1.0)

    # Water mask: blue/cyan pixels clearly stronger than red
    blue_excess = (b - r) / 255.0
    cyan_excess = (np.minimum(g, b) - r) / 255.0
    water_score = np.maximum(blue_excess * 1.15, cyan_excess * 1.25)
    water_mask = np.clip((water_score - 0.07) / 0.14, 0.0, 1.0) * (a > 0)

    # Lava ramp: dark volcanic crust -> deep red -> bright orange -> yellow-white core
    t = np.clip(lum * 1.35, 0.0, 1.0)
    lava_r = np.interp(t, [0.0, 0.25, 0.55, 0.82, 1.0], [45, 165, 240, 255, 255])
    lava_g = np.interp(t, [0.0, 0.25, 0.55, 0.82, 1.0], [10, 28, 105, 195, 240])
    lava_b = np.interp(t, [0.0, 0.25, 0.55, 0.82, 1.0], [8, 12, 18, 52, 130])

    # Volcanic rock / basalt ramp: keep detail and contrast, shift to charcoal/dark warm stone
    rock_t = np.clip(lum ** 1.08, 0.0, 1.0)
    rock_r = np.clip(28.0 + rock_t * 138.0 + (r - b) * 0.08, 0.0, 255.0)
    rock_g = np.clip(25.0 + rock_t * 124.0, 0.0, 255.0)
    rock_b = np.clip(24.0 + rock_t * 116.0, 0.0, 255.0)

    out_r = rock_r * (1.0 - water_mask) + lava_r * water_mask
    out_g = rock_g * (1.0 - water_mask) + lava_g * water_mask
    out_b = rock_b * (1.0 - water_mask) + lava_b * water_mask

    out = np.stack([out_r, out_g, out_b, a], axis=-1)
    tile_size = 128 if img.size[0] >= 2048 else 64
    out = make_tiles_seamless(out, tile_size=tile_size, border=4)
    out_img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    dst.parent.mkdir(parents=True, exist_ok=True)
    out_img.save(dst, optimize=True)
    print(f"Saved {dst.relative_to(ROOT)} ({out_img.size[0]}x{out_img.size[1]}, "
          f"lava pixels ~{int((water_mask > 0.5).sum())})")


if __name__ == "__main__":
    for src, dst in PAIRS:
        convert_to_volcanic(src, dst)
