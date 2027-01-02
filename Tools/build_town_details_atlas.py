"""The town's painted details (signs, wells, mills, gate studs, the leafy trees, the bar's carpet) and the meadow plants.

  python Tools/build_town_details_atlas.py
Reads "../_Redesigned assets/Town/Look55", writes Resources/Reimagined/Town/Details/{TownDetails,Meadow,BarDetails}.png and _Cells.txt
(name x y w h in 0..1 from the bottom left). Drawn by TowerGameController.TownDetails.cs and .Meadow.cs.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from build_streamed_hd_art import bleed

PROJECT = Path(__file__).parents[1]
ART = PROJECT.parent / '_Redesigned assets/Town/Look55'
OUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Town/Details'
GAP = 8


def trimmed(path, scale):
    im = Image.open(path).convert('RGBA')
    a = np.array(im)
    keep = a[..., 3] > 24
    ys, xs = np.where(keep.any(1))[0], np.where(keep.any(0))[0]
    im = im.crop((xs[0], ys[0], xs[-1] + 1, ys[-1] + 1))
    a = np.array(bleed_image(im)).astype(np.float32)  # colour under the soft edge, so scaling brings in no grey
    im = Image.fromarray(a.astype(np.uint8))
    return im.resize((max(8, round(im.width * scale)), max(8, round(im.height * scale))), Image.LANCZOS)


def bleed_image(im):
    a = np.array(im)
    solid = a.copy()
    solid[solid[..., 3] < 200] = 0
    b = bleed(np.pad(solid, ((8, 8), (8, 8), (0, 0))), 12)[8:-8, 8:-8]
    b[..., 3] = a[..., 3]
    return b


def bark():
    im = Image.open(OUT.parent / 'Vegetation/TreeBark.png').convert('RGBA')
    return im.resize((256, 256), Image.LANCZOS)


def atlas(name, pieces, size):
    sheet = np.zeros((size[1], size[0], 4), np.uint8)
    x = y = row = 0
    lines = []
    for label, im in sorted(pieces, key=lambda p: -p[1].height):
        w, h = im.width + 2 * GAP, im.height + 2 * GAP
        if x + w > size[0]:
            x, y, row = 0, y + row, 0
        assert y + h <= size[1], (name, label, 'does not fit')
        sheet[y + GAP:y + GAP + im.height, x + GAP:x + GAP + im.width] = np.array(im)
        lines.append((label, (x + GAP) / size[0], 1 - (y + GAP + im.height) / size[1], im.width / size[0], im.height / size[1]))
        x += w
        row = max(row, h)
    alpha = sheet[..., 3].copy()
    out = bleed(sheet, 24)
    out[..., 3] = alpha
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(out).save(OUT / f'{name}.png', optimize=True)
    (OUT / f'{name}_Cells.txt').write_text(''.join('%s %.6f %.6f %.6f %.6f\n' % l for l in lines), newline='\n')
    print(name, size, 'used to row', y + row, len(lines))


if __name__ == '__main__':
    details = {'BarSign': 1, 'CarpenterSign': 1, 'MonsterShopSign': 1, 'HospitalSign': .9, 'WindmillBase': .8,
               'Details/SouthGatePair': 1.2, 'Details/TreeCrown': .9, 'Details/TreeBranch': .8, 'Details/TreeUnderstory': .9,
               'Details/SquareBacking': .5, 'WellMill/MillEntrance': .9, 'WellMill/WellRim': .8, 'WellMill/WellWall': .8,
               'WellMill/WellPost': .6, 'WellMill/WellAxle': .8, 'WellMill/WellBucket': .6, 'WellMill/WellWater': .5}
    atlas('BarDetails', [(k.split('/')[-1], trimmed(ART / f'{k}.png', 1)) for k in ('BarCarpet', 'Details/BarRunner', 'Details/BarTrim')], (1024, 512))
    atlas('TownDetails', [(k.split('/')[-1], trimmed(ART / f'{k}.png', s * .93)) for k, s in details.items()] + [('Bark', bark())], (2048, 1024))
    plants = ['GrassShort', 'GrassLeft', 'GrassSeed', 'Clover', 'GrassDense', 'Herb', 'Daisy', 'Buttercup', 'PinkFlower']
    atlas('Meadow', [(k, trimmed(ART / f'Meadow/{k}.png', .5)) for k in plants], (512, 512))
