"""Prepare Zu native references and explicit complete-body action aliases."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/ZuHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/38_Zu.json').read_text())
used=list(range(25))+[26+4*d+k for d in range(5)for k in range(3)]+list(range(200,210))+list(range(300,315))+list(range(400,410))
def direction(p):return p//5 if p<25 else (p-26)//4 if p<45 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2
def seq(i):
 out=[]
 for e in n['animations'][i]:
  if e['frame']is not None:
   q=e['frame'];q=(q-25)//4*5 if 25<=q<45 and (q-25)%4==0 else q;out.append(dict(frame=q,ticks=e['ticks']))
 return out
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15)]}
for name,start,count,ticks in [('magic',200,2,10),('sleep',300,3,14),('hit',400,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=t)for p,t in zip([400+2*d,401+2*d,300+3*d,302+3*d],[3,3,4,8])]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/38_Zu.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<45 else direction(p)*5
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=38,used=used,batches=batches,actions=actions),indent=2))
print('Zu75poses mapped,4stage defeat.')
