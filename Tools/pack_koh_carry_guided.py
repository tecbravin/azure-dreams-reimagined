"""Register full-body ImageGen repaints to the Classic Koh carry guides; no partial-body reflections."""
from pathlib import Path
import sys,json,hashlib,shutil
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'.agent-python'))
import numpy as np
from PIL import Image,ImageFilter
from scipy import ndimage
P=Path(__file__).resolve().parents[1]; O=P/'ArtExperiments/KohCarryHDBase/Guided-v1'

def clean(im):
 a=np.array(im.convert('RGBA'));lab,n=ndimage.label(a[:,:,3]>80);sizes=np.bincount(lab.ravel());sizes[0]=0
 if n:
  keep=sizes[lab]>=max(12,sizes.max()*.001); keep=ndimage.binary_dilation(keep,iterations=2);a[:,:,3]*=keep
 a[a[:,:,3]<8]=0
 return Image.fromarray(a)
def bbox(im):return im.getchannel('A').point(lambda a:255 if a>=100 else 0).getbbox()
def score(ref,im):
 a=np.array(ref.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128;b=np.array(im.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128
 return float((a&b).sum()/max(1,(a|b).sum()))
def assemble(install=False):
 m=json.loads((O/'manifest.json').read_text());ready={};reports=[];missing=[]
 for j in m['jobs']:
  file=O/'generated'/f"{j['id']}.png"
  preferred=O/'generated'/f"{j['id']}_retry2.png"
  if preferred.exists():file=preferred
  if j['id']=='r02_g03' and (O/'generated/r02_g03_retry.png').exists():file=O/'generated/r02_g03_retry.png'
  if not file.exists():missing.append(j['id']);continue
  sheet=Image.open(file).convert('RGBA')
  for slot,ident in enumerate(j['frames']):
   im=clean(sheet.crop((round(slot*sheet.width/3),0,round((slot+1)*sheet.width/3),sheet.height)))
   override=O/'generated'/f'{ident}.png'
   if override.exists():im=clean(Image.open(override))
   ref=Image.open(O/'frames'/f'{ident}_reference.png').convert('RGBA');rb=bbox(ref);gb=bbox(im)
   if not gb:raise ValueError(ident)
   cut=im.crop(gb);best=None
   for factor in [.96,.98,1,1.02,1.04]:
    scale=(rb[3]-rb[1])/cut.height*factor
    resized=cut.resize((round(cut.width*scale),round(cut.height*scale)),Image.Resampling.LANCZOS)
    for dx in range(-8,9,4):
     canvas=Image.new('RGBA',(512,512));canvas.paste(resized,(round((rb[0]+rb[2]-resized.width)/2)+dx,rb[3]-resized.height))
     s=score(ref,canvas)
     if best is None or s>best[0]:best=(s,canvas)
   s,canvas=best;canvas.save(O/'repainted'/f'{ident}.png');ready[ident]=canvas
   reports.append(dict(id=ident,iou=round(s,4),bbox=list(bbox(canvas)),referenceBbox=list(rb)))
 # Columns 12..14 originate in a lower-body reflection, not retail animation.
 # Never use their repaints: the pelvis/boot direction is inconsistent with the torso.
 # Repeat the complete, correctly facing 8..10 poses in every view instead.
 aliases={f'r{row:02d}_c{dst:02d}':f'r{row:02d}_c{src:02d}'
          for row in range(5) for dst,src in [(12,8),(13,9)]}
 for dst,src in aliases.items():
  ready[dst]=ready[src].copy()
  ready[dst].save(O/'repainted'/f'{dst}.png')
 for rec in reports:
  if rec['id'] in aliases:
   ident=rec['id']; rec['iou']=round(score(Image.open(O/'frames'/f'{ident}_reference.png').convert('RGBA'),ready[ident]),4)
   rec['bbox']=list(bbox(ready[ident]))
   rec['fullPoseAlias']=aliases[ident]+'; full cel, no partial-body mirroring'
 full=Image.new('RGBA',(19*512,5*512))
 for e in m['entries']:
  if e['canonical']in ready:full.paste(ready[e['canonical']],(e['column']*512,e['row']*512))
 full.save(O/'sheets'/'koh-lift-hd-x8.png')
 compact=full.resize((3648,960),Image.Resampling.LANCZOS);compact.save(O/'sheets'/'lift.png')
 contact=Image.new('RGBA',full.size,(42,49,59,255));contact.alpha_composite(full);contact.resize((2850,750),Image.Resampling.LANCZOS).convert('RGB').save(O/'sheets'/'contact.png')
 cycle=[7,8,9,10,11,12,13,14];images=[]
 for phase in cycle:
  preview=Image.new('RGBA',(512*8,512),(42,49,59,255))
  for i,row in enumerate([0,1,2,3,4,3,2,1]):
   cel=full.crop((phase*512,row*512,(phase+1)*512,(row+1)*512))
   if i>=5:cel=cel.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
   preview.alpha_composite(cel,(i*512,0))
  images.append(preview.resize((2048,256),Image.Resampling.LANCZOS).convert('RGB'))
 images[0].save(O/'sheets'/'carry-eight-directions.gif',save_all=True,append_images=images[1:],duration=[67,133,200,133,67,133,200,133],loop=0,disposal=2)
 report=dict(ready=len(ready),expected=m['unique'],missing=missing,minIoU=min([r['iou']for r in reports],default=0),low=[r for r in reports if r['iou']<.8],records=reports,sourceUnchanged=hashlib.sha256((P/m['source']).read_bytes()).hexdigest()==m['sourceSha256'])
 (O/'conformance.json').write_text(json.dumps(report,indent=2))
 print(json.dumps({k:v for k,v in report.items()if k not in ['records','low']}));print('Low silhouettes:',[(r['id'],r['iou'])for r in report['low']])
 if install:
  assert not missing and report['sourceUnchanged']
  dst=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohActionsHD/lift.png'
  if not (O/'before-runtime.png').exists():shutil.copyfile(dst,O/'before-runtime.png')
  shutil.copyfile(O/'sheets'/'lift.png',dst)
  # Later grounded walk revision owns carry columns7..14; do not restore the
  # rejected repeated-leg workaround when rebuilding the earlier lift/push art.
  if (P/'ArtExperiments/KohCarryHDBase/OppositeStride-v3/row4-four.png').exists():
   from install_koh_carry_opposite_stride import build
   build(install=True)
if __name__=='__main__':assemble('--install'in sys.argv)
