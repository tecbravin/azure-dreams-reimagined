"""Pack generated Snowman art with native scale, command weights and colour variants."""
from pathlib import Path
import hashlib,json,runpy
import numpy as np
import build_monster_hd_variants as variants
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SnowmanHD/FullSheet-v1';O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3];FLIPS=[False,True,True,True,False,False,False,False]

def main():
 original=P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_0a.png';classic=Image.open(original).convert('RGBA')
 native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/10_Snowman.json').read_text());split=runpy.run_path(str(P/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
 grids=[split(R/'raw'/f'{n}.png')[0]for n in ['idle','walk','actions']]
 def head_width(im):
  a=np.asarray(im);c=a[:,:,:3].astype(float);mask=(a[:,:,3]>127)&(c[:,:,1]>c[:,:,0]*1.25)&(c[:,:,2]>c[:,:,0]*1.2)&(c[:,:,1]>c[:,:,2]*.85)
  # Largest connected teal region is head/shoulders; raised wrist bands are separate.
  work=mask.copy();best=[]
  for y,x in zip(*np.where(mask)):
   if not work[y,x]:continue
   todo=[(int(y),int(x))];work[y,x]=False;xs=[]
   while todo:
    yy,xx=todo.pop();xs.append(xx)
    for ny,nx in [(yy-1,xx),(yy+1,xx),(yy,xx-1),(yy,xx+1)]:
     if 0<=ny<work.shape[0]and 0<=nx<work.shape[1]and work[ny,nx]:work[ny,nx]=False;todo.append((ny,nx))
   if len(xs)>len(best):best=xs
  if not best:raise ValueError('Missing teal head')
  return max(best)-min(best)+1
 atlas=Image.new('RGBA',(3840,3072));rects=[];frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for d in range(5):
  old=classic.crop((0,d*128,128,(d+1)*128)).getbbox();neutral=grids[0][d,0]
  sx=(old[2]-old[0])*6/neutral.width;sy=(old[3]-old[1])*6/neutral.height;head=head_width(neutral)
  for phase in range(15):
   p=d*15+phase;im=grids[phase//5][d,phase%5];ratio=head/head_width(im)
   w=round(im.width*sx*ratio);h=round(im.height*sy*ratio);fit=min(1,460/w,430/h)
   im=im.resize((round(w*fit),round(h*fit)),Image.Resampling.LANCZOS)
   frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(256-im.width//2,440-im.height));frames[p]=frame;frame.save(R/'frames'/f'Snowman_pose{p:03d}.png')
   pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(p%10*384,p//10*384))
   # Retail Snowman atlas uses128px cells,64PPU and pivot16 (MonsterTurnSpriteView.BuildFrames).
   ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
   l,t,r,b=pic.getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
   rects.append(dict(x=p%10*384+l,y=3072-(p//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
   report.append(dict(pose=p,bounds=frame.getbbox(),headScaleRatio=ratio,footY=440))
 actions={n:[]for n in ['idle','walk','attack','magic','sleep','hit','defeated']}
 for d in range(5):
  def seq(phases,ticks):return [dict(frame=d*15+f,ticks=t)for f,t in zip(phases,ticks)]
  # Species10 bank0x1421800; native command weights, authored complete HD body poses.
  def ticks(a):return [e['ticks']for e in native['animations'][a+d]if e.get('frame')is not None]
  actions['idle'].append(seq([0],ticks(0)))
  actions['walk'].append(seq([5,6,7,8,5,6,7,8],ticks(5)))
  actions['attack'].append(seq([9,10,11,0],ticks(15)))
  actions['magic'].append(seq([0,12,12,0],ticks(45)))
  actions['sleep'].append(seq([13,13],ticks(25)))
  actions['hit'].append(seq([14,0],[6,2]));actions['defeated'].append(seq([14,11,9,13],[2,4,4,6]))
 rects.extend([rects[0].copy()for _ in range(5)])
 layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[dict(name=n,directions=[dict(frames=[e['frame']for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS])for n,rows in actions.items()])
 O.mkdir(exist_ok=True);atlas.save(O/'Snowman.png');(O/'Snowman.json').write_text(json.dumps(layout,indent=2));atlas.save(R/'Snowman-HD-complete.png');(R/'Snowman-HD-complete.json').write_text(json.dumps(layout,indent=2))
 (R/'source-map.json').write_text(json.dumps(dict(species=10,bank='0x1421800',used=list(range(75)),actions=actions,authoredSpecialActions=True,nativePaletteRamps=[list(range(2,7)),list(range(7,15))]),indent=2))
 (R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [original,P.parent/'extracted_assets/rom_monster_sprites/10_Snowman.png',P.parent/'extracted_assets/rom_monster_sprites/10_Snowman.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 # Indigo arms and teal body follow separate native hue families.
 ramps=[list(range(2,7)),list(range(7,15))];palette=variants.entry(10)
 rgba=np.asarray(atlas);rgb=rgba[:,:,:3].astype(float);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
 blue=(rgb[:,:,2]>rgb[:,:,0]*1.2)&(rgb[:,:,2]>rgb[:,:,1]*1.15)
 teal=(rgb[:,:,1]>rgb[:,:,0]*1.2)&(rgb[:,:,1]>rgb[:,:,2]*.85)&~blue
 ma[blue,0]=255;ma[teal,1]=255;mask=Image.fromarray(ma);mask.save(O/'Snowman_VariantMask.png')
 preview=Image.new('RGBA',(1024,256),(37,41,49,255))
 for i,v in enumerate(variants.VARIANTS):
  lut=variants.build_lut(palette,ramps,v)
  for row,indices in enumerate(ramps):
   lo=min(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices);hi=max(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices)
   for level in range(256):
    if level<lo:lut[row,level]*=level/lo
    elif level>hi:lut[row,level]+=(255-lut[row,level])*(level-hi)/(255-hi)
  Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(O/f'Snowman_Lut_{v}.png')
  preview.alpha_composite(variants.recolor(frames[0].resize((256,256)),mask.crop((0,0,384,384)).resize((256,256)),lut),(i*256,0))
 dest=P/'Validation/SnowmanHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
 gif=[]
 for name,rows in actions.items():
  for sample in range(12):
   out=Image.new('RGB',(1152,160),(37,41,49))
   for direction,d in enumerate(VIEWS):
    seq=rows[d];time=sample/12*sum(e['ticks']for e in seq);p=seq[-1]['frame']
    for e in seq:
     time-=e['ticks']
     if time<0:p=e['frame'];break
    pic=ImageOps.mirror(frames[p])if FLIPS[direction]else frames[p];pic=pic.resize((144,144));out.paste(pic,(direction*144,16),pic)
   gif.append(out)
 gif[0].save(R/'Snowman-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
 print('Snowman75poses/80rects/7actions/8directions installed; native fire colour variants.')
if __name__=='__main__':main()
