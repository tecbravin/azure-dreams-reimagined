"""HD monster colour variants (enemy / fire / water / wind, or any custom ramp) from ONE HD sheet.

The PS1 game recolours a monster by swapping its CLUT: a few palette *ramps* (runs of indices from light to dark)
change between the enemy, fire, water and wind palettes, everything else stays. This tool reproduces that for
redesigned (HD) art:

1. `ramps`   — reads Resources/Town/Retail/monster_palettes.json, finds the palette indices whose colour differs
               between the four variants and groups them into ramps (A = first group, B = second group).
2. `lut`     — writes a 256x4 LUT per variant (row 0 = ramp A, row 1 = ramp B, rows 2-3 reserved): for each input
               luminance 0..255 it stores the colour of the variant ramp at the point where the ENEMY ramp has that
               luminance. The shader looks the HD pixel's luminance up in this row, so shading is preserved and the hue
               follows the original palette exactly.
3. `mask`    — builds the recolour mask for an HD sheet painted in the enemy colours: R = ramp A, G = ramp B,
               B = 0, A = sprite alpha. A pixel belongs to a ramp when its colour is close (hue + saturation) to that
               ramp's enemy colours; anti-aliased by distance. Pixels of the unchanging palette parts stay 0.
4. `preview` — renders the four variants side by side with the same maths as Shaders/MonsterVariantRecolor.shader.

Usage (from the Unity project root):
  python Tools/build_monster_hd_variants.py ramps   21
  python Tools/build_monster_hd_variants.py all     21 <hd_sheet.png> <out_dir>
  python Tools/build_monster_hd_variants.py custom  21 shadow <out_dir> "#e0e0f0" "#9090b0" "#404060" "#101018"
Species is decimal (Pulunpa = 21 = 0x15). See Documentation/MonsterHDColorVariants.md.
"""
import colorsys
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
PALETTES = PROJECT / 'Assets/AzureDreams/Resources/Town/Retail/monster_palettes.json'
VARIANTS = ('enemy', 'fire', 'water', 'wind')


def rgb(v):
    return np.array([(v >> 16) & 255, (v >> 8) & 255, v & 255], dtype=np.float32)


def luminance(c):
    return 0.2126 * c[..., 0] + 0.7152 * c[..., 1] + 0.0722 * c[..., 2]


def entry(species):
    data = json.loads(PALETTES.read_text())
    for e in data['entries']:
        if e['species'] == species:
            return e
    raise SystemExit(f'species {species} not in monster_palettes.json')


def find_ramps(e):
    """Indices whose colour differs between variants, split into contiguous groups (gap > 3 starts a new ramp).
    Index 0 (transparent) and near-identical entries (the shared red highlight) are ignored."""
    # Noise (23) uses adjacent but distinct gold2..5 and purple6..11 ramps.
    # Exact indices: Resources/Town/Retail/monster_palettes.json, species23 enemy.
    if e["species"] == 23:
        return [list(range(6, 12)), list(range(2, 6))]
    # Blume: green body2..8 and coral flower10..15 are separate CLUT ramps.
    if e["species"] == 27:
        return [list(range(2, 9)), list(range(10, 16))]
    changing = []
    for i in range(1, len(e['enemy'])):
        cols = [rgb(e[v][i]) for v in VARIANTS]
        if max(np.abs(c - cols[0]).max() for c in cols) > 24:
            changing.append(i)
    ramps, current = [], []
    for i in changing:
        if current and i - current[-1] > 3:
            ramps.append(current)
            current = []
        current.append(i)
    if current:
        ramps.append(current)
    return ramps[:2]


