"""Register imagegen gait corrections by Koh's hair anchor, preserving all eight phases.

Only technical cropping, uniform registration and packing; all redraws are made
with imagegen. Native/idle/action sprites are never changed.
"""
from pathlib import Path
import json,hashlib,shutil,argparse
import numpy as np
from PIL import Image

P=Path(__file__).resolve().parents[1];O=P/'ArtExperiments/KohHDBase/Stability-v1'

def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def anchor(im):
 a=np.array(im).astype(float);r,g,b,alpha=[a[:,:,i]for i in range(4)]
 ys,xs=np.where(alpha>128);top,bottom=ys.min(),ys.max()+1
 yy=np.arange(im.height)[:,None]
 # Measure warm hair highlights, excluding red cloth, white sleeves and skin.
 m=(alpha>128)&(r>90)&(g>35)&(r>g*1.25)&(g>b*1.25)&(g>r*.23)&(yy<top+(bottom-top)*.46)
 y,x=np.where(m)
 x0,x1=np.quantile(x,[.02,.98]);y0,y1=np.quantile(y,[.02,.98])
 return np.array([(x0+x1)/2,(y0+y1)/2,y1-y0+1]),[int(xs.min()),int(top),int(xs.max()+1),int(bottom)]

def assemble():
 original=Image.open(O/'Before/KohLocomotion.png').convert('RGBA');out=original.copy();records=[];missing=[];metrics=[]
 (O/'Frames').mkdir(exist_ok=True)
 for row in range(5):
  idle=original.crop((0,row*192,192,(row+1)*192));target,idleBox=anchor(idle)
  for gait,start,ms in [('walk',1,125),('run',9,100)]:
   path=O/'Generated'/f'{gait}-r{row}.png'
   if not path.exists():missing.append(path.name);continue
   raw=Image.open(path).convert('RGBA');frames=[];oldAnchors=[];newAnchors=[]
   alpha=np.array(raw)[:,:,3];assert alpha[0,0]==0 and float((alpha>0).mean())<.5,('Background/haze',path)
   for phase in range(8):
    cut=raw.crop((round(phase*raw.width/8),0,round((phase+1)*raw.width/8),raw.height));point,box=anchor(cut)
    scale=target[2]/point[2]
    # Hair and face identity are redrawn by imagegen; align their stable anchor,
    # not the changing boot silhouette. No nonuniform stretching or alpha clipping.
    tile=cut.crop(tuple(box));tile=tile.resize((round(tile.width*scale),round(tile.height*scale)),Image.Resampling.LANCZOS)
    dest=Image.new('RGBA',(192,192));xy=np.round(target[:2]-(point[:2]-np.array(box[:2]))*scale).astype(int)
    dest.paste(tile,tuple(xy));finalPoint,finalBox=anchor(dest)
    assert 0<=xy[0] and 0<=xy[1] and xy[0]+tile.width<=192 and xy[1]+tile.height<=192,(row,gait,phase,xy,tile.size)
    out.paste(dest,((start+phase)*192,row*192));frames.append(dest)
    dest.save(O/'Frames'/f'{gait}-r{row}-c{phase}.png')
    oldPoint,_=anchor(original.crop(((start+phase)*192,row*192,(start+phase+1)*192,(row+1)*192)))
    oldAnchors.append(oldPoint);newAnchors.append(finalPoint)
    records.append(dict(row=row,gait=gait,phase=phase,scale=round(scale,5),headAnchor=finalPoint.round(3).tolist(),bbox=finalBox))
   # One ground registration for the entire cycle, never one lift per frame:
   # changing per-frame sole clearance is precisely what makes the head tremble.
   groundShift=idleBox[3]-max(anchor(f)[1][3]for f in frames)
   for phase,frame in enumerate(frames):
    grounded=Image.new('RGBA',(192,192));grounded.paste(frame,(0,groundShift));frames[phase]=grounded
    out.paste(grounded,((start+phase)*192,row*192));grounded.save(O/'Frames'/f'{gait}-r{row}-c{phase}.png')
    rec=records[-8+phase];rec['headAnchor'][1]+=groundShift;rec['bbox'][1]+=groundShift;rec['bbox'][3]+=groundShift
   metrics.append(dict(row=row,gait=gait,cycleGroundShift=groundShift,beforeAnchorRange=np.ptp(oldAnchors,axis=0).round(3).tolist(),afterAnchorRange=np.ptp(newAnchors,axis=0).round(3).tolist()))
   gif=[]
   for f in frames:
    bg=Image.new('RGBA',(192,192),(42,49,59,255));bg.alpha_composite(f);gif.append(bg.resize((384,384),Image.Resampling.NEAREST).convert('RGB'))
   gif[0].save(O/f'{gait}-r{row}.gif',save_all=True,append_images=gif[1:],duration=ms,loop=0,disposal=2)
 if missing:print(json.dumps({'missing':missing,'registered':len(records)}));return
 for dest,src in [(5,3),(6,2),(7,1)]:
  for c in range(1,17):out.paste(out.crop((c*192,src*192,(c+1)*192,(src+1)*192)).transpose(Image.Transpose.FLIP_LEFT_RIGHT),(c*192,dest*192))
 # Original eight idle cells remain byte-identical, including mirrored idles.
 for row in range(8):assert original.crop((0,row*192,192,(row+1)*192)).tobytes()==out.crop((0,row*192,192,(row+1)*192)).tobytes()
 out.save(O/'KohLocomotion.png')
 contact=Image.new('RGBA',(9*192,10*192),(42,49,59,255))
 for row in range(5):
  for gait,start in enumerate([1,9]):
   for col,c in enumerate([0]+list(range(start,start+8))):contact.alpha_composite(out.crop((c*192,row*192,(c+1)*192,(row+1)*192)),(col*192,(row*2+gait)*192))
 contact.convert('RGB').save(O/'after-contact.png')
 for gait,start,ms in [('walk',1,125),('run',9,100)]:
  frames=[]
  for c in range(start,start+8):
   bg=Image.new('RGBA',(5*192,192),(42,49,59,255))
   for row in range(5):bg.alpha_composite(out.crop((c*192,row*192,(c+1)*192,(row+1)*192)),(row*192,0))
   frames.append(bg.convert('RGB'))
  frames[0].save(O/f'{gait}-five-views.gif',save_all=True,append_images=frames[1:],duration=ms,loop=0,disposal=2)
 report={'posesRedrawn':80,'runtimeGaitCells':128,'idleCellsPreserved':8,'missing':missing,'registration':'uniform hair-highlight anchor; no alpha clipping','cycles':metrics,'cells':records}
 (O/'registration.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items()if k!='cells'}))

def install():
 original=O/'Before/KohLocomotion.png';target=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png'
 baseline=json.loads((O/'baseline.json').read_text());assert digest(target)==baseline['KohLocomotion.png'],'Concurrent atlas edit'
 report=json.loads((O/'registration.json').read_text());assert report['posesRedrawn']==80 and not report['missing']
 shutil.copyfile(O/'KohLocomotion.png',target)
 print('Installed corrected Redesigned atlas, metadata unchanged')

def check():
 old=Image.open(O/'Before/KohLocomotion.png').convert('RGBA');new=Image.open(O/'KohLocomotion.png').convert('RGBA')
 assert old.size==new.size==(3264,1536)
 assert digest(P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png')==digest(O/'KohLocomotion.png')
 assert digest(P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.json')==json.loads((O/'baseline.json').read_text())['KohLocomotion.json']
 baseline=json.loads((P/'ArtExperiments/KohHDBase/FullSheet-v1/baseline.json').read_text())
 for path,value in baseline.items():
  if path.endswith('.meta')or 'Sprites/Characters' in path:assert digest(P/path)==value,path
 distinct=[];haze=[]
 for row in range(8):
  assert old.crop((0,row*192,192,(row+1)*192)).tobytes()==new.crop((0,row*192,192,(row+1)*192)).tobytes()
  for start in [1,9]:
   hashes=[]
   for c in range(start,start+8):
    frame=new.crop((c*192,row*192,(c+1)*192,(row+1)*192));hashes.append(hashlib.sha256(frame.tobytes()).hexdigest())
    a=np.array(frame)[:,:,3].astype(float);ratio=float(a[(a>1)&(a<64)].sum())/max(1,float(a[a>=128].sum()))
    if ratio>.025:haze.append([row,c,ratio])
   assert len(set(hashes))==8,(row,start,'Repeated poses')
   distinct.append([row,start,8])
 assert not haze,haze
 report=json.loads((O/'registration.json').read_text())
 assert all(c['afterAnchorRange'][0]<=1.6 and c['afterAnchorRange'][1]<=1.1 and c['afterAnchorRange'][2]<=2.1 for c in report['cycles'])
 result={'passed':True,'gaitCells':128,'eightDistinctPhasesPerCycle':True,'idleCellsUnchanged':8,'classicAndMetasUnchanged':True,'jsonUnchanged':True,'hazeFlags':haze,'headAnchorMaxRangeHdPixels':np.max([c['afterAnchorRange'][:2]for c in report['cycles']],axis=0).tolist(),'oldHeadAnchorMaxRangeHdPixels':np.max([c['beforeAnchorRange'][:2]for c in report['cycles']],axis=0).tolist(),'atlasSha256':digest(O/'KohLocomotion.png')}
 (O/'offline-result.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))

if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('command',choices=['assemble','install','check']);a=ap.parse_args();globals()[a.command]()
