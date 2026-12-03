"""Prepare Death HD reference batches; partial command bodies reconstructed explicitly."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/DeathHD/FullSheet-v1';(R/'raw').mkdir(parents=True,exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/15_Death.json').read_text())
used=list(range(15))+list(range(200,210))+list(range(300,315))+list(range(400,410))+list(range(500,515))+list(range(600,610))
def direction(p):return p//3 if p<15 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2 if p<500 else (p-500)//3 if p<600 else (p-600)//2
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={'idle':[seq(d)for d in range(5)]}
for name,start,count,ticks in [('walk',200,2,8),('attack',300,3,6),('magic',400,2,10),('sleep',500,3,14),('hit',600,2,4)]:actions[name]=[[dict(frame=start+count*d+k,ticks=ticks)for k in range(count)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=8)for p in [601+2*d,502+3*d]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/15_Death.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=p if p<15 else direction(p)*3
  pic=im.crop((q%16*112,q//16*112,q%16*112+112,q//16*112+112));pic=pic.crop(pic.getchannel('A').getbbox());s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=15,used=used,batches=batches,actions=actions),indent=2))
print('75poses mapped.')
