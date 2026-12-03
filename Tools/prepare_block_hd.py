"""Prepare Block ROM pose references and complete-body HD command mapping."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/BlockHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/20_Block.json').read_text())
used=list(range(35))+[36+4*d+k for d in range(5)for k in range(3)]+[55+3*d+k for d in range(5)for k in range(2)]+list(range(117,127))
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15),('magic',20),('sleep',25),('hit',55)]}
actions['defeated']=[[dict(frame=p,ticks=8)for p in [118+2*d,56+3*d]]for d in range(5)]
assert len(used)==70
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/20_Block.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i in range(25):
  p=poses[min(i,len(poses)-1)];q=(p-117)//2*3 if p>=117 else (p-55)//3*3 if 55<=p<=68 else p
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  # Shared/partial captures cannot define whole anatomy; retain view direction.
  if box is None or (55<=p<=68 and (box[2]-box[0])*(box[3]-box[1])<180):
   d=(p-55)//3;q=d*3;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  pic=pic.crop(box);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=20,used=used,batches=batches,actions=actions),indent=2))
print('70poses; native idle/walk/attack/guard, complete sleep/recoil references.')
