"""Prepare Mandara source references and explicit full-body HD mapping."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/MandaraHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/39_Mandara.json').read_text())
used=[p for d in range(5)for p in [d*3,*range(16+d*5,20+d*5)]]+list(range(40,55))+list(range(200,210))+list(range(300,315))+list(range(400,410))
def direction(p):return p//3 if p<15 else (p-15)//5 if p<40 else (p-40)//3 if p<55 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2
def seq(i):
 out=[]
 for e in n['animations'][i]:
  if e['frame']is not None:
   q=e['frame'];q=q//3*3 if q<15 else (q-15)//5*3 if (q-15)%5==0 and q<40 else q;out.append(dict(frame=q,ticks=e['ticks']))
 return out
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5)]}
actions['attack']=[[dict(frame=40+3*d+k,ticks=t)for k,t in enumerate([2,4,8])]for d in range(5)]
for name,start,count,ticks in [('magic',200,2,10),('sleep',300,3,14),('hit',400,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=8)for p in [401+2*d,302+3*d]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/39_Mandara.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<55 else direction(p)*3
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=39,used=used,batches=batches,actions=actions),indent=2))
print('Mandara75poses mapped.')
