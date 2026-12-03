"""Build original Arachne references and curate complete-body HD sequences."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/ArachneHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/12_Arachne.json').read_text())
walk=[15+8*d+k for d in range(5)for k in (0,2,4,6,7)]
used=list(range(15))+walk+list(range(55,70))+[74+8*d+k for d in range(5)for k in range(4)]+[72+8*d for d in range(5)]+list(range(134,144))
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15),('magic',35),('sleep',25),('hit',50)]}
for name in ('walk','magic','sleep'):
 for d,row in enumerate(actions[name]):
  candidates=walk[d*5:d*5+5]if name=='walk'else [74+8*d+k for k in range(4)]+[72+8*d]if name=='magic'else [72+8*d]
  for e in row:e['frame']=min(candidates,key=lambda p:abs(p-e['frame']))
# HD staged collapse uses existing native recoil/rolling/curled body poses.
# This is authored presentation, not a claimed extraction of native defeat.
actions['defeated']=[[dict(frame=p,ticks=t)for p,t in zip([134+2*d,74+8*d,76+8*d,72+8*d],[3,3,4,8])]for d in range(5)]
assert len(used)==90
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/12_Arachne.png').convert('RGBA');batches=[]
groups=[used[:25],used[25:50],used[50:55]+used[55:71],used[71:]]
for b,poses in enumerate(groups):
 out=Image.new('RGBA',(1500,1500))
 for i in range(25):
  p=poses[min(i,len(poses)-1)];pic=im.crop((p%16*96,p//16*96,p%16*96+96,p//16*96+96));box=pic.getchannel('A').getbbox()
  if p>=134:
   d=(p-134)//2;q=d*3;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  if 74<=p<110 and (p-74)%8<4:
   # Magic commands include shared/partial body pieces. Supply complete native
   # anatomy rotated technically as reference; generated art rebuilds volume.
   d=(p-74)//8;q=d*3;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());pic=pic.rotate([-60,0,60,180][(p-74)%8],expand=True,resample=Image.Resampling.NEAREST);box=pic.getchannel('A').getbbox()
  if box is None:
   d=(p-134)//2;q=d*3;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  pic=pic.crop(box);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=12,used=used,batches=batches,actions=actions),indent=2))
print('90bodyposes; curated5/8walk steps, native roll/curl, stagedHDcollapse.')
