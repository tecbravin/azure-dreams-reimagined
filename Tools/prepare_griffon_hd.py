"""Crop source-ROM Griffon poses for faithful imagegen references."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/GriffonHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/08_Griffon.json').read_text())
used=list(range(25))+list(range(55,75))+list(range(75,85,2))+list(range(135,145))
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
# Existing retail builder species8 uses attack20, sleep30, magic50 with
# fallback idle body. Use native full-body guard15 for HD casting instead
# of promoting detached/shared spell effects to anatomical body frames.
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',20),('magic',15),('sleep',30),('hit',60)]}
actions['defeated']=[[dict(frame=136+2*d,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/08_Griffon.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i in range(25):
  p=poses[min(i,len(poses)-1)];pic=im.crop((p%16*96,p//16*96,p%16*96+96,p//16*96+96))
  if pic.getchannel('A').getbbox() is None:
   # Sleep bank commands reference shared VRAM and have no local body pixels.
   # Existing retail builder's fallback is a crouched idle body.
   q=(p-75)//2*5;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());pic=pic.resize((pic.width,round(pic.height*.65)),Image.Resampling.NEAREST)
  pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=8,used=used,batches=batches,actions=actions),indent=2))
print('60bodyposes prepared; actual attack20 and guard15 casting.')
