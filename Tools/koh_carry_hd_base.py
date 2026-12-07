"""Build Koh carrying silhouette guides from Classic, reusing KohHDBase's Scale2x and part classifier."""
from pathlib import Path
import sys,json,hashlib,shutil
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'.agent-python'))
import numpy as np
from PIL import Image,ImageDraw
import koh_hd_base as base
import koh_hd_parts as parts
P=Path(__file__).resolve().parents[1]; O=P/'ArtExperiments/KohCarryHDBase/Guided-v1'
SRC=P/'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-lift.png'
CELL=64; S=512; COLS=19; ROWS=5

def prepare():
 base.SRC=SRC; base.OUT=O; base.COLS=COLS; base.ROWS=ROWS
 base.GAIT=[f'lift{i}'for i in range(6)]+['held']+[f'carry{i}'for i in range(8)]+['unused']+[f'push{i}'for i in range(3)]
 base.guides(8); parts.build(8)
 for folder in ['frames','parts','strips','generated','repainted','sheets','prompts']:(O/folder).mkdir(parents=True,exist_ok=True)
 src=Image.open(SRC).convert('RGBA');a=np.array(src);a[a[:,:,3]==0]=0
 sheets={k:Image.new('RGBA',(COLS*S,ROWS*S),(255,255,255,255)if k=='outline'else(0,0,0,0))for k in ['reference','smooth','outline','mask','parts']}
 entries=[]; unique={};jobs=[]
 for r in range(ROWS):
  pending=[]
  for c in range(COLS):
   ar=a[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL];mask=ar[:,:,3]>0
   if not mask.any():continue
   key=hashlib.sha256(ar.tobytes()).hexdigest();ident=f'r{r:02d}_c{c:02d}';canonical=unique.setdefault(key,ident)
   y,x=np.where(mask);top=int(y.min());bottom=int(y.max()+1)
   index=np.zeros((CELL,CELL),np.uint8)
   for yy,xx in zip(y,x):index[yy,xx]=parts.classify(tuple(int(v)for v in ar[yy,xx,:3]),(yy-top)/max(1,bottom-top),int(yy-top),r)
   lut=np.array([p[2]for p in parts.PARTS],np.uint8);rgba=np.dstack([lut[index],np.where(mask,255,0).astype(np.uint8)])
   images={'reference':Image.fromarray(base.upscale(ar,8,False)),'smooth':Image.fromarray(base.upscale(ar,8,True)),'outline':Image.fromarray(base.outline(mask,8)),'mask':Image.fromarray(np.repeat(np.repeat((mask*255).astype(np.uint8),8,0),8,1)),'parts':Image.fromarray(base.upscale(rgba,8,False))}
   for kind,im in images.items():
    im.save(O/'frames'/f'{ident}_{kind}.png');sheets[kind].paste(im,(c*S,r*S))
   entries.append(dict(row=r,column=c,id=ident,canonical=canonical,bbox=[int(x.min()),top,int(x.max()+1),bottom],source='derived second-stride Classic cel; not a ROM extraction'if 12<=c<=14 else 'Classic extracted pose',sha256=key))
   if canonical==ident:pending.append(ident)
  for start in range(0,len(pending),3):
   group=pending[start:start+3];jid=f'r{r:02d}_g{start//3:02d}'
   for kind in ['smooth','outline','parts']:
    strip=Image.new('RGBA',(S*len(group),S),(255,255,255,255)if kind=='outline'else(0,0,0,0))
    for i,ident in enumerate(group):strip.paste(Image.open(O/'frames'/f'{ident}_{kind}.png'),(i*S,0))
    strip.save(O/'strips'/f'{jid}_{kind}.png')
   jobs.append(dict(id=jid,frames=group,row=r))
 for kind,im in sheets.items():im.save(O/f'{kind}-sheet-x8.png')
 m=dict(source=str(SRC.relative_to(P)),sourceSha256=hashlib.sha256(SRC.read_bytes()).hexdigest(),columns=COLS,rows=ROWS,nativeCell=CELL,guideScale=8,partsLegend=parts.PARTS,entries=entries,jobs=jobs,unique=len(unique))
 (O/'manifest.json').write_text(json.dumps(m,indent=2),encoding='utf-8')
 print(json.dumps(dict(unique=len(unique),used=len(entries),jobs=len(jobs))))
if __name__=='__main__':prepare()
