"""Pack generated UBoat art with native scale, command weights and colour variants."""
from pathlib import Path
import hashlib,json,runpy
import numpy as np
import build_monster_hd_variants as variants
from PIL import Image,ImageOps,ImageFilter
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/UBoatHD/FullSheet-v1';O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3];FLIPS=[False,True,True,True,False,False,False,False]

def main():
 original=P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_18.png';classic=Image.open(original).convert('RGBA')
 native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/24_U-Boat.json').read_text());split=runpy.run_path(str(P/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
 grids=[split(R/'raw'/f'{n}.png')[0]for n in ['idle','walk','actions']]
 def body_bounds(im):
  # Technical silhouette erosion removes narrow fins/periscope from measurement only.
  b=im.getchannel('A').point(lambda a:255 if a>127 else 0).filter(ImageFilter.MinFilter(21)).getbbox()
  if not b:raise ValueError('Missing central hull silhouette')
  return b
 def head_width(im):
  b=body_bounds(im);return b[2]-b[0]+20
 atlas=Image.new('RGBA',(3840,3072));rects=[];frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for d in range(5):
  old=classic.crop((0,d*128,128,(d+1)*128)).getbbox();neutral=grids[0][d,0]
  sx=(old[2]-old[0])*6/neutral.width;sy=(old[3]-old[1])*6/neutral.height;head=head_width(neutral)
  nb=body_bounds(neutral);ncx=(nb[0]+nb[2])/2;ncy=(nb[1]+nb[3])/2
  targetx=256+(ncx-neutral.width/2)*sx;targety=440-neutral.height*sy+ncy*sy
  for phase in range(15):
   p=d*15+phase;im=grids[phase//5][d,phase%5];ratio=head/head_width(im)
   w=round(im.width*sx*ratio);h=round(im.height*sy*ratio);fit=min(1,460/w,430/h)
   bb=body_bounds(im);cx=(bb[0]+bb[2])/2;cy=(bb[1]+bb[3])/2
   rw,rh=im.size;im=im.resize((round(w*fit),round(h*fit)),Image.Resampling.LANCZOS)
   px=round(targetx-cx*im.width/rw);py=round(targety-cy*im.height/rh)
   frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(px,py));frames[p]=frame;frame.save(R/'frames'/f'UBoat_pose{p:03d}.png')
   pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(p%10*384,p//10*384))
   # Retail UBoat atlas uses128px cells,64PPU and pivot16 (MonsterTurnSpriteView.BuildFrames).
   ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
   l,t,r,b=pic.getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
   rects.append(dict(x=p%10*384+l,y=3072-(p//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
   report.append(dict(pose=p,bounds=frame.getbbox(),headScaleRatio=ratio,nativeReferenceBaseline=440))
 actions={n:[]for n in ['idle','walk','attack','magic','sleep','hit','defeated']}
 for d in range(5):
  def seq(phases,ticks):return [dict(frame=d*15+f,ticks=t)for f,t in zip(phases,ticks)]
  # Species24 bank0x154e800; native body command weights, authored HD specials.
  def ticks(a):return [e['ticks']for e in native['animations'][a+d]if e.get('frame')is not None and e['ticks']>0]
  def native_seq(name,offset,poses):
   ts=ticks(offset);actions[name].append(seq([poses[round(i*(len(poses)-1)/max(1,len(ts)-1))]for i in range(len(ts))],ts))
  native_seq('idle',0,[0,1,2,3])
  native_seq('walk',0,[5,6,7,8])
  native_seq('attack',35,[9,9,10,10,10,10,11,11,11,0,0])
  native_seq('magic',65,[0,12,12,12,12,0])
  native_seq('sleep',70,[13])
  actions['hit'].append(seq([14,0],[6,2]));actions['defeated'].append(seq([14,11,9,13],[2,4,4,6]))
 rects.extend([rects[0].copy()for _ in range(5)])
 layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[dict(name=n,directions=[dict(frames=[e['frame']for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS])for n,rows in actions.items()])
 O.mkdir(exist_ok=True);atlas.save(O/'UBoat.png');(O/'UBoat.json').write_text(json.dumps(layout,indent=2));atlas.save(R/'UBoat-HD-complete.png');(R/'UBoat-HD-complete.json').write_text(json.dumps(layout,indent=2))
 (R/'source-map.json').write_text(json.dumps(dict(species=24,bank='0x154e800',used=list(range(75)),actions=actions,authoredSpecialActions=True,nativePaletteRamps=[list(range(2,8)),list(range(8,16))]),indent=2))
 (R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [original,P.parent/'extracted_assets/rom_monster_sprites/24_U-Boat.png',P.parent/'extracted_assets/rom_monster_sprites/24_U-Boat.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 # Yellow jaw and blue hull are separate native colour families.
 ramps=[list(range(2,8)),list(range(8,16))];palette=variants.entry(24)
 rgba=np.asarray(atlas);rgb=rgba[:,:,:3].astype(float);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
 yellow=(rgb[:,:,0]>rgb[:,:,2]*1.4)&(rgb[:,:,1]>rgb[:,:,2]*1.4)
 blue=(rgb[:,:,2]>rgb[:,:,0]*1.3)&(rgb[:,:,2]>rgb[:,:,1]*1.05)&~yellow
 ma[yellow,0]=255;ma[blue,1]=255;mask=Image.fromarray(ma);mask.save(O/'UBoat_VariantMask.png')
 preview=Image.new('RGBA',(1024,256),(37,41,49,255))
 for i,v in enumerate(variants.VARIANTS):
  lut=variants.build_lut(palette,ramps,v)
  for row,indices in enumerate(ramps):
   lo=min(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices);hi=max(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in indices)
   for level in range(256):
    if level<lo:lut[row,level]*=level/lo
    elif level>hi:lut[row,level]+=(255-lut[row,level])*(level-hi)/(255-hi)
  Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(O/f'UBoat_Lut_{v}.png')
  preview.alpha_composite(variants.recolor(frames[0].resize((256,256)),mask.crop((0,0,384,384)).resize((256,256)),lut),(i*256,0))
 dest=P/'Validation/UBoatHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
 gif[0].save(R/'UBoat-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
 print('UBoat75poses/80rects/7actions/8directions installed; native fire colour variants.')
if __name__=='__main__':main()
