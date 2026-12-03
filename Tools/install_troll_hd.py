"""Install approved Troll HD equipment sheets, layouts and two-region palette masks."""
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image
import build_monster_hd_variants as variants

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT/'ArtExperiments/TrollHD/FullSheet-v2-integrated'
OUTPUT = PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS = [4, 3, 2, 1, 0, 1, 2, 3]
NAMES = dict(unarmed='TrollUnarmed', sword='TrollSword', hammer='TrollHammer', bow='TrollBow')
# Native species22 CLUT: grey/olive body8,10,11,7,12; orange4,5,9.
# Unlike adjacent palette indices, these are distinct anatomical ramps.
RAMPS = [[8, 10, 11, 7, 12], [4, 5, 9]]


def mask_for(image):
    a = np.asarray(image).astype(np.float32)
    rgb = a[..., :3]/255
    maximum, minimum = rgb.max(-1), rgb.min(-1)
    delta = np.maximum(maximum-minimum, 1e-6)
    saturation = (maximum-minimum)/np.maximum(maximum, 1e-6)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hue = np.where(maximum == r, ((g-b)/delta)%6,
                   np.where(maximum == g, (b-r)/delta+2, (r-g)/delta+4))/6
    # Olive fur has modest saturation; neutral metal/white and red mouth do
    # not belong to either mask. Saturated warm orange belongs to ramp B.
    body = np.clip((hue-0.105)/.025, 0, 1)*np.clip((.46-hue)/.06, 0, 1)
    body *= np.clip((saturation-.065)/.075, 0, 1)
    gold = np.clip((hue-.025)/.035, 0, 1)*np.clip((.16-hue)/.035, 0, 1)
    gold *= np.clip((saturation-.30)/.20, 0, 1)
    body *= 1-gold
    out = np.zeros_like(a)
    out[..., 0], out[..., 1], out[..., 3] = body*255, gold*255, a[..., 3]
    return Image.fromarray(out.clip(0, 255).astype(np.uint8))


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    palette = variants.entry(22)
    report = {'species':22, 'ramps':RAMPS, 'equipment':{}}
    previews = Image.new('RGBA', (4*256, 4*256), (37, 41, 49, 255))
    for row, (weapon, name) in enumerate(NAMES.items()):
        metadata = json.loads((SOURCE/f'Troll-{weapon}-HD-full-8directions.json').read_text())
        atlas = Image.new('RGBA', (3840, 1920))
        rects = []
        for d in range(5):
            for pose in range(10):
                im = Image.open(SOURCE/'frames'/f'Troll-{weapon}-view{d}-pose{pose:02d}.png').convert('RGBA')
                im = im.resize((384,384), Image.Resampling.LANCZOS)
                atlas.alpha_composite(im,(pose*384,d*384))
                left, top, right, bottom = im.getchannel('A').getbbox()
                left, top = max(0,min(left-2,192)), max(0,min(top-2,330))
                right, bottom = min(384,max(right+2,192)), min(384,max(bottom+2,330))
                rects.append(dict(x=pose*384+left,y=1920-(d*384+bottom),width=right-left,height=bottom-top,
                                  pivotX=(192-left)/(right-left),pivotY=(bottom-330)/(bottom-top)))
        layout = dict(cellSize=384,columns=10,rows=5,ticksPerSecond=60,pixelsPerUnit=384,
                      flipX=[False,True,True,True,False,False,False,False],frameRects=rects,actions=[])
        for action, value in metadata['actions'].items():
            layout['actions'].append(dict(name=action,directions=[dict(
                frames=[VIEWS[d]*10+e['index']%10 for e in seq],ticks=[e['ticks']for e in seq])
                for d,seq in enumerate(value['directions'])]))
        atlas.save(OUTPUT/(name+'.png'))
        (OUTPUT/(name+'.json')).write_text(json.dumps(layout,indent=2))
        mask = mask_for(atlas)
        mask.save(OUTPUT/(name+'_VariantMask.png'))
        for col,variant in enumerate(variants.VARIANTS):
            lut = variants.build_lut(palette,RAMPS,variant)
            Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUTPUT/(name+'_Lut_'+variant+'.png'))
            cel = atlas.crop((0,0,384,384)).resize((256,256),Image.Resampling.LANCZOS)
            cm = mask.crop((0,0,384,384)).resize((256,256),Image.Resampling.LANCZOS)
            previews.alpha_composite(variants.recolor(cel,cm,lut),(col*256,row*256))
        report['equipment'][weapon] = dict(name=name,poses=50,ppu=384,atlas=[3840,1920])
    dest = PROJECT/'Validation/TrollHD'
    dest.mkdir(exist_ok=True)
    previews.save(dest/'variants-preview.png')
    (dest/'install-result.json').write_text(json.dumps(report,indent=2))
    print('Installed4equipment atlases/200poses,layouts,masks and16LUTs.')


if __name__ == '__main__':
    main()
