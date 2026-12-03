"""Register imagegen cat/bird poses into their original native UV rectangles at 8x.

No pixel painting or shape warping: crop, uniform fit, alignment, packing and previews.
"""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image

P=Path(__file__).resolve().parents[1];O=P/'ArtExperiments/CatBirdHD/Guided-v1'

def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
 manifest=json.loads((O/'manifest.json').read_text());src=P/manifest['source'];assert digest(src)==manifest['sourceSha256']
 native=Image.open(src).convert('RGBA');atlas=Image.new('RGBA',(native.width*8,native.height*8));records=[];missing=[]
 (O/'Frames').mkdir(exist_ok=True)
 for e in manifest['entries']:
  path=O/'Generated'/f"{e['id']}.png"
  if not path.exists():missing.append(e['id']);continue
  im=Image.open(path).convert('RGBA');a=np.array(im)[:,:,3];ys,xs=np.where(a>16)
  assert len(xs)and a[0,0]<=1,('Invalid background',e['id'])
  haze=float(a[(a>1)&(a<64)].sum())/max(1,float(a[a>=128].sum()));assert haze<.025,('Haze',e['id'],haze)
  cut=im.crop((int(xs.min()),int(ys.min()),int(xs.max()+1),int(ys.max()+1)))
  x0,y0,x1,y1=e['nativeRectInclusive'];w,h=x1-x0+1,y1-y0+1
  ref=native.crop((x0,y0,x1+1,y1+1));ry,rx=np.where(np.array(ref)[:,:,3]>128)
  targetW=(rx.max()-rx.min()+1)*8;targetH=(ry.max()-ry.min()+1)*8
  scale=min(targetW/cut.width,targetH/cut.height)
  cut=cut.resize((max(1,round(cut.width*scale)),max(1,round(cut.height*scale))),Image.Resampling.LANCZOS)
  frame=Image.new('RGBA',(w*8,h*8));x=round((rx.min()+rx.max()+1)*4-cut.width/2);y=int((ry.max()+1)*8-cut.height)
  frame.paste(cut,(x,y));frame.save(O/'Frames'/f"{e['id']}.png");atlas.paste(frame,(x0*8,y0*8))
  assert x>=0 and y>=0 and x+cut.width<=w*8 and y+cut.height<=h*8
  records.append(dict(id=e['id'],cellSize=list(frame.size),drawSize=list(cut.size),scale=round(scale,5),hazeRatio=round(haze,5)))
 (O/'registration.json').write_text(json.dumps({'records':records,'missing':missing,'nativeUnchanged':True},indent=2))
 if missing:print('Missing',missing);return
 atlas.save(O/'CatBird.png');target=P/'Assets/AzureDreams/Resources/Reimagined/Town/Critters/CatBird.png';target.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(O/'CatBird.png',target)
 contact=Image.new('RGBA',(5*320,3*320),(42,49,59,255))
 for i,e in enumerate(manifest['entries']):
  frame=Image.open(O/'Frames'/f"{e['id']}.png");frame.thumbnail((300,280),Image.Resampling.LANCZOS);contact.alpha_composite(frame,((i%5)*320+10,(i//5)*320+20))
 contact.convert('RGB').save(O/'poses-contact.png')
 for name,ids,ms in [('cat-walk',['cat-00','cat-01','cat-02'],222),('cat-pounce',['cat-03','cat-04','cat-03'],380),('bird-ground',[f'bird-{i:02d}'for i in range(4)],250),('bird-flight',[f'bird-{i:02d}'for i in range(4,8)],70)]:
  frames=[]
  for ident in ids:
   im=Image.open(O/'Frames'/f'{ident}.png').convert('RGBA');canvas=Image.new('RGBA',(384,256),(42,49,59,255));canvas.alpha_composite(im,((384-im.width)//2,230-im.height));frames.append(canvas.convert('RGB'))
  frames[0].save(O/f'{name}.gif',save_all=True,append_images=frames[1:],duration=ms,loop=0,disposal=2)
 result={'passed':True,'poses':13,'dimensions':list(atlas.size),'nativeUnchanged':digest(src)==manifest['sourceSha256'],'outputSha256':digest(target),'installedPath':str(target.relative_to(P)),'scale':8,'alphaHazeFlags':[]}
 (O/'install-result.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))

if __name__=='__main__':main()
