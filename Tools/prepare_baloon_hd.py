"""Prepare original-ROM pose references for imagegen; no art synthesis."""
import json
from pathlib import Path
from PIL import Image

P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/BaloonHD/FullSheet-v1'
R.mkdir(parents=True,exist_ok=True)
(R/'raw').mkdir(exist_ok=True)
native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/25_Baloon.json').read_text())
used=list(range(40))+[p for d in range(5) for p in [57+10*d,59+10*d,60+10*d,63+10*d]]+[106+2*d for d in range(5)]+[117+3*d for d in range(5)]+list(range(130,145))
assert len(used)==85
def seq(index):return [dict(frame=e['frame'],ticks=e['ticks'])for e in native['animations'][index]if e['frame']is not None]
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',45),('magic',55),('sleep',65),('hit',60)]}
for name,rows in actions.items():
 for d,row in enumerate(rows):
  candidates=([57+10*d,59+10*d,60+10*d,63+10*d] if name=='attack' else [57+10*d,59+10*d,60+10*d,106+2*d] if name=='magic' else [117+3*d] if name=='hit' else used)
  for e in row:
   if e['frame']not in used:e['frame']=min(candidates,key=lambda p:abs(p-e['frame']))
actions['defeated']=[[dict(frame=117+3*d,ticks=10)]for d in range(5)]
# Generated side-on sleep views drifted toward front-facing anatomy. Hold the
# matching original-direction idle poses instead of displaying a wrong angle.
for e,p in zip(actions['sleep'][2],[8,9,10]):e['frame']=p
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/25_Baloon.png').convert('RGBA')
batches=[]
for b,start in enumerate(range(0,len(used),25)):
 poses=used[start:start+25];ref=Image.new('RGBA',(1500,1500))
 for i in range(25):
  p=poses[min(i,len(poses)-1)];pic=im.crop((p%16*128,p//16*128,p%16*128+128,p//16*128+128));box=pic.getchannel('A').getbbox();pic=pic.crop(box);s=min(240/pic.width,250/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);ref.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+275-pic.height))
 if b==3:
  # Replace two partial hit captures with complete side/back references.
  first=Image.open(R/'reference-0.png')
  ref.paste(first.crop((0,300,300,600)),(0,600))
  ref.paste(first.crop((900,300,1200,600)),(300,600))
  # Extra rear-view generated cells replace sleep captures whose AI angles
  # drifted toward the front; no raster anatomy is repainted by this tool.
  poses += [120,123,138,139,140,141,142,143,144]
 ref.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=25,used=used,batches=batches,actions=actions),indent=2))
print('85 original body poses;4 reference grids; curated attack/magic intermediates documented.')
