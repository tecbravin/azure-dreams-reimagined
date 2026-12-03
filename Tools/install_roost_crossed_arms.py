"""Pack three imagegen standing views into Roost's existing HD bank; retain timing/pivots."""
from pathlib import Path
import hashlib
import json
import shutil
import sys
from PIL import Image
from install_patty_hd import split

P = Path(__file__).resolve().parents[1]
R = P / 'ArtExperiments/RoostHD/CrossedArms-v1'
O = P / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def main(source):
    R.mkdir(parents=True, exist_ok=True)
    target = O / 'roost.png'
    backup = R / 'before.png'
    if not backup.exists():
        shutil.copyfile(target, backup)
    shutil.copyfile(source, R / 'generated.png')
    views, _ = split(R / 'generated.png', 1, 3)
    old = Image.open(backup).convert('RGBA')
    data = json.loads((O / 'roost.json').read_text())
    cell = data['cellSize']
    atlas = Image.new('RGBA', old.size)
    report = []
    for i in range(3):
        bounds = old.crop((i*cell, 0, (i+1)*cell, cell)).getbbox()
        pic = views[0, i]
        # Height and feet match the existing sprite. Preserve the generated aspect ratio.
        h = bounds[3] - bounds[1]
        w = round(pic.width * h / pic.height)
        pic = pic.resize((w, h), Image.Resampling.LANCZOS)
        x = round((bounds[0]+bounds[2]-w)/2)
        y = bounds[3]-h
        assert x > 0 and x+w < cell and y > 0 and y+h < cell
        frame = Image.new('RGBA', (cell, cell))
        frame.alpha_composite(pic, (x,y))
        frame.save(R / f'view-{i}.png')
        atlas.alpha_composite(frame, (i*cell,0))
        report.append({'frame':i,'bounds':frame.getbbox(),'oldFootY':bounds[3]})
    assert atlas.size == old.size
    assert not atlas.crop((3*cell,0,atlas.width,atlas.height)).getbbox()
    atlas.save(R / 'Roost-crossed-arms.png')
    atlas.save(target)
    preview = Image.new('RGBA',(cell*3,cell),(42,46,54,255))
    preview.alpha_composite(atlas.crop((0,0,cell*3,cell)))
    preview.convert('RGB').save(R / 'preview.png')
    (R / 'validation.json').write_text(json.dumps({'passed':True,'size':atlas.size,'frames':report,'jsonSha256':hashlib.sha256((O/'roost.json').read_bytes()).hexdigest()},indent=2))
    print(json.dumps(report))

if __name__ == '__main__':
    main(sys.argv[1])
