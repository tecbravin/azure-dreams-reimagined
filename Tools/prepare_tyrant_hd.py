"""Prepare Tyrant43 source references and weighted HD command-body poses."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/TyrantHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/43_Tyrant.json').read_text())
used=[p for d in range(5)for p in [d*3,*range(15+d*4,19+d*4)]]+[36+4*d+k for d in range(5)for k in range(3)]+list(range(500,510))+list(range(600,615))+list(range(700,710))
def direction(p):return p//3 if p<15 else (p-15)//4 if p<35 else (p-36)//4 if p<55 else (p-500)//2 if p<600 else (p-600)//3 if p<700 else (p-700)//2
def seq(i):
 out=[]
 for e in n['animations'][i]:
  if e['frame']is not None:
   q=e['frame'];q=q//3*3 if q<15 else q;out.append(dict(frame=q,ticks=e['ticks']))
 return out
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15)]}
for name,start,count,ticks in [('magic',500,2,22),('sleep',600,3,14),('hit',700,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=701+2*d,ticks=8),dict(frame=602+3*d,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/43_Tyrant.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<55 else direction(p)*3
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=43,used=used,batches=batches,actions=actions),indent=2));print('Tyrant75poses.')
