"""Pack generated resident art; retain native frame IDs, timing and ground anchors."""
from pathlib import Path
import json, hashlib
import numpy as np
from PIL import Image, ImageOps
from install_patty_hd import split
P=Path(__file__).resolve().parents[1]
N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
G=Path('C:/Users/tecbr/.codex/generated_images/01a2102a-0dfd-7073-9df7-64ed1fe0fa90')
CONFIG=[('Fur','far',5,'exec-2e24757a-8c6f-4246-8e2b-3ad52e7e3560.png'),('Cherrl','cheril',7,'exec-153f4349-e188-4cc7-9b67-b07bd5ee21b4.png'),('Mia','mia',6,'exec-83621743-809b-419b-8e25-15ef8f862eef.png'),('Ghosh','gosh',8,'exec-d4bc8648-0b11-41b1-8c8e-d253253b67e9.png')]

def install(name,bank,rows,source,scale=6,width_scale=1,height_scale=1,normalize_heads=True,anchor_y_offset=0):
 if name=='Ghosh' and (P/'ArtExperiments/GhoshHD/CrispSprites-v2/Ghosh-HD-crisp.json').exists():
  from install_ghosh_crisp_hd import install as install_ghosh
  install_ghosh()
  return
 if name=='Mia' and (P/'ArtExperiments/MiaHD/StableAnimation-v2/Mia-HD-stable.json').exists():
  from install_mia_stable_hd import install as install_mia
  install_mia()
  return
 r=P/f'ArtExperiments/{name}HD/FullSheet-v1';(r/'raw').mkdir(exist_ok=True);(r/'frames').mkdir(exist_ok=True)
 a=np.array(Image.open(G/source).convert('RGBA'));a[a[:,:,3]<32]=0;Image.fromarray(a).save(r/'raw/sheet.png')
 count=json.loads((N/f'{bank}.json').read_text())['frameCount']
 grid,report=split(r/'raw/sheet.png',rows,6,count)
 native=Image.open(N/f'{bank}.png').convert('RGBA');manifest=json.loads((N/f'{bank}.json').read_text());count=manifest['frameCount'];s=manifest['cellSize'];cols=manifest['columns'];directions=len(manifest['clips'][0]['directions'])
 def bounds(f):return native.crop((f%cols*s,f//cols*s,f%cols*s+s,f//cols*s+s)).getbbox()
 # Native tables determine each frame's view, including Ghosh's diagonal views.
 facings={}
 for clip in manifest['clips']:
  for d,seq in enumerate(clip['directions']):
   for f in seq['frames']:facings.setdefault(f,d)
 neutral={d:seq['frames'][0] for d,seq in enumerate(manifest['clips'][0]['directions'])}
 def head(im):
  a=np.asarray(im);yy,xx=np.where(a[:max(1,int(im.height*.35)),:,3]>=128)
  return xx.max()-xx.min()+1
 atlas=Image.new('RGBA',(3456,((count+7)//8)*432));packed={};alignment=[]
 for f in range(count):
  d=facings.get(f,0);nf=neutral[d];ref=grid[nf//6,nf%6];im=grid[f//6,f%6];old=bounds(nf);b=bounds(f)
  ratio=head(ref)/head(im) if normalize_heads else 1;w=round(im.width*(old[2]-old[0])*scale/ref.width*ratio*width_scale);h=round(im.height*(old[3]-old[1])*scale/ref.height*ratio*height_scale)
  fit=min(1,(b[3]*scale+20)/h,400/w);w,h=round(w*fit),round(h*fit)
  im=im.resize((w,h),Image.Resampling.LANCZOS);x=round((b[0]+b[2])*scale/2+24-w/2);y=round(b[3]*scale+24-h+anchor_y_offset)
  assert min(x,y)>=0 and x+w<=432 and y+h<=432,(name,f,x,y,w,h)
  cel=Image.new('RGBA',(432,432));cel.alpha_composite(im,(x,y));cel.save(r/'frames'/f'{name}_pose{f:03d}.png');packed[f]=cel;atlas.alpha_composite(cel,(f%8*432,f//8*432));alignment.append(dict(frame=f,direction=d,bounds=cel.getbbox(),headScale=ratio))
 manifest['pivotX']=(manifest['pivotX']*s*scale+24)/432;manifest['pivotY']=(manifest['pivotY']*s*scale+24)/432;manifest['cellSize']=432;manifest['groundingPixels']*=scale;manifest['pixelsPerUnitScale']=scale
 atlas.save(O/f'{bank}.png');atlas.save(r/f'{name}-HD-complete.png')
 for path,data in [(O/f'{bank}.json',manifest),(r/f'{name}-HD-complete.json',manifest),(r/'alignment.json',alignment),(r/'source-hashes.json',{str(N/f'{bank}.{ext}'):hashlib.sha256((N/f'{bank}.{ext}').read_bytes()).hexdigest()for ext in ['png','json']})]:path.write_text(json.dumps(data,indent=2),encoding='utf-8')
 (r/'README.md').write_text(f'# {name} HD\n\nImagegen source `{source}`. Native source/timing retained in JSON. Technical alpha cleanup, cropping, head-scale normalization and native foot anchoring only.\n',encoding='utf-8')
 gif=[]
 for phase in range(8):
  out=Image.new('RGB',(directions*140,160),(35,40,48))
  for d,seq in enumerate(manifest['clips'][1]['directions']):
   pic=packed[seq['frames'][phase%len(seq['frames'])]].resize((140,140));pic=ImageOps.mirror(pic)if(directions==8 and 3<=d<=5)or(directions==4 and d==2)else pic;out.paste(pic,(d*140,10),pic)
  gif.append(out)
 gif[0].save(r/f'{name}-walk.gif',save_all=True,append_images=gif[1:],duration=100,loop=0,disposal=2)
 print(name,count,directions,atlas.size)

if __name__=='__main__':
 for config in CONFIG:install(*config)