def used_ramps(species, ramps):
    """Keep only the ramps the classic sprite actually paints (Resources/Monsters/Community/monster_XX.png stores the
    palette index in its red channel). Pulunpa, for example, never uses ramp B, whose hue overlaps ramp A."""
    atlas = PROJECT / f'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_{species:02x}.png'
    if not atlas.exists():
        atlas = PROJECT / f'Assets/AzureDreams/Resources/Monsters/Community/monster_{species:02x}.png'
    if not atlas.exists():
        return ramps
    img = np.asarray(Image.open(atlas).convert('RGBA'))
    used = set(np.unique(img[..., 0][img[..., 3] > 127]).tolist())
    kept = [r for r in ramps if used & set(r)]
    return kept or ramps


def ramp_colors(e, variant, indices):
    """Ramp colours ordered from light to dark by the ENEMY luminance (the order the HD art is shaded in)."""
    order = sorted(indices, key=lambda i: -luminance(rgb(e['enemy'][i])))
    return np.array([rgb(e[variant][i]) for i in order]), np.array([luminance(rgb(e['enemy'][i])) for i in order])


def build_lut(e, ramps, variant):
    lut = np.zeros((4, 256, 3), dtype=np.float32)
    for row, indices in enumerate(ramps):
        target, enemy_lum = ramp_colors(e, variant, indices)
        lum = enemy_lum[::-1]          # ascending for interpolation
        tgt = target[::-1]
        for L in range(256):
            for ch in range(3):
                lut[row, L, ch] = np.interp(L, lum, tgt[:, ch])
    for row in range(len(ramps), 4):
        lut[row] = np.linspace(0, 255, 256)[:, None]   # identity rows (unused regions keep their colour)
    return lut


def hsv(c):
    return np.array(colorsys.rgb_to_hsv(*(c / 255.0)))


def build_mask(sheet, e, ramps):
    """R/G weight = closeness of each HD pixel to ramp A/B enemy colours in hue/saturation (value is free,
    because HD shading spans more steps than the 8-colour ramp)."""
    img = np.asarray(sheet.convert('RGBA')).astype(np.float32)
    rgbp = img[..., :3] / 255.0
    mx, mn = rgbp.max(-1), rgbp.min(-1)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    hue = np.zeros_like(mx)
    d = np.maximum(mx - mn, 1e-6)
    r, g, b = rgbp[..., 0], rgbp[..., 1], rgbp[..., 2]
    hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6.0
    mask = np.zeros(img.shape, dtype=np.float32)
    for row, indices in enumerate(ramps):
        hs = np.array([hsv(rgb(e['enemy'][i])) for i in indices])
        chroma = hs[hs[:, 1] > 0.2]                    # the coloured part of the ramp defines the hue band
        if len(chroma) == 0:
            continue
        hues = chroma[:, 0]
        centre = np.angle(np.mean(np.exp(2j * np.pi * hues))) / (2 * np.pi) % 1.0
        spread = max(0.06, np.max(np.abs(((hues - centre + 0.5) % 1.0) - 0.5)) + 0.04)
        dh = np.abs(((hue - centre + 0.5) % 1.0) - 0.5)
        w = np.clip(1.0 - (dh - spread) / 0.05, 0, 1) * np.clip((sat - 0.12) / 0.12, 0, 1)
        mask[..., row] = np.maximum(mask[..., row], w)
    # One region per pixel: the stronger ramp wins (the hue bands of A and B can overlap).
    stronger_a = mask[..., 0] >= mask[..., 1]
    mask[..., 1] = np.where(stronger_a, 0, mask[..., 1])
    mask[..., 0] = np.where(stronger_a, mask[..., 0], 0)
    mask[..., 3] = img[..., 3] / 255.0
    return Image.fromarray((mask * 255).astype(np.uint8), 'RGBA')


