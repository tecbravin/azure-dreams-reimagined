"""Technically register imagegen weapon grids to the unchanged retail hand cells.

No artwork is drawn here. Uniform scaling, alpha-bound registration, exact alias
reuse and atlas packing preserve the original equipment pivots and hand metadata.
"""
from pathlib import Path
import argparse,hashlib,json,shutil
from PIL import Image,ImageDraw
import numpy as np

P=Path(__file__).resolve().parents[1]
O=P/'ArtExperiments/KohWeaponsHD/Guided-v1'
D=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohWeaponsHD'
# Mirrors the archived equipment keys in AssetMode. Keep a separate PNG whenever
# newly generated art for an alias differs from its canonical atlas.
EQUIPMENT_ALIASES = {
    'Sword12': 'Sword11',
    'WandMotion06': 'WandMotion03',
    'WandStatic06': 'WandStatic03',
}


def install_atlas(name):
    source = O / 'Packed' / f'{name}.png'
    target = D / source.name
    canonical_name = EQUIPMENT_ALIASES.get(name)
    if canonical_name and not target.exists():
        canonical = D / f'{canonical_name}.png'
        if canonical.is_file() and source.read_bytes() == canonical.read_bytes():
            return
    shutil.copy2(source, target)

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def bbox(im,threshold=64):
 a=np.array(im)[:,:,3];y,x=np.where(a>threshold)
 if not len(x):raise ValueError('Empty generated weapon cell')
 return (int(x.min()),int(y.min()),int(x.max()+1),int(y.max()+1))

def register(generated,native):
 nb=bbox(native)
 # A grid may include a few edge pixels from the neighbouring cel. Locate the
 # intended connected opaque object, then CROP its rectangle (never repaint or
 # erase pixels). Preserve two pixels around it for antialiasing.
 a=np.array(generated)[:,:,3]>128;pending=set(map(tuple,np.argwhere(a)));components=[]
 while pending:
  start=pending.pop();stack=[start];points=[start]
  while stack:
   y,x=stack.pop()
   for dy,dx in ((-1,0),(1,0),(0,-1),(0,1)):
    q=(y+dy,x+dx)
    if q in pending:pending.remove(q);stack.append(q);points.append(q)
  if len(points)>=4:
   ys,xs=zip(*points);components.append((len(points),(min(xs),min(ys),max(xs)+1,max(ys)+1)))
 if not components:raise ValueError('Generated weapon lacks opaque artwork')
 target=((nb[0]+nb[2])/(2*native.width),(nb[1]+nb[3])/(2*native.height))
 def merit(record):
  count,b=record;cx=(b[0]+b[2])/(2*generated.width);cy=(b[1]+b[3])/(2*generated.height)
  return count/(1+30*((cx-target[0])**2+(cy-target[1])**2))
 _,gb=max(components,key=merit);gb=tuple(map(int,(max(0,gb[0]-2),max(0,gb[1]-2),min(generated.width,gb[2]+2),min(generated.height,gb[3]+2))));cut=generated.crop(gb)
 # Long-axis length is stable even for an end-on sword or horizontal wand.
 axis=0 if nb[2]-nb[0]>=nb[3]-nb[1]else 1
 factor=((nb[2]-nb[0])*4/cut.width)if axis==0 else((nb[3]-nb[1])*4/cut.height)
 cut=cut.resize((max(1,round(cut.width*factor)),max(1,round(cut.height*factor))),Image.Resampling.LANCZOS)
 result=Image.new('RGBA',(native.width*4,native.height*4))
 x=round((nb[0]+nb[2])*2-cut.width/2);y=round((nb[1]+nb[3])*2-cut.height/2)
 result.paste(cut,(x,y))
 a=np.array(native)[:,:,3]>128;b=np.array(result.resize(native.size,Image.Resampling.BOX))[:,:,3]>128
 return result,dict(iou=round(float((a&b).sum()/max(1,(a|b).sum())),3),nativeBox=nb,generatedBox=gb,placement=[x,y],uniformScale=factor)

