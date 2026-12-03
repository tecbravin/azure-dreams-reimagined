"""Pack imagegen tower surfaces into UV-compatible, Classic-preserving overlays.

Native colours/shapes plus matching generated detail (colour_variant); native alpha.
No generated pixels are applied to vegetation, water or particle rectangles.
"""
from pathlib import Path
import hashlib
import json
import struct
import numpy as np
from PIL import Image

P = Path(__file__).resolve().parents[1]
ART = P / 'ArtExperiments/TowerSurfacesHD'
NATIVE = P / 'Assets/AzureDreams/Resources/Tower/Retail'
OUTPUT = P / 'Assets/AzureDreams/Resources/Reimagined/Tower/Retail'
SCALE = 2


def combos(path):
    data = path.with_suffix('.bytes').read_bytes()
    return [struct.unpack_from('<HH', data, 6 + i * 4)
            for i in range(struct.unpack_from('<H', data, 4)[0])]


def generated_cell(path, column, row, columns, rows, size):
    with Image.open(path) as source:
        w, h = source.size
        box = (round(column*w/columns), round(row*h/rows),
               round((column+1)*w/columns), round((row+1)*h/rows))
        return source.convert('RGB').crop(box).resize(size, Image.Resampling.LANCZOS)


LUM = np.array([.299, .587, .114])
TILE = 32


def _gauss(a, sigma):
    r = int(3 * sigma + .5)
    k = np.exp(-np.arange(-r, r + 1) ** 2 / (2 * sigma * sigma)); k /= k.sum()
    for axis in (0, 1):
        pad = [(0, 0)] * a.ndim; pad[axis] = (r, r)
        p = np.pad(a, pad, mode='edge')
        n = a.shape[axis]
        a = sum(w * np.take(p, np.arange(i, i + n), axis=axis) for i, w in enumerate(k))
    return a


def _bleed(rgb, alpha):
    rgb = rgb.copy(); known = alpha > 0
    for _ in range(8):
        if known.all() or not known.any(): break
        total = np.zeros_like(rgb); count = np.zeros(known.shape)
        for axis in (0, 1):
            for shift in (1, -1):
                k = np.roll(known, shift, axis); edge = [slice(None)] * 2; edge[axis] = 0 if shift == 1 else -1
                k[tuple(edge)] = False
                total += np.where(k[:, :, None], np.roll(rgb, shift, axis), 0); count += k
        new = ~known & (count > 0)
        rgb[new] = total[new] / count[new][:, None]; known = known | new
    return rgb


def colour_variant(generated, reference, target, sigma=2.5, lo=.75, hi=.98):
    """2x overlay that keeps the original drawing and CLUT colours of `target`.

    The broad shapes and colours come from the native 32x32 tile itself. Painted
    luminance detail from `generated` is added only where it follows the native
    structure; elsewhere the (sharpened) native upscale is kept. `reference` is
    unused (kept for the callers): the older RGB ratio transfer from a reference
    CLUT let the generated colours and motifs replace the original ones.
    """
    rgba = np.asarray(target.convert('RGBA'), dtype=np.float64)
    gen = np.asarray(generated.convert('RGB'), dtype=np.float64) @ LUM
    h, w = rgba.shape[:2]
    out = np.zeros((h * 2, w * 2, 3))
    for y in range(0, h, TILE):
        for x in range(0, w, TILE):
            cell = rgba[y:y+TILE, x:x+TILE]
            th, tw = cell.shape[:2]
            rgb = _bleed(cell[:, :, :3], cell[:, :, 3])
            pad = np.pad(rgb, ((3, 3), (3, 3), (0, 0)), mode='edge')
            up = np.asarray(Image.fromarray(pad.clip(0, 255).astype('uint8')).resize(
                ((tw+6)*2, (th+6)*2), Image.Resampling.LANCZOS), dtype=np.float64)[6:-6, 6:-6]
            g = gen[y*2:(y+th)*2, x*2:(x+tw)*2]
            native = rgb @ LUM
            small = (g[0::2, 0::2] + g[1::2, 0::2] + g[0::2, 1::2] + g[1::2, 1::2]) / 4
            ma, mb = _gauss(small, 2.0), _gauss(native, 2.0)
            va = np.maximum(_gauss(small*small, 2.0) - ma*ma, 0)
            vb = np.maximum(_gauss(native*native, 2.0) - mb*mb, 0)
            cov = _gauss(small*native, 2.0) - ma*mb
            corr = cov / np.sqrt(va*vb + 1)
            agree = np.clip((corr - lo) / (hi - lo), 0, 1)
            gain = np.clip(np.sqrt((vb + 4) / (va + 4)), .2, 1.25)
            big = lambda m: np.asarray(Image.fromarray(m.astype(np.float32), mode='F').resize(
                (tw*2, th*2), Image.Resampling.BILINEAR), dtype=np.float64)
            agree, gain = big(agree)[:, :, None], big(gain)
            low = _gauss(up, sigma)
            own = (up - low) * 1.35
            painted = ((g - _gauss(g, sigma)) * gain)[:, :, None]
            out[y*2:(y+th)*2, x*2:(x+tw)*2] = low + agree * painted + (1 - agree) * own
    return Image.fromarray(np.clip(np.rint(out), 0, 255).astype('uint8'), 'RGB')