def recolor(sheet, mask, lut):
    """Same maths as Shaders/MonsterVariantRecolor.shader."""
    img = np.asarray(sheet.convert('RGBA')).astype(np.float32)
    m = np.asarray(mask).astype(np.float32) / 255.0
    L = np.clip(luminance(img[..., :3]), 0, 255).astype(np.int32)
    out = img.copy()
    for row in range(3):
        w = m[..., row:row + 1]
        out[..., :3] = out[..., :3] * (1 - w) + lut[row][L] * w
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), 'RGBA')


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return
    command, species = sys.argv[1], int(sys.argv[2])
    e = entry(species)
    ramps = used_ramps(species, find_ramps(e))
    if command == 'ramps':
        for name, indices in zip('AB', ramps):
            print(f'ramp {name}: indices {indices}')
            for v in VARIANTS:
                cols, _ = ramp_colors(e, v, indices)
                print(f'  {v:6s}', ' '.join('#%02x%02x%02x' % tuple(int(x) for x in c) for c in cols))
        return
    if command == 'custom':
        # custom <species> <name> <out_dir> <hex light ... hex dark> : a new colour variant for ramp A (ramp B, if the
        # species uses it, takes the same ramp). Any number of colours, light to dark; resampled onto the enemy ramp.
        name, out = sys.argv[3], Path(sys.argv[4])
        colors = np.array([[int(h.lstrip('#')[k:k + 2], 16) for k in (0, 2, 4)] for h in sys.argv[5:]], dtype=np.float32)
        lut = np.zeros((4, 256, 3), dtype=np.float32)
        for row, indices in enumerate(ramps):
            _, enemy_lum = ramp_colors(e, 'enemy', indices)
            # place the custom colours evenly along the enemy ramp, light (high luminance) to dark
            positions = np.linspace(enemy_lum.max(), enemy_lum.min(), len(colors))
            order = np.argsort(positions)
            for L in range(256):
                for ch in range(3):
                    lut[row, L, ch] = np.interp(L, positions[order], colors[order][:, ch])
        for row in range(len(ramps), 4):
            lut[row] = np.linspace(0, 255, 256)[:, None]
        out.mkdir(parents=True, exist_ok=True)
        Image.fromarray(np.clip(lut, 0, 255).astype(np.uint8), 'RGB').save(out / f'{e["name"]}_lut_{name}.png')
        print('wrote', out / f'{e["name"]}_lut_{name}.png')
        return
    if command == 'all':
        sheet_path, out = Path(sys.argv[3]), Path(sys.argv[4])
        out.mkdir(parents=True, exist_ok=True)
        sheet = Image.open(sheet_path).convert('RGBA')
        name = e['name']
        mask = build_mask(sheet, e, ramps)
        mask.save(out / f'{sheet_path.stem}_variantmask.png')
        luts = {}
        for v in VARIANTS:
            lut = build_lut(e, ramps, v)
            luts[v] = lut
            Image.fromarray(np.clip(lut, 0, 255).astype(np.uint8), 'RGB').save(out / f'{name}_lut_{v}.png')
        # preview: the four variants of a downscaled sheet, side by side
        scale = min(1.0, 1024 / max(sheet.size))
        small = sheet.resize((int(sheet.width * scale), int(sheet.height * scale)), Image.LANCZOS)
        small_mask = mask.resize(small.size, Image.LANCZOS)
        tiles = [recolor(small, small_mask, luts[v]) for v in VARIANTS]
        preview = Image.new('RGBA', (small.width * 4, small.height), (40, 40, 50, 255))
        for i, t in enumerate(tiles):
            preview.alpha_composite(t, (i * small.width, 0))
        preview.save(out / f'{name}_variants_preview.png')
        (out / f'{name}_variants.json').write_text(json.dumps({
            'species': species, 'name': name, 'sheet': sheet_path.name,
            'mask': f'{sheet_path.stem}_variantmask.png',
            'ramps': {k: v for k, v in zip('AB', ramps)},
            'luts': {v: f'{name}_lut_{v}.png' for v in VARIANTS},
            'shader': 'AzureDreams/MonsterVariantRecolor',
        }, indent=2))
        print('wrote', out)


if __name__ == '__main__':
    main()
