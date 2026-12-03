"""Pack the generated cat-hat visitor into a separate Redesigned atlas."""
from pathlib import Path
import argparse
import hashlib
import json
import shutil
import numpy as np
from PIL import Image, ImageOps
from install_patty_hd import split

P = Path(__file__).resolve().parents[1]
R = P / 'ArtExperiments/VisitorHD/FullSheet-v1'
N = P / 'Assets/AzureDreams/Resources/Town/Residents/Retail'
O = P / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents'

def main(source):
    (R / 'raw').mkdir(parents=True, exist_ok=True)
    (R / 'frames').mkdir(exist_ok=True)
    shutil.copyfile(source, R / 'raw/generated.png')
    pixels = np.array(Image.open(source).convert('RGBA'))
    # The generator sometimes leaves low-opacity background haze. Preserve the
    # generated subject alpha; discard only low-alpha matte before segmentation.
    pixels[pixels[:, :, 3] < 230] = 0
    Image.fromarray(pixels).save(R / 'raw/prepared.png')
    cells, source_rects = split(R / 'raw/prepared.png', 4, 6, 21)
    native = json.loads((N / 'nikotiti.json').read_text())
    original = Image.open(N / 'nikotiti.png').convert('RGBA')
    size, columns = native['cellSize'], native['columns']
    bounds = lambda f: original.crop((f % columns * size, f // columns * size,
                                     f % columns * size + size, f // columns * size + size)).getbbox()
    # Seven consecutive cels per native view: front, profile, back. Use one
    # scale per view so walking poses retain their generated alternating steps.
    atlas = Image.new('RGBA', (3456, 1296))
    alignment, frames = [], []
    for f in range(21):
        neutral = f // 7 * 7 + 3
        ref = cells[neutral // 6, neutral % 6]
        old, current = bounds(neutral), bounds(f)
        scale = ((old[3] - old[1]) * 6 + 18) / ref.height
        scale = min(scale, *( (bounds(i)[3]*6+20) / cells[i//6,i%6].height
                              for i in range(f//7*7, f//7*7+7)))
        im = cells[f // 6, f % 6]
        w, h = round(im.width * scale), round(im.height * scale)
        im = im.resize((w, h), Image.Resampling.LANCZOS)
        x = round((current[0] + current[2]) * 3 + 24 - w / 2)
        y = current[3] * 6 + 24 - h
        assert x >= 4 and y >= 4 and x + w <= 428 and y + h <= 428, (f,x,y,w,h)
        cel = Image.new('RGBA', (432,432)); cel.alpha_composite(im,(x,y))
        cel.save(R / 'frames' / f'Visitor_pose{f:03d}.png')
        atlas.alpha_composite(cel, (f % 8 * 432, f // 8 * 432))
        frames.append(cel)
        alignment.append(dict(frame=f, bounds=cel.getbbox(), nativeFeet=current[3]*6+24))
    native['pivotX'] = (native['pivotX']*size*6+24)/432
    native['pivotY'] = (native['pivotY']*size*6+24)/432
    native['groundingPixels'] *= 6
    native['cellSize'] = 432
    native['pixelsPerUnitScale'] = 6
    O.mkdir(parents=True,exist_ok=True)
    for path in [O/'ArcadeVisitor.png', R/'Visitor-HD-complete.png']: atlas.save(path)
    for path in [O/'ArcadeVisitor.json',R/'Visitor-HD-complete.json']:
        path.write_text(json.dumps(native,indent=2),encoding='utf-8')
    hashes={str(p.relative_to(P)):hashlib.sha256(p.read_bytes()).hexdigest() for p in
            [N/'nikotiti.png',N/'nikotiti.json',P/'Assets/AzureDreams/Prefabs/NPCs/NPC_ArcadeVisitor.prefab']}
    report=dict(poses=21,sourceRects=source_rects,alignment=alignment,originalHashes=hashes,
                source=str(source),alphaZeroFraction=float((np.array(atlas)[:,:,3]==0).mean()))
    (R/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    gif=[]
    walk=next(c for c in native['clips'] if c['key']=='walk')
    for phase in range(6):
        canvas=Image.new('RGB',(640,190),(40,46,52))
        for d,seq in enumerate(walk['directions']):
            cel=frames[seq['frames'][phase%len(seq['frames'])]].resize((160,160))
            if d==2: cel=ImageOps.mirror(cel)
            canvas.paste(cel,(d*160,15),cel)
        gif.append(canvas)
    gif[0].save(R/'Visitor-walk.gif',save_all=True,append_images=gif[1:],duration=130,loop=0)
    print(json.dumps(dict(poses=21,atlas=atlas.size,transparent=report['alphaZeroFraction'])))

if __name__ == '__main__':
    parser=argparse.ArgumentParser();parser.add_argument('source',type=Path)
    main(parser.parse_args().source)
