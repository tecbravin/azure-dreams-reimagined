"""Prepare Barong31 native pose references and HD weighted sequences."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/BarongHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/31_Barong.json').read_text())
used=[p for d in range(5)for p in [*range(d*4,d*4+4),500+d]]+[p for d in range(5)for p in [*range(20+d*4,24+d*4),600+d]]+list(range(1000,1015))+list(range(700,710))+list(range(800,815))+list(range(900,910))
def direction(p):return p//4 if p<20 else (p-20)//4 if p<40 else p-500 if p<600 else p-600 if p<700 else (p-700)//2 if p<800 else (p-800)//3 if p<900 else (p-900)//2 if p<1000 else (p-1000)//3
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5)]}
actions['attack']=[[dict(frame=1000+d*3+[0,1,2,1][k],ticks=e['ticks'])for k,e in enumerate(n['animations'][15+d])if e['frame']is not None]for d in range(5)]
for name,start,count,ticks in [('magic',700,2,15),('sleep',800,3,14),('hit',900,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=901+2*d,ticks=8),dict(frame=802+3*d,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/31_Barong.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  d=direction(p);q=p if p<40 else d*4
  if p>=1000:q=[d*4+1,d*4+2,40+d][(p-1000)%3]
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=31,used=used,batches=batches,actions=actions),indent=2));print('Barong100poses.')
