"""Technical resampling/registration of existing Kewne art; no anatomy is painted."""
import json,runpy,hashlib
from pathlib import Path
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1]
OLD=P/'ArtExperiments/KewneSpriteHD/FullSheet-v1'
OUT=P/'ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned'

def direction(p):
 return p//8 if p<40 else (p-40)//5 if p<65 else (p-65)//5 if p<207 else (p-207)//2 if p<217 else (p-217)//4

def head_bounds(im):
 a=np.asarray(im);rgb=a[:,:,:3].astype(float)
 mask=(a[:,:,3]>127)&(rgb[:,:,2]>rgb[:,:,0]*1.35)&(rgb[:,:,2]>rgb[:,:,1]*1.1)
 ys,xs=np.where(mask);top=int(ys.min());counts=mask.sum(1)
 peak=top+int(np.argmax(counts[top:top+65]));end=peak+1
 while end<min(im.height,top+110):
  if end>peak+5 and counts[end:end+3].max()<counts[peak]*.5:break
  end+=1
 mask[end:]=False;seen=np.zeros(mask.shape,bool);best=[]
 for yy,xx in zip(*np.where(mask)):
  if seen[yy,xx]:continue
  queue=[(int(yy),int(xx))];seen[yy,xx]=True;group=[]
  while queue:
   y,x=queue.pop();group.append((y,x))
   for dy,dx in [(1,0),(-1,0),(0,1),(0,-1)]:
    ny,nx=y+dy,x+dx
    if 0<=ny<im.height and 0<=nx<im.width and mask[ny,nx]and not seen[ny,nx]:seen[ny,nx]=True;queue.append((ny,nx))
  if len(group)>len(best):best=group
 yy,xx=zip(*best);return(min(xx),min(yy),max(xx)+1,max(yy)+1)

def main():
 OUT.mkdir(exist_ok=True);frames_dir=OUT/'frames';frames_dir.mkdir(exist_ok=True)
 source=json.loads((OLD/'source-map.json').read_text());images={};metrics={};heads={};feet={};hashes={}
 # The last rear-facing cels had front/side art. Keep the matching rear wing cycle.
 aliases={36:32,37:33,38:34,39:33}
 for p in source['used']:
  file=OLD/'frames'/f'Kewne_pose{aliases.get(p,p):03d}.png';hashes[str(file)]=hashlib.sha256(file.read_bytes()).hexdigest()
  im=Image.open(file).convert('RGBA');h=head_bounds(im);heads[p]=h;images[p]=im
  metrics[p]=((h[2]-h[0])*(h[3]-h[1]))**.5
  a=np.asarray(im);rgb=a[:,:,:3].astype(float)
  orange=(a[:,:,3]>127)&(rgb[:,:,0]>rgb[:,:,1]*1.12)&(rgb[:,:,1]>rgb[:,:,2]*1.4)
  yy,xx=np.where(orange);feet[p]=int(yy.max())+1
 # Use neutral locomotion as size reference, not foreshortened attack/sleep heads.
 targets={d:min(metrics[p]for p in images if p<40 and direction(p)==d)for d in range(5)}
 frames={};report=[]
 for p,im in images.items():
  h=heads[p];scale=min(1.,targets[direction(p)]/metrics[p]);assert scale<=1.000001
  # Resample uniformly about a shared head centre/foot contact; wing and tail motion remain free.
  cx=(h[0]+h[2])/2;foot=feet[p]
  affine=(1/scale,0,cx-256/scale,0,1/scale,foot-440/scale)
  frame=im.transform((512,512),Image.Transform.AFFINE,affine,Image.Resampling.BICUBIC)
  bounds=frame.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
  assert bounds and min(bounds[:2])>2 and max(bounds[2:])<510,(p,bounds)
  frame.save(frames_dir/f'Kewne_pose{p:03d}.png');frames[p]=frame
  ar=np.asarray(frame);rgb=ar[:,:,:3].astype(float);orange=(ar[:,:,3]>127)&(rgb[:,:,0]>rgb[:,:,1]*1.12)&(rgb[:,:,1]>rgb[:,:,2]*1.4)
  yy,xx=np.where(orange);dy=440-(int(yy.max())+1)
  if dy:
   shifted=Image.new('RGBA',(512,512));shifted.alpha_composite(frame,(0,dy));frame=shifted
   frame.save(frames_dir/f'Kewne_pose{p:03d}.png');frames[p]=frame
   bounds=frame.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
  assert bounds and min(bounds[:2])>2 and max(bounds[2:])<510,(p,bounds)
  footY=int(yy.max())+1+dy
  assert footY==440,(p,'feet')
  report.append(dict(pose=p,sourcePose=aliases.get(p,p),scale=scale,sourceHead=h,targetHeadMetric=targets[direction(p)],registeredHeadCenterX=256,footY=footY,bounds=bounds))
 (OUT/'source-map.json').write_text(json.dumps(source,indent=2))
 (OUT/'alignment.json').write_text(json.dumps(dict(poses=report,targets=targets,sourceHashes=hashes,uniformScaleOnly=True,noUpscaling=True,rearCuration=aliases),indent=2))
 # Reuse the established action/mirror/tick exporter with the corrected cels.
 env=runpy.run_path(str(OLD/'pack.py'));env.update(ROOT=OUT,ANCHOR=(256,440),frames=frames,frames_dir=frames_dir,source_map=source,report=report)
 text=(OLD/'pack.py').read_text();tail=text[text.index('    # Pack all runtime states.'):text.index("if __name__ == '__main__':")]
 tail=tail.replace('image.crop((64, 16, 448, 400))','image.crop((64, 96, 448, 480))')
 exec('def export_corrected():\n'+tail,env);env['export_corrected']()
 for path,sha in hashes.items():assert hashlib.sha256(Path(path).read_bytes()).hexdigest()==sha
 print('100poses: smaller per-view body scale, head centre256 and foot440; source art preserved.')

if __name__=='__main__':main()
