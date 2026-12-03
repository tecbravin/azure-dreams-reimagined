"""Prepare faithful native Koh action references and assemble generated HD action sheets."""
from pathlib import Path
import argparse,json,hashlib
import numpy as np
from PIL import Image,ImageFilter,ImageDraw
import koh_hd_base as base
from pack_koh_guided_test import bbox
P=Path(__file__).resolve().parents[1];O=P/'ArtExperiments/KohActionsHD/Guided-v1'
BANKS=[
 ('attack','Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-attack.png',64,3,5,list(range(3))),
 ('dining','Assets/AzureDreams/Resources/Town/Retail/koh-dining.bytes',80,8,5,list(range(8))),
 ('lift','Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-lift.png',64,19,5,list(range(12))+[16,17,18]),
 ('sleep','Assets/AzureDreams/Resources/Tower/koh-retail-sleep.bytes',64,8,5,list(range(8))),
 ('hit','Assets/AzureDreams/Resources/Tower/koh-retail-hit.bytes',64,9,5,list(range(9))),
 ('warming','Assets/AzureDreams/Resources/Tower/koh-retail-warming.bytes',64,16,3,list(range(16))),
]
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def prepare():
 for name in ['References','Generated','Frames','Prompts','Sheets','Previews']:(O/name).mkdir(parents=True,exist_ok=True)
 records=[];unique={};jobs=[]
 for name,path,cell,cols,rows,used in BANKS:
  source=Image.open(P/path).convert('RGBA');assert source.size==(cell*cols,cell*rows),(name,source.size)
  entries=[]
  for r in range(rows):
   for c in used:
    frame=source.crop((c*cell,r*cell,(c+1)*cell,(r+1)*cell));a=np.array(frame);a[a[:,:,3]==0]=0
    key=hashlib.sha256(a.tobytes()).hexdigest();ident=f'{name}-r{r:02d}-c{c:02d}'
    canonical=unique.get(key)
    if canonical is None and a[:,:,3].any():unique[key]=ident;canonical=ident
    entries.append(dict(row=r,col=c,id=ident,canonical=canonical,nativeHash=key))
    if canonical==ident:
     size=cell*8;Image.fromarray(base.upscale(a,8,True)).save(O/'References'/f'{ident}-smooth.png');Image.fromarray(base.outline(a[:,:,3]>0,8)).save(O/'References'/f'{ident}-outline.png');frame.resize((size,size),Image.Resampling.NEAREST).save(O/'References'/f'{ident}-ref.png')
  records.append(dict(name=name,source=path,sha256=sha(P/path),cell=cell,columns=cols,rows=rows,usedColumns=used,entries=entries))
  # Small strips of up to three new native poses, one direction at a time.
  for r in range(rows):
   pending=[e for e in entries if e['row']==r and e['canonical']==e['id']]
   for start in range(0,len(pending),3):
    group=pending[start:start+3];jid=f'{name}-r{r:02d}-g{start//3:02d}';size=cell*8
    for kind in ['smooth','outline']:
     strip=Image.new('RGBA',(size*len(group),size))
     for slot,e in enumerate(group):strip.paste(Image.open(O/'References'/f"{e['id']}-{kind}.png"),(slot*size,0))
     strip.save(O/'References'/f'{jid}-{kind}.png')
    jobs.append(dict(id=jid,bank=name,row=r,cell=size,frames=[e['id']for e in group],nativeColumns=[e['col']for e in group]))
 manifest=dict(banks=records,jobs=jobs,uniqueFrames=len(unique),usedCells=sum(e['canonical']is not None for b in records for e in b['entries']),scope='normal-costume special actions; generated separately, runtime untouched')
 (O/'manifest.json').write_text(json.dumps(manifest,indent=2));print(json.dumps(dict(uniqueFrames=len(unique),usedCells=manifest['usedCells'],jobs=len(jobs))))
