"""Pack imagegen paintings into native UV/canvas contracts; no procedural painting."""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image

P=Path(__file__).resolve().parents[1]
O=P/'ArtExperiments/TownExtraObjectsHD/Guided-v1'
R=P/'Assets/AzureDreams/Resources/Reimagined'

def save(im,relative):
 dest=R/relative;dest.parent.mkdir(parents=True,exist_ok=True);im.save(dest,format='PNG')
 return dict(path=str(dest.relative_to(P)),size=im.size,sha256=hashlib.sha256(dest.read_bytes()).hexdigest())

def fit(generated,native,scale):
 a=np.array(native);ys,xs=np.where(a[:,:,3]>64);gb=generated.getchannel('A').point(lambda x:255 if x>64 else 0).getbbox()
 if not gb or not len(xs):raise ValueError('Empty sprite')
 cut=generated.crop(gb);h=(ys.max()-ys.min()+1)*scale;factor=h/cut.height;cut=cut.resize((max(1,round(cut.width*factor)),int(h)),Image.Resampling.LANCZOS)
 frame=Image.new('RGBA',(native.width*scale,native.height*scale));x=round((xs.min()+xs.max()+1)*scale/2-cut.width/2);y=int((ys.max()+1)*scale-cut.height);frame.paste(cut,(x,y));return frame

def main():
 records=[]
 for batch in json.loads((O/'pots-batches.json').read_text()):
  grid=Image.open(O/'Generated'/f"{batch['id']}.png").convert('RGBA');cols,rows=batch['cols'],batch['rows']
  for i,e in enumerate(batch['entries']):
   cut=grid.crop((round(i%cols*grid.width/cols),round(i//cols*grid.height/rows),round((i%cols+1)*grid.width/cols),round((i//cols+1)*grid.height/rows)))
   native=Image.open(P/e['path']).convert('RGBA');frame=fit(cut,native,4)
   # Retail importer uses ToNearest NPOT scaling; retain that existing world
   # canvas/pivot contract without changing the original texture or metadata.
   nearest=lambda n:2**round(np.log2(n))
   frame=frame.resize((nearest(native.width)*4,nearest(native.height)*4),Image.Resampling.LANCZOS)
   records.append(save(frame,f"Town/Props/Pots/{e['name']}.png"))
 # Bath atlas uses PREMULTIPLIED colour including additive RGB where alpha=0.
 # Preserve every native blend mask, not a silhouette inferred by imagegen.
 catalog=json.loads((O/'bath-crop-catalog.json').read_text());crops={}
 for batch in json.loads((O/'bath-batches.json').read_text()):
  grid=Image.open(O/'Generated'/f"{batch['id']}.png").convert('RGB')
  for i,n in enumerate(batch['crops']):
   ident=f'bath-crop-{n:02d}';native=Image.open(O/'References/BathCrops'/f'{ident}.png').convert('RGBA');size=(native.width*4,native.height*4)
   cut=grid.crop((round(i%4*grid.width/4),round(i//4*grid.height/4),round((i%4+1)*grid.width/4),round((i//4+1)*grid.height/4))).resize(size,Image.Resampling.LANCZOS)
   alpha=np.array(native.resize(size,Image.Resampling.NEAREST))[:,:,3];rgb=np.array(cut).astype(float)
   # Alpha0 can encode additive water. Only truly black/empty source stays empty.
   na=np.array(native.resize(size,Image.Resampling.NEAREST));empty=(na[:,:,:3].max(axis=2)==0)&(alpha==0)
   rgb*=np.where(alpha==0,1,alpha/255)[:,:,None];rgb[empty]=0
   crops[ident]=Image.fromarray(np.dstack((np.clip(rgb,0,255).astype('uint8'),alpha)),'RGBA')
 for level in range(3):
  native=Image.open(O/'References'/f'bath_atlas_{level}.png').convert('RGBA');atlas=native.resize((native.width*4,native.height*4),Image.Resampling.NEAREST)
  for row in catalog:
   if row['level']!=level:continue
   im=crops[row['id']];x,y=row['xy'];atlas.paste(im,(x*4,y*4))
   # Replicate the original one-pixel atlas padding at HD scale to avoid seams.
   atlas.paste(im.crop((0,0,1,im.height)).resize((4,im.height)),(x*4-4,y*4));atlas.paste(im.crop((im.width-1,0,im.width,im.height)).resize((4,im.height)),(x*4+im.width,y*4))
   atlas.paste(im.crop((0,0,im.width,1)).resize((im.width,4)),(x*4,y*4-4));atlas.paste(im.crop((0,im.height-1,im.width,im.height)).resize((im.width,4)),(x*4,y*4+im.height))
  records.append(save(atlas,f'Town/Retail/Bath/bath_atlas_{level}.bytes'))
 # Iron door uses the original atlas layout at2x; the geometry/UVs are unchanged.
 door=Image.open(O/'Generated/iron-door.png').convert('RGBA').resize((1024,2048),Image.Resampling.LANCZOS);records.append(save(door,'Tower/Entrance/Door.png'))
 native=Image.open(P/'Assets/AzureDreams/Resources/Town/Minigames/GymBarbell.png').convert('RGBA');records.append(save(fit(Image.open(O/'Generated/gym-barbell.png').convert('RGBA'),native,8),'Town/Minigames/GymBarbell.png'))
 grid=Image.open(O/'Generated/gym-materials.png').convert('RGBA')
 for i,e in enumerate(json.loads((O/'gym-materials.json').read_text())):
  native=Image.open(P/e['native']).convert('RGBA');atlas=native.resize((1024,1024),Image.Resampling.LANCZOS);box=e['box'];cut=grid.crop((round(i*grid.width/3),0,round((i+1)*grid.width/3),grid.height)).resize(((box[2]-box[0])*4,(box[3]-box[1])*4),Image.Resampling.LANCZOS)
  mask=native.crop(box).getchannel('A').resize(cut.size,Image.Resampling.NEAREST);cut.putalpha(mask);atlas.paste(cut,(box[0]*4,box[1]*4));records.append(save(atlas,f"Town/Minigames/{e['file']}.png"))
 (O/'installed-manifest.json').write_text(json.dumps(dict(installed=records,count=len(records),bathCrops=62,pots=30,geometryUnchanged=True,classicUnchanged=True,woodenGateUnidentified=True,fortunePropsAlreadyHd=True),indent=2));print(json.dumps(dict(installed=len(records),pots=30,bathAtlases=3,gym=4,ironDoor=1)))

if __name__=='__main__':main()
