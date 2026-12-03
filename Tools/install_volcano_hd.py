"""Pack generated Volcano art with native scale, command weights and colour variants."""
from pathlib import Path
import hashlib,json,runpy
import numpy as np
import build_monster_hd_variants as variants
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/VolcanoHD/FullSheet-v1';O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3];FLIPS=[False,True,True,True,False,False,False,False]

def main():
 original=P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_1c.png';classic=Image.open(original).convert('RGBA')
 native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/28_Volcano.json').read_text());split=runpy.run_path(str(P/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
 grids=[split(R/'raw'/f'{n}.png')[0]for n in ['idle','walk','actions']]
 def head_width(im):
  a=np.asarray(im);c=a[:,:,:3].astype(float)
  mask=(a[:,:,3]>127)&(c[:,:,0]>c[:,:,1]*1.2)&(c[:,:,1]>c[:,:,2]*1.5)
  if d==0:
   yy,xx=np.where(mask)
   if not len(xx):raise ValueError('Missing orange shell')
   return int(xx.max()-xx.min()+1)
  # Separate shell from the detached orange beak/eyes in side poses.
  work=mask.copy();best=[]
  for y,x in zip(*np.where(mask)):
   if not work[y,x]:continue
   todo=[(int(y),int(x))];work[y,x]=False;xs=[]
   while todo:
    yy,xx=todo.pop();xs.append(xx)
    for ny,nx in [(yy-1,xx),(yy+1,xx),(yy,xx-1),(yy,xx+1)]:
     if 0<=ny<work.shape[0]and 0<=nx<work.shape[1]and work[ny,nx]:work[ny,nx]=False;todo.append((ny,nx))
   if len(xs)>len(best):best=xs
  if not best:raise ValueError('Missing orange shell')
  return max(best)-min(best)+1
 atlas=Image.new('RGBA',(3840,3072));rects=[];frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for d in range(5):
  old=classic.crop((0,d*128,128,(d+1)*128)).getbbox();neutral=grids[0][d,0]
  sx=(old[2]-old[0])*6/neutral.width;sy=(old[3]-old[1])*6/neutral.height*1.02;head=head_width(neutral)
  for phase in range(15):
   p=d*15+phase;im=grids[phase//5][d,phase%5];ratio=head/head_width(im)
   w=round(im.width*sx*ratio);h=round(im.height*sy*ratio);fit=min(1,460/w,430/h)
   im=im.resize((round(w*fit),round(h*fit)),Image.Resampling.LANCZOS)
   frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(256-im.width//2,440-im.height));frames[p]=frame;frame.save(R/'frames'/f'Volcano_pose{p:03d}.png')
   pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(p%10*384,p//10*384))
   # Retail Volcano atlas uses128px cells,64PPU and pivot16 (MonsterTurnSpriteView.BuildFrames).
   ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
   l,t,r,b=pic.getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
   rects.append(dict(x=p%10*384+l,y=3072-(p//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
   report.append(dict(pose=p,bounds=frame.getbbox(),headScaleRatio=ratio,footY=440))
 actions={n:[]for n in ['idle','walk','attack','magic','sleep','hit','defeated']}
 for d in range(5):
  def seq(phases,ticks):return [dict(frame=d*15+f,ticks=t)for f,t in zip(phases,ticks)]
  # Species28 bank0x15a4800; native body command weights, authored HD specials.
  def ticks(a):return [e['ticks']for e in native['animations'][a+d]if e.get('frame')is not None and e['ticks']>0]
  def native_seq(name,offset,poses):
   ts=ticks(offset);actions[name].append(seq([poses[round(i*(len(poses)-1)/max(1,len(ts)-1))]for i in range(len(ts))],ts))
  native_seq('idle',0,[0])
  native_seq('walk',5,[5,6,7,8,5,6,7,8])
  native_seq('attack',30,[9,9,9,10,10,10,10,11,11,11,0,0])
  native_seq('magic',50,[0,12,12,12,12,0])
  native_seq('sleep',25,[13])
  actions['hit'].append(seq([14,0],[6,2]));actions['defeated'].append(seq([14,11,9,13],[2,4,4,6]))
 rects.extend([rects[0].copy()for _ in range(5)])
 layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[dict(name=n,directions=[dict(frames=[e['frame']for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS])for n,rows in actions.items()])
 O.mkdir(exist_ok=True);atlas.save(O/'Volcano.png');(O/'Volcano.json').write_text(json.dumps(layout,indent=2));atlas.save(R/'Volcano-HD-complete.png');(R/'Volcano-HD-complete.json').write_text(json.dumps(layout,indent=2))
 (R/'source-map.json').write_text(json.dumps(dict(species=28,bank='0x15a4800',used=list(range(75)),actions=actions,authoredSpecialActions=True,nativePaletteRamps=[list(range(1,7)),list(range(12,16))]),indent=2))
 (R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [original,P.parent/'extracted_assets/rom_monster_sprites/28_Volcano.png',P.parent/'extracted_assets/rom_monster_sprites/28_Volcano.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 # Orange shell and cobalt head/feet are separate native hue families.
 ramps=[list(range(1,7)),list(range(12,16))];palette=variants.entry(28)
 rgba=np.asarray(atlas);rgb=rgba[:,:,:3].astype(float);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
 orange=(rgb[:,:,0]>rgb[:,:,1]*1.05)&(rgb[:,:,1]>rgb[:,:,2]*1.8)
 blue=(rgb[:,:,2]>rgb[:,:,0]*1.35)&(rgb[:,:,2]>rgb[:,:,1]*1.15)&~orange
 ma[orange,0]=255;ma[blue,1]=255;mask=Image.fromarray(ma);mask.save(O/'Volcano_VariantMask.png')
 preview=Image.new('RGBA',(1024,256),(37,41,49,255))
 for i,v in enumerate(variants.VARIANTS):
  lut=variants.build_lut(palette,ramps,v)
  for row,indices in enumerate(ramps):
   lo=min(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices);hi=max(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices)
   for level in range(256):
    if level<lo:lut[row,level]*=level/lo
    elif level>hi:lut[row,level]+=(255-lut[row,level])*(level-hi)/(255-hi)
  Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(O/f'Volcano_Lut_{v}.png')
  preview.alpha_composite(variants.recolor(frames[0].resize((256,256)),mask.crop((0,0,384,384)).resize((256,256)),lut),(i*256,0))
 dest=P/'Validation/VolcanoHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
 gif[0].save(R/'Volcano-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
 print('Volcano75poses/80rects/7actions/8directions installed; native shell/blue colour variants.')
if __name__=='__main__':main()
