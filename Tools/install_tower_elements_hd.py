"""Pack imagegen tower elements; only resampling, seam registration and palette transfer.

Classic assets and the existing HD architectural regions are never overwritten.
"""
from pathlib import Path
import hashlib
import json
import shutil
import numpy as np
from PIL import Image, ImageFilter
from install_tower_surfaces_hd import combos, colour_variant

P = Path(__file__).resolve().parents[1]
ART = P / 'ArtExperiments/TowerElementsHD'
NATIVE = P / 'Assets/AzureDreams/Resources/Tower/Retail'
OUTPUT = P / 'Assets/AzureDreams/Resources/Reimagined/Tower/Retail'


def periodic(image, feather=16):
    """Register opposite boundary colours without synthesizing new artwork."""
    a = np.asarray(image.convert('RGB'), dtype=np.float32).copy()
    for axis in (0, 1):
        if axis == 1:
            a = a.transpose(1, 0, 2)
        for i in range(feather):
            weight = (1 - i / feather) ** 2
            mean = (a[i].copy() + a[-1-i].copy()) * .5
            a[i] = a[i] * (1-weight) + mean * weight
            a[-1-i] = a[-1-i] * (1-weight) + mean * weight
        if axis == 1:
            a = a.transpose(1, 0, 2)
    return Image.fromarray(np.clip(np.rint(a), 0, 255).astype('uint8'), 'RGB')


# Native water drawn in the same style as its generated sample (wide caustic loops).
# The other themes are different drawings (dense ripples, slanted waves, clouds),
# so their overlay is derived from the native frame itself.
PAINTED_WATER = {'water_tiles_t2_73c0'} | {
    'water_tiles_v%02d_73c0' % n for n in (0, 3, 6, 8, 9, 10, 11, 12, 14, 15, 16, 17, 18, 19)}


def native_water(image, size=256):
    """Seamless upscale with light sharpening of one native 32px water frame."""
    a = np.asarray(image.convert('RGB'))
    pad = 4
    wide = Image.fromarray(np.pad(a, ((pad, pad), (pad, pad), (0, 0)), mode='wrap'))
    scale = size // a.shape[0]
    wide = wide.resize((wide.width*scale, wide.height*scale), Image.Resampling.BICUBIC)
    wide = wide.filter(ImageFilter.UnsharpMask(radius=scale/2, percent=45, threshold=0))
    box = (pad*scale, pad*scale, pad*scale+size, pad*scale+size)
    return periodic(wide.crop(box), 6)