def metrics(ref,got):
 native=ref.width//8
 a=np.array(ref.resize((native,native),Image.Resampling.BOX))[:,:,3]>=128;b=np.array(got.resize((native,native),Image.Resampling.BOX))[:,:,3]>=128
 return round(float((a&b).sum()/max(1,(a|b).sum())),3)
def register(im,ref):
 im=im.convert('RGBA');box=bbox(im);rb=bbox(ref)
 if not box or not rb:raise ValueError('Empty frame')
 cut=im.crop(box);ratio=(rb[3]-rb[1])/cut.height;cut=cut.resize((max(1,round(cut.width*ratio)),rb[3]-rb[1]),Image.Resampling.LANCZOS)
 out=Image.new('RGBA',ref.size);out.paste(cut,(round((rb[0]+rb[2]-cut.width)/2),rb[1]));return out
def assemble(previews=False):
 m=json.loads((O/'manifest.json').read_text());ready={};missing=[];records=[]
 for ident,path in m.get('approvedLocomotionReuse',{}).items():
  final=Image.open(P/path).convert('RGBA');final.save(O/'Frames'/f'{ident}.png');ready[ident]=final
  ref=Image.open(O/'References'/f'{ident}-ref.png').convert('RGBA');records.append(dict(id=ident,iou=metrics(ref,final),clipped=False,reusedApproved=path))
 for job in m['jobs']:
  raw=O/'Generated'/f"{job['id']}.png"
  if not raw.exists():missing.append(job['id']);continue
  im=Image.open(raw).convert('RGBA');n=len(job['frames']);size=job['cell']
  for slot,ident in enumerate(job['frames']):
   if ident in ready:continue
   ref=Image.open(O/'References'/f'{ident}-ref.png').convert('RGBA');override=O/'Generated'/f'individual-{ident}.png'
   candidates=[('strip',im.crop((round(slot*im.width/n),0,round((slot+1)*im.width/n),im.height)))]
   for alternate in sorted((O/'Generated').glob(f"{job['id']}-retry*.png")):
    alt=Image.open(alternate).convert('RGBA');candidates.append((alternate.stem,alt.crop((round(slot*alt.width/n),0,round((slot+1)*alt.width/n),alt.height))))
   if override.exists():candidates.append(('individual',Image.open(override).convert('RGBA')))
   for extra in sorted((O/'Generated').glob(f'refine*-{ident}.png')):candidates.append((extra.stem,Image.open(extra).convert('RGBA')))
   # Visual review: the early generated frontal lying poses reversed head/feet.
   # Silhouette IoU alone cannot distinguish them; use the corrected orientation.
   required='refine3-' if ident in ['sleep-r00-c04','sleep-r00-c05','sleep-r00-c06'] else 'refine2-' if ident=='sleep-r00-c07' else None
   if ident in ['sleep-r00-c04','sleep-r00-c05','sleep-r00-c06','sleep-r00-c07'] and any(origin.startswith('refine4-')for origin,_ in candidates):required='refine4-'
   # A near-perfect silhouette score retained rectangular source-pixel hair cuts.
   # The visual correction takes precedence over the numerical overlap score.
   if ident=='lift-r00-c04' and any(origin.startswith('refine6-')for origin,_ in candidates):required='refine6-'
   if required and any(origin.startswith(required)for origin,_ in candidates):candidates=[x for x in candidates if x[0].startswith(required)]
   results=[];mask=np.array(ref.getchannel('A').point(lambda v:255 if v else 0).filter(ImageFilter.MaxFilter(17)))>0
   for origin,cut in candidates:
    aligned=register(cut,ref)
    # Subpixel horizontal registration (at most half a source pixel); never warp
    # the anatomy or shift the native feet baseline vertically.
    for dx in [0,-1,1,-2,2,-3,3,-4,4]:
     got=Image.new('RGBA',ref.size);got.paste(aligned,(dx,0));before=metrics(ref,got);arr=np.array(got);arr[:,:,3]*=mask;clip=Image.fromarray(arr)
     after=metrics(ref,clip);loss=1-float(np.array(clip.getchannel('A'),dtype=float).sum())/max(1,float(np.array(got.getchannel('A'),dtype=float).sum()));useClip=before<.80 and after>before and loss<=.015;final=clip if useClip else got
     results.append((metrics(ref,final),origin,useClip,dx,loss if useClip else 0.,final))
   score,origin,useClip,dx,loss,final=max(results,key=lambda x:x[0])
   final.save(O/'Frames'/f'{ident}.png');ready[ident]=final;records.append(dict(id=ident,iou=score,clipped=useClip,clippedAlphaFraction=round(loss,4),selected=origin,horizontalRegistrationHd=dx))
 for bank in m['banks']:
  size=bank['cell']*8;sheet=Image.new('RGBA',(size*bank['columns'],size*bank['rows']));complete=True
  for e in bank['entries']:
   if e['canonical'] is None:continue
   if e['canonical']not in ready:complete=False;continue
   frame=ready[e['canonical']];sheet.paste(frame,(e['col']*size,e['row']*size))
  sheet.save(O/'Sheets'/f"koh-{bank['name']}-hd.png")
  sheet.resize((bank['columns']*bank['cell']*3,bank['rows']*bank['cell']*3),Image.Resampling.LANCZOS).save(O/'Sheets'/f"koh-{bank['name']}-hd-3x.png")
  preview=Image.new('RGBA',sheet.size,(42,49,59,255));preview.alpha_composite(sheet);preview.resize((min(2400,sheet.width),round(sheet.height*min(2400,sheet.width)/sheet.width)),Image.Resampling.LANCZOS).convert('RGB').save(O/'Previews'/f"{bank['name']}-contact.png")
  if complete and previews:write_gifs(bank,sheet)
 report=dict(readyUnique=len(ready),expectedUnique=m['uniqueFrames'],missingJobs=missing,failed=[r for r in records if r['iou']<.80],cells=records)
 (O/'validation.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items()if k!='cells'}))
def write_gifs(bank,sheet):
 size=bank['cell']*8;name=bank['name']
 sequences={'attack':[('attack',[0,1,2],[100]*3)],'dining':[('seated',[0],[1000]),('eating',list(range(2,8)),[100]*6)],'lift':[('lift',list(range(7)),[90]*7),('carry-walk',list(range(7,12)),[100]*5),('push',[16,17,18],[120]*3)],'sleep':[('collapse',list(range(8)),[67,67,133,200,67,67,67,1400])],'hit':[('hit',list(range(9)),[80]*9)]}
 if name=='warming':
  timing=json.loads((P/'Assets/AzureDreams/Resources/Tower/koh-retail-warming-timings.json').read_text())
  for row,phase in enumerate(['sit','warm','stand']):
   cells=[]
   for c in range(len(timing[phase])):
    frame=sheet.crop((c*size,row*size,(c+1)*size,(row+1)*size));bg=Image.new('RGBA',frame.size,(42,49,59,255));bg.alpha_composite(frame);cells.append(bg.resize((384,384),Image.Resampling.LANCZOS).convert('RGB'))
   cells[0].save(O/'Previews'/f'warming-{phase}.gif',save_all=True,append_images=cells[1:],duration=[max(20,round(t*1000/60))for t in timing[phase]],loop=0,disposal=2)
  return
 for label,cols,durations in sequences[name]:
  cells=[]
  for c in cols:
   canvas=Image.new('RGBA',(384*5,384),(42,49,59,255))
   for row in range(5):canvas.alpha_composite(sheet.crop((c*size,row*size,(c+1)*size,(row+1)*size)).resize((384,384),Image.Resampling.LANCZOS),(row*384,0))
   cells.append(canvas.convert('RGB'))
  cells[0].save(O/'Previews'/f'{label}-five-views.gif',save_all=True,append_images=cells[1:],duration=durations,loop=0,disposal=2)
if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('command',choices=['prepare','assemble']);ap.add_argument('--previews',action='store_true');args=ap.parse_args();assemble(args.previews)if args.command=='assemble'else prepare()