def install():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    report = []
    for index, path in enumerate(sorted(NATIVE.glob('tiles_*.png'))):
        original = Image.open(path).convert('RGBA')
        atlas = original.resize((original.width*SCALE, original.height*SCALE), Image.Resampling.NEAREST)
        entries = combos(path)
        wall = generated_cell(ART/f'wall-generated{index//4}.png', index%2,
                              index%4//2, 2, 2, (256, 256))
        floor = None
        if path.stem.startswith('tiles_v'):
            variant = int(path.stem[-2:])
            floor = generated_cell(ART/f'floor-generated{variant//8}.png', variant%4,
                                   variant%8//4, 4, 2, (128, 256))
        else:
            floor = generated_cell(ART/'floor-fixed-generated.png', index, 0, 2, 1, (128, 256))
        reference_wall = original.crop((0, 128, 128, 256))
        floor_index = (entries.index((0x99, 0x7000)) if path.stem.startswith('tiles_v')
                       else next(i for i, entry in enumerate(entries) if entry[0] == 0x99))
        regions = []
        for cell, (page, clut) in enumerate(entries):
            x, y = cell%4*256, cell//4*256
            if page == 0x98:
                box = (x, y+128, x+128, y+256)
                art = colour_variant(wall, reference_wall, original.crop(box))
            elif page == 0x99 and floor is not None:
                box = (x+32, y, x+96, y+128)
                fx, fy = floor_index%4*256, floor_index//4*256
                ref = original.crop((fx+32, fy, fx+96, fy+128))
                art = colour_variant(floor, ref, original.crop(box))
            else:
                continue
            rgba = art.convert('RGBA')
            rgba.putalpha(original.crop(box).getchannel('A').resize(art.size, Image.Resampling.NEAREST))
            atlas.paste(rgba, (box[0]*SCALE, box[1]*SCALE))
            regions.append(box)
        atlas.save(OUTPUT/path.name)
        # Check alpha, unchanged non-surface regions and source fingerprints.
        actual = np.asarray(atlas)
        native = np.asarray(original.resize(atlas.size, Image.Resampling.NEAREST))
        mask = np.zeros(actual.shape[:2], dtype=bool)
        for x0, y0, x1, y1 in regions: mask[y0*SCALE:y1*SCALE, x0*SCALE:x1*SCALE] = True
        assert np.array_equal(actual[:, :, 3], native[:, :, 3]), path.name
        assert np.array_equal(actual[~mask], native[~mask]), path.name
        assert np.any(actual[mask, :3] != native[mask, :3]), path.name
        report.append(dict(name=path.stem, size=atlas.size, regions=regions,
                           classicSha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                           tableSha256=hashlib.sha256(path.with_suffix('.bytes').read_bytes()).hexdigest(),
                           alphaUnchanged=True, otherRegionsUnchanged=True))
    (ART/'manifest.json').write_text(json.dumps(report, indent=2))
    print(f'{len(report)} HD atlases installed; native alpha/effects/Classic preserved.')


if __name__ == '__main__':
    install()
