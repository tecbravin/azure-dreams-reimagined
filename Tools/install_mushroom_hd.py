"""Pack generated Mushrom bowling cels without changing native clips or anchors."""
import json,hashlib,shutil,sys
from pathlib import Path
from PIL import Image
import numpy as np
from install_patty_hd import split
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/MushroomHD'
S=P/'Assets/AzureDreams/Resources/Town/Minigames/BowlingPins'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Minigames/BowlingPins'

def main(source):
    O.mkdir(parents=True,exist_ok=True);(R/'frames').mkdir(exist_ok=True)
    shutil.copyfile(source,R/'generated.png')
    a=np.array(Image.open(source).convert('RGBA'));a[a[:,:,3]<230]=0
    Image.fromarray(a).save(R/'prepared.png')
    cells,rects=split(R/'prepared.png',5,6,29)
    atlas=Image.new('RGBA',(4096,2048))
    for i in range(29):
        im=cells[i//6,i%6]
        old=Image.open(S/f'frame_{i:02d}.png').getbbox()
        im=im.resize(((old[2]-old[0])*8,(old[3]-old[1])*8),Image.Resampling.LANCZOS)
        cel=Image.new('RGBA',(512,512));cel.alpha_composite(im,(old[0]*8,old[1]*8))
        cel.save(R/'frames'/f'frame_{i:02d}.png');atlas.alpha_composite(cel,(i%8*512,i//8*512))
    bank=json.loads((S/'Animations.json').read_text())
    bank.update(cellSize=512,columns=8,originX=256,originY=384,pixelsPerUnit=192)
    for p in [O/'Sprites.png',R/'Mushroom-HD.png']:atlas.save(p)
    for p in [O/'Animations.json',R/'Animations.json']:p.write_text(json.dumps(bank,indent=2),encoding='utf-8')
    hashes={str(p.relative_to(P)):hashlib.sha256(p.read_bytes()).hexdigest() for p in [S/'Sprites.png',S/'Animations.json']}
    (R/'validation.json').write_text(json.dumps(dict(poses=29,source=str(source),sourceRects=rects,originalHashes=hashes),indent=2))
    for clip in bank['clips']:
        frames=[Image.open(R/'frames'/f'frame_{i:02d}.png').resize((192,192)) for i in clip['frames']]
        frames[0].save(R/(clip['name']+'.gif'),save_all=True,append_images=frames[1:],duration=[max(10,round(t*1000/60)) for t in clip['ticks']],loop=0,disposal=2)
    print('Installed29 HD Mushrom frames,6 native clips, unchanged anchors and timings.')

if __name__=='__main__':main(Path(sys.argv[1]))