def install_water():
    source = Image.open(ART / 'water-generated.png').convert('RGB')
    samples = {}
    bases = ['water_tiles_v00_73c0', 'water_tiles_v01_73c0',
             'water_tiles_v02_73c0', 'water_tiles_t1_7100']
    for i, name in enumerate(bases):
        x, y = i % 2, i // 2
        crop = source.crop((round(x*source.width/2), round(y*source.height/2),
                            round((x+1)*source.width/2), round((y+1)*source.height/2)))
        samples[name] = periodic(crop.resize((256, 256), Image.Resampling.LANCZOS))
    records = []
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for path in sorted(NATIVE.glob('water_*.png')):
        old = Image.open(path).convert('RGBA')
        # The native themes have two wave-index patterns with varying CLUTs.
        if path.stem == bases[3]:
            base = bases[3]
        elif path.stem == bases[2]:
            base = bases[2]
        elif path.stem in ['water_tiles_v%02d_73c0' % n for n in (1, 4, 5, 7, 13, 20, 21, 22, 23)]:
            base = bases[1]
        else:
            base = bases[0]
        ref = np.asarray(Image.open(NATIVE / (base + '.png')).convert('RGB'), dtype=float)
        target = np.asarray(old.convert('RGB'), dtype=float)
        # Channel gains retain theme colour without bringing back 32px blockiness.
        gain = np.clip((target.mean((0, 1)) + 8) / (ref.mean((0, 1)) + 8), .25, 4)
        rgb = np.asarray(samples[base], dtype=float) * gain
        new = Image.fromarray(np.clip(rgb, 0, 255).astype('uint8'), 'RGB')
        if path.stem not in PAINTED_WATER:
            base, new = 'native', native_water(old)
        new = new.convert('RGBA')
        new.putalpha(old.getchannel('A').resize(new.size, Image.Resampling.NEAREST))
        data = np.asarray(new)
        assert np.array_equal(data[0], data[-1]) and np.array_equal(data[:, 0], data[:, -1])
        new.save(OUTPUT / path.name)
        records.append(dict(file=path.name, base=base, size=list(new.size),
                            classicSha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                            seamless=True))
    assert len(records) == 26
    (ART / 'water-manifest.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    print('26 HD water textures installed; opposite edges match exactly; Classic preserved.')


def install_obstacles():
    source = Image.open(ART / 'obstacles-generated.png').convert('RGB')
    output = OUTPUT.parent / 'Obstacles'
    output.mkdir(parents=True, exist_ok=True)
    for i, name in enumerate(('Rock', 'Ice')):
        crop = source.crop((round(i*source.width/2), 0, round((i+1)*source.width/2), source.height))
        periodic(crop.resize((512, 512), Image.Resampling.LANCZOS)).save(output / (name + '.png'))
    print('Rock and ice material textures packed at 512px.')


def install_props():
    """Replace registered page99 prop islands while preserving prior HD walls/floors."""
    backup = ART / 'backup/atlases'
    backup.mkdir(parents=True, exist_ok=True)
    records = []
    for index, path in enumerate(sorted(NATIVE.glob('tiles_*.png'))):
        old_hd = backup / path.name
        if not old_hd.exists():
            shutil.copy2(OUTPUT / path.name, old_hd)
        atlas = Image.open(OUTPUT / path.name).convert('RGBA')
        before = np.asarray(atlas).copy()
        native = Image.open(path).convert('RGBA')
        entries = combos(path)
        reference_index = next(i for i, entry in enumerate(entries) if entry[0] == 0x99)
        rx, ry = reference_index % 4 * 256, reference_index // 4 * 256
        ref = native.crop((rx, ry, rx+96, ry+128))
        source = Image.open(ART / ('props-generated%d.png' % (index//4))).convert('RGB')
        cx, cy = index % 2, index % 4 // 2
        generated = source.crop((round(cx*source.width/2), round(cy*source.height/2),
                                 round((cx+1)*source.width/2), round((cy+1)*source.height/2)))
        generated = generated.resize((192, 256), Image.Resampling.LANCZOS)
        changed = np.zeros(before.shape[:2], dtype=bool)
        regions = []
        for i, (page, clut) in enumerate(entries):
            x, y = i % 4 * 256, i // 4 * 256
            if page == 0x99:
                box = (x, y, x+96, y+128)
                art = colour_variant(generated, ref, native.crop(box)).convert('RGBA')
            elif path.stem == 'tiles_t2' and page == 0x98:
                box = (x, y, x+128, y+128)
                ref98 = native.crop((0, 0, 128, 128))
                painted = Image.open(ART / 'first-floor-detail-generated.png').convert('RGB').resize((256,256),Image.Resampling.LANCZOS)
                art = colour_variant(painted, ref98, native.crop(box)).convert('RGBA')
            else:
                continue
            art.putalpha(native.crop(box).getchannel('A').resize(art.size, Image.Resampling.NEAREST))
            atlas.paste(art, (box[0]*2, box[1]*2))
            changed[box[1]*2:box[3]*2, box[0]*2:box[2]*2] = True
            regions.append(dict(page=hex(page), clut=hex(clut), box=box))
        actual = np.asarray(atlas)
        assert np.array_equal(actual[~changed], before[~changed]), path.name
        assert np.array_equal(actual[:,:,3], before[:,:,3]), path.name
        atlas.save(OUTPUT / path.name)
        records.append(dict(file=path.name, regions=regions, priorHdSha256=hashlib.sha256(old_hd.read_bytes()).hexdigest(),
                            classicSha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                            comboSha256=hashlib.sha256(path.with_suffix('.bytes').read_bytes()).hexdigest()))
    (ART / 'props-manifest.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    print('26 prop atlas overlays updated; native alpha and all non-prop HD pixels preserved.')


if __name__ == '__main__':
    install_water()
    install_obstacles()
    install_props()
