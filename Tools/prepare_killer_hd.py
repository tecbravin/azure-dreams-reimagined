"""Prepare Killer40 pose references and native weighted sequences."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/KillerHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/40_Killer.json').read_text())
used=[p for d in range(5)for p in [d*2,*range(10+d*4,14+d*4)]]+[p for d in range(5)for p in [31+d*3,32+d*3,500+d]]+list(range(200,210))+list(range(300,315))+list(range(400,410))
def direction(p):return p//2 if p<10 else (p-10)//4 if p<30 else (p-31)//3 if p<45 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2 if p<500 else p-500
def seq(i,d):return [dict(frame=d*2 if e['frame']in[d*2,d*2+1,30+d*3]else e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d,d)for d in range(5)]for name,start in [('idle',0),('walk',5)]}
actions['attack']=[[dict(frame=p,ticks=t)for p,t in [(31+d*3,2),(32+d*3,8),(500+d,2)]]for d in range(5)]
actions['attack'][2].append(dict(frame=502,ticks=2)) # Native profile has an extra2tick recovery entry.
for name,start,count,ticks in [('magic',200,2,11),('sleep',300,3,14),('hit',400,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=401+2*d,ticks=8),dict(frame=302+3*d,ticks=8)]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/40_Killer.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  d=direction(p);q=p if p<45 else d*2
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=40,used=used,batches=batches,actions=actions),indent=2));print('Killer75poses.')
