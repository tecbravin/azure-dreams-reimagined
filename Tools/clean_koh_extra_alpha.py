"""Technical matte cleanup of imagegen strips; preserve raw PNGs before packing."""
from pathlib import Path
import json,shutil
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
for kit in ['KohExtraSheetsHD','KohBagBikeHD']:
 p=Path('ArtExperiments')/kit/'Guided-v1';raw=p/'GeneratedRaw';raw.mkdir(exist_ok=True)
 for job in json.loads((p/'manifest.json').read_text(encoding='utf-8-sig'))['jobs']:
  f=p/'Generated'/(job['id']+'.png')
  if not f.exists():continue
  original=raw/f.name
  if not original.exists():shutil.copy2(f,original)
  a=np.array(Image.open(original).convert('RGBA'));n=len(job['frames'])
  for slot in range(n):
   x0=round(slot*a.shape[1]/n);x1=round((slot+1)*a.shape[1]/n);c=a[:,x0:x1];visible=c[:,:,3]>=48
   if not visible.any():raise ValueError('No solid character '+job['id'])
   row=int(visible.sum(axis=1).argmax());xs=np.flatnonzero(visible[row]);seed=(int(xs[len(xs)//2]),row)
   m=Image.fromarray(np.uint8(visible)*255).copy();ImageDraw.floodfill(m,seed,128);m=Image.fromarray(np.uint8(np.array(m)==128)*255).filter(ImageFilter.MaxFilter(7));mask=np.array(m)>0
   c[~mask]=0;c[c[:,:,3]<16]=0
  Image.fromarray(a).save(f)
 print(kit,'cleaned')
