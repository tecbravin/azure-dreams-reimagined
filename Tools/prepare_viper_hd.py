"""Prepare original Viper body references and complete-body HD command aliases."""
import json
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/ViperHD/FullSheet-v1';R.mkdir(parents=True,exist_ok=True);(R/'raw').mkdir(exist_ok=True)
n=json.loads((P.parent/'extracted_assets/rom_monster_sprites/36_Viper.json').read_text())
used=list(range(50))+[51+5*d+k for d in range(5)for k in range(4)]+[136+2*d for d in range(5)]
def seq(i):return [dict(frame=e['frame'],ticks=e['ticks'])for e in n['animations'][i]if e['frame']is not None]
# Native coil commands supply a readable HD charge/sleep body instead of
# inventing body frames from shared effects in the large raw magic bank.
actions={name:[seq(start+d)for d in range(5)]for name,start in [('idle',0),('walk',5),('attack',15),('magic',36),('sleep',41),('hit',71)]}
for d,row in enumerate(actions['hit']):
 for e in row:e['frame']=136+2*d
actions['defeated']=[[dict(frame=p,ticks=t)for p,t in zip([136+2*d,35+3*d,37+3*d,54+5*d],[3,3,4,8])]for d in range(5)]
assert len(used)==75
im=Image.open(P.parent/'extracted_assets/rom_monster_sprites/36_Viper.png').convert('RGBA');batches=[]
groups=[used[:25],used[25:50],[p for d in range(5)for p in [51+5*d+k for k in range(4)]+[136+2*d]]]
for b,poses in enumerate(groups):
 out=Image.new('RGBA',(1500,1500))
 for i,p in enumerate(poses):
  q=(p-136)//2*3 if p>=136 else p
  if 51<=p<=74:q=(p-51)//5*3
  pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  if box is None:
   d=(p-51)//5;q=d*3;pic=im.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));box=pic.getchannel('A').getbbox()
  pic=pic.crop(box)
  if 51<=p<=74:pic=pic.resize((pic.width,round(pic.height*[.70,.62,.55,.60][(p-51)%5])),Image.Resampling.NEAREST)
  s=min(240/pic.width,240/pic.height);pic=pic.resize((round(pic.width*s),round(pic.height*s)),Image.Resampling.NEAREST);out.alpha_composite(pic,(i%5*300+(300-pic.width)//2,i//5*300+270-pic.height))
 out.save(R/f'reference-{b}.png');batches.append(dict(file=f'batch-{b}.png',poses=poses))
(R/'source-map.json').write_text(json.dumps(dict(species=36,used=used,batches=batches,actions=actions),indent=2))
pic=im.crop((50%16*96,50//16*96,50%16*96+96,50//16*96+96));pic=pic.crop(pic.getchannel('A').getbbox());pic.resize((pic.width*10,pic.height*10),Image.Resampling.NEAREST).save(R/'original-coil.png')
print('75poses: complete idle/walk/attack, coil charge/sleep, reconstructed recoil.')
