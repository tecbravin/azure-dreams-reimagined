"""Prepare native Univern17 reference views and explicitly authored command-body reconstructions."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/UnivernHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/17_Univern.json').read_text())
used=[d*10+k for d in range(5)for k in [8,9,0,1,2]]+[d*10+k for d in range(5)for k in range(3,8)]+[p for d in range(5)for p in [50+2*d,51+2*d,500+d]]+list(range(200,210))+list(range(300,315))+list(range(400,410))
def direction(p):return p//10 if p<50 else (p-50)//2 if p<60 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2 if p<500 else p-500
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5)]}
actions['attack']=[[dict(frame=50+2*d,ticks=4),dict(frame=51+2*d,ticks=2),dict(frame=500+d,ticks=4)]for d in range(5)]
for name,start,count,ticks in [('magic',200,2,10),('sleep',300,3,14),('hit',400,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=8)for p in [400+2*d,401+2*d,300+3*d,302+3*d]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/17_Univern.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<60 and p%2==0 else direction(p)*10+8
  if p<50:q=p
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=17,used=used,batches=batches,actions=actions),indent=2))
print('Univern100poses mapped.')
