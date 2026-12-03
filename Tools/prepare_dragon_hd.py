"""Prepare Dragon3 native pose timing and complete-body HD references."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/DragonHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/03_Dragon.json').read_text())
used=[d*3+k for d in range(5)for k in range(3)]+[15+d*6+k for d in range(5)for k in range(6)]+[500+d for d in range(5)]+[100+d*5+k for d in range(5)for k in range(2)]+[200+d*3+k for d in range(5)for k in range(3)]+[300+d*3+k for d in range(5)for k in range(3)]+[400+d*2+k for d in range(5)for k in range(2)]
def direction(p):return p//3 if p<15 else (p-15)//6 if p<45 else (p-100)//5 if p<200 else (p-200)//3 if p<300 else (p-300)//3 if p<400 else (p-400)//2 if p<500 else p-500
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',50)]}
actions['magic']=[[dict(frame=200+d*3+k,ticks=[6,12,18][k])for k in range(3)]for d in range(5)]
actions['sleep']=[[dict(frame=300+d*3+k,ticks=14)for k in range(3)]for d in range(5)]
actions['hit']=[[dict(frame=400+d*2+k,ticks=4)for k in range(2)]for d in range(5)]
actions['defeated']=[[dict(frame=401+d*2,ticks=8),dict(frame=302+d*3,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/03_Dragon.png').convert('RGBA');batches=[]
# Two 5x5 locomotion grids: direction rows, each has5poses. 0=3idle+first2walk;1=remaining4walk+neutral.
used=[p for d in range(5)for p in [d*3,d*3+1,d*3+2,15+d*6,16+d*6]]+[p for d in range(5)for p in [17+d*6,18+d*6,19+d*6,20+d*6,500+d]]+used[50:]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  d=direction(p);q=p if p<45 else d*3
  if 100<=p<200:q=p
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));bb=pic.getchannel('A').getbbox()or(0,0,96,96);pic=pic.crop(bb);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=3,used=used,batches=batches,actions=actions),indent=2));print(len(used),'Dragon poses.')
