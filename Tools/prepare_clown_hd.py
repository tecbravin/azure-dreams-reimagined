"""Prepare original Clown body references; preserve native weighted commands."""
import json
import numpy as np
import build_monster_hd_variants as variants
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/ClownHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/16_Clown.json').read_text())
used=list(range(25))+[85+5*d+k for d in range(5)for k in (0,2,4)]+[110+5*d+k for d in range(5)for k in (0,2,4)]+[68+4*d for d in range(5)]+list(range(135,145))
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',0),('attack',30),('magic',35),('sleep',20),('hit',45)]}
for name,start in [('attack',85),('magic',110)]:
 for d,row in enumerate(actions[name]):
  candidates=[start+5*d+k for k in (0,2,4)]
  for e in row:e['frame']=min(candidates,key=lambda p:abs(p-e['frame']))
actions['defeated']=[[dict(frame=136+2*d,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/16_Clown.png').convert('RGBA');batches=[]
retail=Image.open(P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_10.png').convert('RGBA')
indexed=np.array(retail);pal=variants.entry(16)['enemy'];rgb=np.array([[(c>>16)&255,(c>>8)&255,c&255]for c in pal],dtype=np.uint8);indexed[:,:,:3]=rgb[indexed[:,:,0]];retail=Image.fromarray(indexed)
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i in range(25):
  p=poses[min(i,len(poses)-1)];pic=im.crop((p%16*96,p//16*96,p%16*96+96,p//16*96+96));box=pic.getchannel('A').getbbox()
  if p>=135:
   # Some native hit captures are detached polygons; use complete original
   # direction as anatomy reference for the generated recoil.
   q=(p-135)//2*5;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  if b==2 and i in (20,21,22):
   pic=im.crop((0,0,96,96));box=pic.getchannel('A').getbbox()
  if 85<=p<135 or p in (68,72,76,80,84):
   # Raw attack/magic commands contain detached parts and pink staging markers.
   # The established retail builder already composes/filter these correctly.
   if p>=110:d=(p-110)//5;col=12+((p-110)%5//2)*2;col=min(col,17)
   elif p>=85:d=(p-85)//5;col=7+((p-85)%5//2)*2
   else:d=(p-68)//4;col=18
   pic=retail.crop((col*128,d*128,col*128+128,d*128+128));box=pic.getchannel('A').getbbox()
  if box is None:
   q=(p-68)//4*5;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  pic=pic.crop(box);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 if b==2:poses += [110,112,114]
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=16,used=used,batches=batches,actions=actions),indent=2))
print('70bodyposes with native ticks;3attack/3magic keyposes per direction.')
