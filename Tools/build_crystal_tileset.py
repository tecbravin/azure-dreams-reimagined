"""Generates the Frozen Crystal Cavern biome tileset (Classic and Reimagined) from tiles_v00.png,
copies tiles_v00.bytes -> tiles_crystal.bytes, and builds the seamless sapphire ice block texture.

- Cave blocks: bright ice-blue and light amethyst-purple crystalline rock
- Seamless 4px opposite-edge blend per opaque tile cell (64x64 Classic / 128x128 Reimagined)
- Sapphire ice texture: 1024x1024 faceted sapphire crystal surface (seamless)

Usage:
  python Tools/build_crystal_tileset.py
"""
import shutil
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
PAIRS = [
    (
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_v00.png",
        ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_crystal.png",
    ),
    (
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_v00.png",
        ROOT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_crystal.png",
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


def convert_to_crystal(src: Path, dst: Path) -> None:
    img = Image.open(src).convert("RGBA")
    arr = np.asarray(img, dtype=np.float32)
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]

    lum = np.clip((0.299 * r + 0.587 * g + 0.114 * b) / 255.0, 0.0, 1.0)
    H, W = r.shape
    yy, xx = np.mgrid[0:H, 0:W]

    # Gentle spatial variation between ice-blue and light amethyst-purple across the atlas
    amethyst_mix = 0.5 + 0.5 * np.sin(xx * 0.018 + np.cos(yy * 0.021) * 1.4)
    # Warm original pixels lean more amethyst; cool/neutral pixels lean bright ice-blue
    warm_hint = np.clip((r - b) / 140.0 + 0.35, 0.0, 1.0)
    mix = np.clip(0.55 * amethyst_mix + 0.45 * warm_hint, 0.0, 1.0)

    # Bright crystalline curve with crisp highlights
    t = np.clip(lum ** 0.82, 0.0, 1.0)
    glint = np.clip((t - 0.72) / 0.28, 0.0, 1.0) ** 1.5

    # Ice-blue palette (light cyan-blue)
    blue_r = 55.0 + t * 145.0 + glint * 55.0
    blue_g = 115.0 + t * 125.0 + glint * 35.0
    blue_b = 185.0 + t * 70.0 + glint * 15.0

    # Light amethyst palette (soft lavender-violet crystal)
    ame_r = 125.0 + t * 112.0 + glint * 35.0
    ame_g = 88.0 + t * 122.0 + glint * 40.0
    ame_b = 185.0 + t * 68.0 + glint * 15.0

    out_r = blue_r * (1.0 - mix) + ame_r * mix
    out_g = blue_g * (1.0 - mix) + ame_g * mix
    out_b = blue_b * (1.0 - mix) + ame_b * mix

    out = np.stack([out_r, out_g, out_b, a], axis=-1)
    tile_size = 128 if img.size[0] >= 2048 else 64
    out = make_tiles_seamless(out, tile_size=tile_size, border=4)
    out_img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    dst.parent.mkdir(parents=True, exist_ok=True)
    out_img.save(dst, optimize=True)
    print(f"Saved {dst.relative_to(ROOT)} ({out_img.size[0]}x{out_img.size[1]})")


def build_sapphire_ice_texture(dst: Path, size: int = 512) -> None:
    """Generates a seamless faceted sapphire ice block texture."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / size * (2.0 * np.pi)
    # Periodic multi-octave crystalline facets (guaranteed 100% seamless via trig harmonics)
    f1 = np.sin(xx * 3.0 + np.cos(yy * 2.0)) * np.cos(yy * 3.0 - np.sin(xx * 2.0))
    f2 = np.abs(np.sin(xx * 6.0 + yy * 4.0) * 0.5 + np.cos(xx * 4.0 - yy * 7.0) * 0.5)
    f3 = np.abs(np.sin(xx * 11.0 - yy * 9.0))
    # Sharp ice fracture lines
    cracks = np.clip(1.0 - np.abs(np.sin(xx * 5.0 + np.sin(yy * 3.0) * 1.6)) * 6.5, 0.0, 1.0)
    cracks2 = np.clip(1.0 - np.abs(np.cos(yy * 5.0 - np.cos(xx * 4.0) * 1.5)) * 7.5, 0.0, 1.0)

    val = np.clip(0.48 + 0.22 * f1 + 0.20 * f2 + 0.10 * f3, 0.0, 1.0)
    frost = np.clip(cracks * 0.75 + cracks2 * 0.55 + np.clip((val - 0.78) * 3.2, 0.0, 1.0), 0.0, 1.0)

    # Rich sapphire blue -> bright icy cyan-white sheen
    r = np.clip(18.0 + val * 58.0 + frost * 165.0, 0.0, 255.0)
    g = np.clip(78.0 + val * 118.0 + frost * 110.0, 0.0, 255.0)
    b = np.clip(182.0 + val * 68.0 + frost * 45.0, 0.0, 255.0)

    rgb = np.stack([r, g, b], axis=-1).astype(np.uint8)
    img = Image.fromarray(rgb, "RGB").resize((1024, 1024), Image.BICUBIC)
    dst.parent.mkdir(parents=True, exist_ok=True)
    img.save(dst, optimize=True)
    print(f"Saved {dst.relative_to(ROOT)} ({img.size[0]}x{img.size[1]})")


if __name__ == "__main__":
    for src, dst in PAIRS:
        convert_to_crystal(src, dst)
    bytes_src = ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_v00.bytes"
    bytes_dst = ROOT / "Assets/AzureDreams/Resources/Tower/Retail/tiles_crystal.bytes"
    shutil.copy(bytes_src, bytes_dst)
    print(f"Copied {bytes_dst.relative_to(ROOT)}")
    # Both styles use the same picture: one file at the normal path (AssetMode falls back to it).
    build_sapphire_ice_texture(ROOT / "Assets/AzureDreams/Resources/Tower/Retail/crystal_sapphire_ice.png")
