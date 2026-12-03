"""Prepare Kid4 original references with explicit HD pose aliases/reconstructions."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/KidHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/04_Kid.json').read_text())
native=[[1,2,3,0,2]]+[[d*6-1,d*6,d*6+1,d*6+2,d*6+3]for d in range(1,5)]
used=list(range(25))+list(range(100,115))+list(range(200,210))+list(range(300,315))+list(range(400,410))
def direction(p):return p//5 if p<25 else (p-100)//3 if p<200 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2
actions={}
for name,start in [('idle',0),('walk',5)]:
 rows=[]
 for d in range(5):
  mapping={p:d*5+i for i,p in reversed(list(enumerate(native[d])))}
  mapping[d*6-2 if d else 0]=d*5 if d else 3
  rows.append([dict(frame=mapping[e['frame']],ticks=e['ticks'])for e in n['animations'][start+d]if e['frame']is not None])
 actions[name]=rows
actions['attack']=[[dict(frame=100+d*3+k,ticks=e['ticks'])for k,e in enumerate(n['animations'][50+d])if e['frame']is not None]for d in range(5)]
actions['magic']=[[dict(frame=200+d*2+k,ticks=10)for k in range(2)]for d in range(5)]
actions['sleep']=[[dict(frame=300+d*3+k,ticks=e['ticks'])for k,e in enumerate(n['animations'][10+d])if e['frame']is not None]for d in range(5)]
actions['hit']=[[dict(frame=400+d*2+k,ticks=4)for k in range(2)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=8)for p in [400+d*2,401+d*2,300+d*3,302+d*3]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/04_Kid.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  d=direction(p);q=native[d][p%5]if p<25 else 145+d*3+(p-100)%3 if p<200 else native[d][0]
  if 300<=p<315:q=[28,31,37,43,49][d]+(p-300)%3
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));bb=pic.getchannel('A').getbbox()
  if not bb:bb=(0,0,96,96)
  pic=pic.crop(bb);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=4,used=used,nativeLocomotion=native,batches=batches,actions=actions),indent=2))
print('Kid75poses mapped.')
