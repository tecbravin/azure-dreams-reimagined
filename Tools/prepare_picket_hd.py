"""Prepare original Picket pose references and curated complete-body clips."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/PicketHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/32_Picket.json').read_text())
walk=[15+7*d+k for d in range(5)for k in (0,1,3,5,6)]
theft=[75+4*d+k for d in range(5)for k in (0,3)]
used=list(range(15))+walk+list(range(50,65))+theft+[66+2*d for d in range(5)]+[120+5*d for d in range(5)]
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15),('magic',40),('sleep',30),('hit',50)]}
for d in range(5):actions['attack'][d]+=seq(40+d)
for name in ('walk','attack','magic','hit'):
 for d,row in enumerate(actions[name]):
  candidates=walk[d*5:d*5+5]if name=='walk'else [50+3*d+k for k in range(3)]+theft[d*2:d*2+2]if name=='attack'else theft[d*2:d*2+2]if name=='magic'else [120+5*d]
  for e in row:e['frame']=min(candidates,key=lambda p:abs(p-e['frame']))
# Existing AnimateFade route plays this authored HD collapse before fading.
actions['defeated']=[[dict(frame=p,ticks=t)for p,t in zip([120+5*d,50+3*d,52+3*d,66+2*d],[3,3,4,8])]for d in range(5)]
assert len(used)==75
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/32_Picket.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=(p-120)//5*3 if p>=120 else (p-75)//4*3 if 75<=p<95 else p
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  if box is None:
   # Shared theft callbacks have no local body pixels; use complete native
   # anatomy for the generated reach rather than detached effects.
   d=(p-75)//4 if 75<=p<95 else (p-66)//2;q=d*3
   pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  pic=pic.crop(box);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=32,used=used,batches=batches,actions=actions),indent=2))
print('75poses; native attack+theft, curated walk/reach; full-body recoil reference.')
