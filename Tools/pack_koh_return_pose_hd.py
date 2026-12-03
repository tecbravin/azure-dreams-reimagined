"""Pack native-guided ImageGen return pose cels; no creative drawing here."""
from pathlib import Path
import sys,json,shutil,re,uuid
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
from build_koh_action_hd import register,metrics
P=Path(__file__).resolve().parents[1];D=P/'ArtExperiments/KohReturnPoseHD/Guided-v1';native=Image.open(D/'native.png').convert('RGBA');jobs=json.loads((D/'jobs.json').read_text())['jobs'];sheet=Image.new('RGBA',(6*512,5*512));reports=[]
for job in jobs:
 a=np.array(Image.open(D/'Generated'/(job['id']+'.png')).convert('RGBA'))
 for slot,col in enumerate(job['columns']):
  c=a[:,round(slot*a.shape[1]/3):round((slot+1)*a.shape[1]/3)].copy();v=c[:,:,3]>=48
  if not v.any():raise ValueError(job['id'])
  y=int(v.sum(axis=1).argmax());xs=np.flatnonzero(v[y]);seed=(int(xs[len(xs)//2]),y);m=Image.fromarray(np.uint8(v)*255).copy();ImageDraw.floodfill(m,seed,128);m=Image.fromarray(np.uint8(np.array(m)==128)*255).filter(ImageFilter.MaxFilter(7));c[np.array(m)==0]=0;c[c[:,:,3]<16]=0
  row=job['row'];ref=native.crop((col*64,row*64,(col+1)*64,(row+1)*64)).resize((512,512),Image.Resampling.NEAREST);got=register(Image.fromarray(c),ref);sheet.paste(got,(col*512,row*512));reports.append(dict(row=row,col=col,iou=metrics(ref,got)))
sheet.save(D/'master.png');small=sheet.resize((1152,960),Image.Resampling.LANCZOS);small.save(D/'compact.png');out=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohActionsHD/return.png';small.save(out)
meta=Path(str(out)+'.meta')
if not meta.exists():
 t=Path(str(out.with_name('attack.png'))+'.meta').read_text();t=re.sub(r'guid: [0-9a-f]+','guid: '+uuid.uuid4().hex,t,count=1);meta.write_text(t)
bg=Image.new('RGBA',small.size,(42,49,59,255));bg.alpha_composite(small);bg.save(D/'contact.png');(D/'validation.json').write_text(json.dumps(dict(frames=len(reports),cells=reports),indent=2));print('installed',len(reports),'frames')
