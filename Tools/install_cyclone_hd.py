from pathlib import Path
import json,runpy,hashlib,zipfile,sys,math
import numpy as np
from PIL import Image
p=Path('ArtExperiments/CycloneHD/FullSheet-v1');j=json.loads((p/'source-map.json').read_text());split=runpy.run_path('ArtExperiments/TrollHD/FullSheet-v1/pack.py')['split'];cells={}
for b in j['batches']:
 path=p/'raw'/b['file']
 if b['columns']==5:g=split(path)[0]
 else:
  im=Image.open(path).convert('RGBA');g={(r,c):im.crop((round(c*im.width/3),round(r*im.height/3),round((c+1)*im.width/3),round((r+1)*im.height/3)))for r in range(3)for c in range(3)}
 for k,pose in enumerate(b['poses']):cells[pose]=g[k//b['columns'],k%b['columns']]
(p/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3072));rects=[]
# Match existing Classic36–37px silhouette at64PPU, using sixfold HD size.
for i,pose in enumerate(j['used']):
 im=cells[pose].convert('RGBA');a=np.array(im);a[a[:,:,3]<16]=0;im=Image.fromarray(a);b=im.getchannel('A').point(lambda v:255 if v>=128 else 0).getbbox();im=im.crop(b)
 height=216 if pose<71 else 180;scale=min(height/im.height,340/im.width);im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
 frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,((512-im.width)//2,440-im.height));frame.save(p/'frames'/f'Cyclone_pose{pose:03d}.png');frames[pose]=frame
 pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384));l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,192));t=max(0,min(t-2,330));r=min(384,max(r+2,192));b=min(384,max(b+2,330));rects.append(dict(x=i%10*384+l,y=3072-(i//10*384+b),width=r-l,height=b-t,pivotX=(192-l)/(r-l),pivotY=(b-330)/(b-t)))
indices={pose:i for i,pose in enumerate(j['used'])};order=[4,3,2,1,0,7,6,5]
layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=[False]*8,frameRects=rects,actions=[])
for name,rows in j['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[indices[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in order]))
out=Path('Assets/AzureDreams/Resources/Reimagined/Monsters/HD');atlas.save(out/'Cyclone.png');(out/'Cyclone.json').write_text(json.dumps(layout,indent=2));atlas.save(p/'Cyclone-HD-complete.png');(p/'Cyclone-HD-complete.json').write_text(json.dumps(layout,indent=2))
sys.path.insert(0,str(Path('Tools').resolve()));import build_monster_hd_variants as v
# Native species29 warm shell indices2..15. Eye/teeth are shared colours.
a=np.asarray(atlas).astype(np.float32);rgb=a[:,:,:3]/255;hi=rgb.max(-1);lo=rgb.min(-1);delta=np.maximum(hi-lo,1e-6);r,g,b=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2];h=np.where(hi==r,((g-b)/delta)%6,np.where(hi==g,(b-r)/delta+2,(r-g)/delta+4))/6;s=(hi-lo)/np.maximum(hi,1e-6);weight=np.clip((h-.005)/.025,0,1)*np.clip((.19-h)/.04,0,1)*np.clip((s-.12)/.13,0,1);m=np.zeros_like(a);m[:,:,0]=weight*255;m[:,:,3]=a[:,:,3];mask=Image.fromarray(m.astype(np.uint8));mask.save(out/'Cyclone_VariantMask.png');pal=v.entry(29);preview=Image.new('RGBA',(1024,256),(37,41,49,255))
for c,variant in enumerate(v.VARIANTS):
 lut=v.build_lut(pal,[list(range(2,16))],variant);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(out/f'Cyclone_Lut_{variant}.png');pic=atlas.crop((0,0,384,384)).resize((256,256));ma=mask.crop((0,0,384,384)).resize((256,256));preview.alpha_composite(v.recolor(pic,ma,lut),(c*256,0))
dest=Path('Validation/CycloneHD');dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png');gif=[]
for action in layout['actions']:
 for sample in range(12):
  image=Image.new('RGB',(1152,160),(37,41,49))
  for d,seq in enumerate(action['directions']):
   time=sample/12*sum(seq['ticks']);index=seq['frames'][-1]
   for f,t in zip(seq['frames'],seq['ticks']):
    time-=t
    if time<0:index=f;break
   pic=frames[j['used'][index]].resize((144,144));image.paste(pic,(d*144,16),pic)
  gif.append(image)
gif[0].save(p/'Cyclone-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
with zipfile.ZipFile(p/'Cyclone-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for file in [*p.glob('Cyclone-*png'),*p.glob('Cyclone-*json'),*p.glob('*.gif'),p/'source-map.json',*sorted((p/'frames').glob('*.png'))]:z.write(file,str(file.relative_to(p)))
print('80poses packed,7actions8nativeviews and4palettes installed')
