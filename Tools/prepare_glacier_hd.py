"""Prepare Glacier native pose references and document reconstructed partial commands."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/GlacierHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/42_Glacier.json').read_text())
used=list(range(50))+[51+4*d+k for d in range(5)for k in range(3)]+list(range(100,110))
def direction(p):return p//5 if p<25 else (p-25)//3 if p<40 else (p-40)//2 if p<50 else (p-51)//4 if p<70 else (p-100)//2
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15),('magic',20),('sleep',25)]}
actions['hit']=[[dict(frame=100+2*d+k,ticks=4)for k in range(2)]for d in range(5)]
actions['defeated']=[[dict(frame=p,ticks=8)for p in [101+2*d,51+4*d]]for d in range(5)]
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/42_Glacier.png').convert('RGBA');batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=direction(p)*5+2 if 25<=p<50 or p>=100 else p
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox();pic=pic.crop(box);s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=42,used=used,batches=batches,actions=actions),indent=2))
print('Glacier75 poses; full-body reconstructions for shared attack/magic commands and recoil.')
