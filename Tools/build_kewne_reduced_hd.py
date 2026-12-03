"""Pack the guided Kewne HD reduced experiment: three native views, four hover phases.

Artwork comes only from imagegen. This tool crops references, uniformly registers
generated sprites, measures fidelity with the existing native checker and writes previews.
It never changes Assets or the installed HD version.
"""
from pathlib import Path
import hashlib,json,argparse
import numpy as np
from PIL import Image,ImageDraw
import koh_hd_base as base

P=Path(__file__).resolve().parents[1]
O=P/'ArtExperiments/KewneHDBase/ExperimentalReduced-v1'
G=P/'ArtExperiments/KewneHDBase/locomotion'
ROWS=[0,2,4]
COLS=[0,2,4,6]

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def prepare():
 for d in ['References','Frames','Generated','Prompts']: (O/d).mkdir(parents=True,exist_ok=True)
 native=Image.open(P/'Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png').convert('RGBA')
 reduced=Image.new('RGBA',(64*4,64*3))
 for rr,r in enumerate(ROWS):
  for cc,c in enumerate(COLS):
   reduced.paste(native.crop((c*64,r*64,(c+1)*64,(r+1)*64)),(cc*64,rr*64))
  for kind,path in [('smooth',G/'smooth-sheet-x8.png'),('parts',G/'parts/parts-sheet-x8.png'),('outline',G/'outline-sheet-x8.png')]:
   im=Image.open(path);strip=Image.new(im.mode,(512*3,512))
   for i,c in enumerate(COLS[1:]):strip.paste(im.crop((c*512,r*512,(c+1)*512,(r+1)*512)),(i*512,0))
   strip.save(O/'References'/f'row{r}-{kind}-phases246.png')
 reduced.save(O/'References/native-reduced.png')
 (O/'manifest.json').write_text(json.dumps({'nativeSource':'Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png','sourceSha256':sha(P/'Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png'),'nativeRows':ROWS,'nativeColumns':COLS,'cell':512,'grid':[4,3],'views':['front','side','back'],'phaseStride':2,'generatedOnly':True},indent=2))

def score(ref,im):
 a=np.array(ref.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128
 b=np.array(im.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128
 return float((a&b).sum()/max(1,(a|b).sum()))

def register(im,ref):
 a=np.array(im);ys,xs=np.where(a[:,:,3]>64);ry,rx=np.where(np.array(ref)[:,:,3]>64)
 box=(int(xs.min()),int(ys.min()),int(xs.max()+1),int(ys.max()+1))
 factor=(ry.max()-ry.min()+1)/(ys.max()-ys.min()+1)
 cut=im.crop(box);cut=cut.resize((round(cut.width*factor),round(cut.height*factor)),Image.Resampling.LANCZOS)
 x=round((rx.min()+rx.max()+1-cut.width)/2);y=int(ry.max()+1-cut.height)
 best=None
 for dx in range(-4,5):
  frame=Image.new('RGBA',(512,512));frame.paste(cut,(x+dx,y));iou=score(ref,frame)
  if best is None or iou>best[0]:best=(iou,frame,dx)
 return best

def assemble():
 sheet=Image.new('RGBA',(2048,1536));records=[]
 for rr,r in enumerate(ROWS):
  for cc,c in enumerate(COLS):
   ident=f'r{r:02d}-c{c:02d}';path=O/'Generated'/f'{ident}.png'
   ref=Image.open(G/'frames'/f'r{r:02d}_c{c:02d}_ref.png').convert('RGBA')
   candidates=[path]+sorted((O/'Generated').glob(f'{ident}-retry*.png'))
   candidates=[p for p in candidates if p.exists()]
   if not candidates:raise RuntimeError(f'Missing {ident}')
   results=[(*register(Image.open(p).convert('RGBA'),ref),p.name)for p in candidates]
   iou,frame,dx,selected=max(results,key=lambda x:x[0]);frame.save(O/'Frames'/f'{ident}.png')
   sheet.paste(frame,(cc*512,rr*512));records.append({'id':ident,'iou':round(iou,3),'horizontalRegistrationHd':dx,'selected':selected})
 sheet.save(O/'kewne-hd-reduced.png')
 bg=Image.new('RGBA',sheet.size,(42,49,59,255));bg.alpha_composite(sheet)
 bg.resize((1536,1152),Image.Resampling.LANCZOS).convert('RGB').save(O/'contact.png')
 frames=[]
 for c in range(4):
  canvas=Image.new('RGBA',(384*3,384),(42,49,59,255))
  for r in range(3):canvas.alpha_composite(sheet.crop((c*512,r*512,(c+1)*512,(r+1)*512)).resize((384,384),Image.Resampling.LANCZOS),(r*384,0))
  frames.append(canvas.convert('RGB'))
 frames[0].save(O/'hover-three-views.gif',save_all=True,append_images=frames[1:],duration=160,loop=0,disposal=2)
 # Use the handoff's exact checker on the selected native subset, without
 # falsely presenting the other 28 locomotion cells as newly generated.
 base.SRC=O/'References/native-reduced.png';base.COLS=4;base.ROWS=3
 base.ROW_NAMES=['front','side','back'];base.GAIT=['hover1','hover3','hover5','hover7']
 base.check(O/'kewne-hd-reduced.png',.80,None)
 manifest=json.loads((O/'manifest.json').read_text());assert sha(P/manifest['nativeSource'])==manifest['sourceSha256']
 (O/'registration.json').write_text(json.dumps({'cells':records,'sourceUnchanged':True,'runtimeInstalled':False,'alphaClipped':False},indent=2))
 print(json.dumps(records))

if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('command',choices=['prepare','assemble']);args=ap.parse_args()
 prepare()if args.command=='prepare'else assemble()
