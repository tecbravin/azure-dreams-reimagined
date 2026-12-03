"""Prepare Garuda native poses and explicit complete-body HD mapping."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/GarudaHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/41_Garuda.json').read_text())
used=[p for d in range(5)for p in [d,*range(5+d*4,9+d*4)]]+[p for d in range(5)for p in [25+d*4,27+d*4,28+d*4]]+list(range(200,210))+[156+5*d+k for d in range(5)for k in range(3)]+list(range(400,410))
def direction(p):return p if p<5 else (p-5)//4 if p<25 else (p-25)//4 if p<45 else (p-156)//5 if p<180 else (p-200)//2 if p<300 else (p-400)//2
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('sleep',40)]}
actions['attack']=[[dict(frame=p,ticks=t)for p,t in [(25+4*d,2),(27+4*d,2),(28+4*d,4)]]for d in range(5)]
for name,start,count,ticks in [('magic',200,2,10),('hit',400,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
# Keep runtime action ordering consistent with other HD species.
actions={name:actions[name]for name in ['idle','walk','attack','magic','sleep','hit']}
actions['defeated']=[[dict(frame=p,ticks=8)for p in [401+2*d,158+5*d]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/41_Garuda.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<180 else direction(p)
  pic=im.crop((q%16*112,q//16*112,q%16*112+112,q//16*112+112));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=41,used=used,batches=batches,actions=actions),indent=2))
print('Garuda75poses mapped.')