def main(install=False,partial=False):
 m=json.loads((O/'manifest.json').read_text());batches=json.loads((O/'batches.json').read_text());byid={e['id']:e for e in m['entries']}
 for s in m['sources']:assert sha(P/s['path'])==s['sha256'],'Native source changed'
 natives={name:Image.open(P/'Assets/AzureDreams/Resources/Tower'/f'{name}.png').convert('RGBA')for name in ['KohEquipment','KohWandEquipment']}
 frames={};records=[];missing=[]
 (O/'Frames').mkdir(exist_ok=True);(O/'Packed').mkdir(exist_ok=True)
 for batch in batches:
  path=O/'Generated'/f"{batch['id']}.png"
  if not path.exists():missing.append(batch['id']);continue
  im=Image.open(path).convert('RGBA');cols,rows=batch['cols'],batch['rows']
  for i,ident in enumerate(batch['entries']):
   e=byid[ident];n=e['nativeCell'];native=natives[e['bank']].crop((e['col']*n,e['row']*n,(e['col']+1)*n,(e['row']+1)*n))
   cut=im.crop((round(i%cols*im.width/cols),round(i//cols*im.height/rows),round((i%cols+1)*im.width/cols),round((i//cols+1)*im.height/rows)))
   override=O/'Generated'/f'{ident}-override.png'
   if override.exists():cut=Image.open(override).convert('RGBA')
   frame,stats=register(cut,native);frame.save(O/'Frames'/f'{ident}.png');frames[ident]=frame;records.append(dict(id=ident,batch=batch['id'],override=override.exists(),**stats))
 if missing and not partial:raise RuntimeError('Missing batches: '+','.join(missing))
 banks={};counts={}
 for e in m['entries']:
  if e['canonical']not in frames:continue
  motion=e['bank']=='KohWandEquipment';kind=e.get('kind','wand')
  name=f"WandMotion{e['subtype']:02d}"if motion else f"{'Sword'if kind=='sword'else 'WandStatic'}{e['subtype']:02d}"
  cell=128 if motion else 256;size=(2560,640)if motion else(1280,256)
  sheet=banks.setdefault(name,Image.new('RGBA',size));frame=frames[e['canonical']]
  # Some animated wand cells are exact static aliases with a different canvas.
  if frame.size!=(cell,cell):
   n=e['nativeCell'];native=natives[e['bank']].crop((e['col']*n,e['row']*n,(e['col']+1)*n,(e['row']+1)*n));frame,_=register(frame,native)
  sheet.paste(frame,((e['pose']if motion else e['view'])*cell,(e['view']*cell)if motion else 0));counts[name]=counts.get(name,0)+1
 for name in sorted(banks):
  sheet=banks[name]
  expected=100 if name.startswith('WandMotion')else 5
  if counts[name]!=expected:continue
  sheet.save(O/'Packed'/f'{name}.png')
  if install:
   D.mkdir(parents=True,exist_ok=True)
   install_atlas(name)
 # Contact images show every canonical cell at readable magnification.
 for page in range((len(records)+79)//80):
  subset=records[page*80:(page+1)*80];bg=Image.new('RGBA',(8*160,10*176),(37,45,56,255));draw=ImageDraw.Draw(bg)
  for i,r in enumerate(subset):
   f=frames[r['id']];b=bbox(f,16);f=f.crop(b);f.thumbnail((140,140),Image.Resampling.LANCZOS);x=i%8*160;y=i//8*176;bg.alpha_composite(f,(x+(160-f.width)//2,y+(144-f.height)//2));draw.text((x+2,y+146),r['id'].replace('KohEquipment','E').replace('KohWandEquipment','W'),fill='white');draw.text((x+2,y+159),str(r['iou']),fill='white')
  bg.save(O/f'contact-{page}.png')
 report=dict(generatedCanonical=len(frames),requiredCanonical=391,missingBatches=missing,complete=not missing,installed=install and not missing,banks={k:counts[k]for k in sorted(banks)},records=records,nativeSourcesUnchanged=True,handMetadataUnchanged=True,scale=4)
 (O/'packing-result.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items()if k not in ['records','banks']}))

if __name__=='__main__':
 a=argparse.ArgumentParser();a.add_argument('--install',action='store_true');a.add_argument('--partial',action='store_true');args=a.parse_args();main(args.install,args.partial)
