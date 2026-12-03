"""Pack generated Ashra art; preserve native locomotion ticks and Classic assets."""
import hashlib,json,runpy,zipfile
from pathlib import Path
import numpy as np
from PIL import Image,ImageOps
import build_monster_hd_variants as variants
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/AshraHD/FullSheet-v1'
O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]

def main():
 native_path=P.parent/'extracted_assets/rom_monster_sprites/11_Ashra.png'
 native=Image.open(native_path).convert('RGBA')
 commands=json.loads(native_path.with_suffix('.json').read_text())
 classic_path=P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_0b.png'
 classic=Image.open(classic_path).convert('RGBA')
 split=runpy.run_path(str(P/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
 grids=[split(R/'raw'/f'{name}.png')[0] for name in ['idle','walk','actions']]
 def nativebox(p):
  return native.crop((p%16*128,p//16*128,p%16*128+128,p//16*128+128)).getbbox()
 def capbox(im):
  a=np.asarray(im);rgb=a[:,:,:3].astype(float)
  mask=(a[:,:,3]>127)&(rgb[:,:,0]>rgb[:,:,1]*1.35)&(rgb[:,:,0]>rgb[:,:,2]*1.25)
  # Cap is the upper red region; exclude the pink belly below its brim.
  mask[int(im.height*.48):]=False
  yy,xx=np.where(mask)
  if not len(xx):raise ValueError('No cap')
  return int(xx.min()),int(yy.min()),int(xx.max())+1,int(yy.max())+1
 frames={};rects=[];report=[];atlas=Image.new('RGBA',(3840,3072))
 (R/'frames').mkdir(exist_ok=True)
 for d in range(5):
  anchor=nativebox(d*5)
  # Neutral bounding silhouette sets world scale; all other poses register by cap diameter.
  neutral=grids[0][d,0];target_cap=(capbox(neutral)[2]-capbox(neutral)[0])*(anchor[2]-anchor[0])*6/neutral.width
  for phase in range(15):
   p=d*15+phase;im=grids[phase//5][d,phase%5]
   cap=capbox(im);scale=target_cap/(cap[2]-cap[0]);scale=min(scale,460/im.width,430/im.height)
   im=im.resize((max(1,round(im.width*scale)),max(1,round(im.height*scale))),Image.Resampling.LANCZOS)
   x=round(256-(cap[0]+cap[2])/2*scale);y=440-im.height
   x=max(8,min(x,504-im.width));y=max(8,y)
   frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frames[p]=frame
   frame.save(R/'frames'/f'Ashra_pose{p:03d}.png')
   pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(p%10*384,p//10*384))
   old=classic.crop((0,d*128,128,(d+1)*128)).getbbox()
   ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
   l,t,r,b=pic.getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
   rects.append(dict(x=p%10*384+l,y=3072-(p//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
   report.append(dict(pose=p,scale=scale,bounds=frame.getbbox(),capWidth=target_cap,footY=440))
 actions={name:[] for name in ['idle','walk','attack','magic','sleep','hit','defeated']}
 for d in range(5):
  def seq(phases,ticks):return [dict(frame=d*15+p,ticks=t)for p,t in zip(phases,ticks)]
  # ROM Ashra bank0x1437000 animation0..4 and5..9 retain all eight commands and weights.
  actions['idle'].append(seq([0,1,2,1,0,3,4,3],[e['ticks']for e in commands['animations'][d]if e.get('frame')is not None]))
  actions['walk'].append(seq([5,6,5,0,7,8,7,0],[e['ticks']for e in commands['animations'][5+d]if e.get('frame')is not None]))
  # Special poses are authored HD reconstructions; gameplay continues to own action duration.
  actions['attack'].append(seq([9,10,11,10,0],[2,2,6,2,2]))
  actions['magic'].append(seq([0,12,12,0],[2,4,8,2]))
  actions['sleep'].append(seq([13],[16]))
  actions['hit'].append(seq([14,0],[6,2]))
  actions['defeated'].append(seq([14,13,13,13],[2,4,4,6]))
 rects.extend([rects[0].copy()for _ in range(5)])
 layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[dict(name=n,directions=[dict(frames=[e['frame']for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS])for n,rows in actions.items()])
 O.mkdir(exist_ok=True);atlas.save(O/'Ashra.png');(O/'Ashra.json').write_text(json.dumps(layout,indent=2))
 atlas.save(R/'Ashra-HD-complete.png');(R/'Ashra-HD-complete.json').write_text(json.dumps(layout,indent=2))
 (R/'source-map.json').write_text(json.dumps(dict(species=11,bank='0x1437000',used=list(range(75)),actions=actions,authoredSpecialActions=True),indent=2))
 # Anatomical CLUT families split by hue, not contiguous palette indices.
 ramps=[[1,2,3,4,5],[6,7,8,9],[10,11,12]]
 rgb=np.asarray(atlas)[:,:,:3].astype(float);ma=np.zeros_like(np.asarray(atlas));ma[:,:,3]=np.asarray(atlas)[:,:,3]
 purple=(rgb[:,:,2]>rgb[:,:,1]*1.2)&(rgb[:,:,2]>rgb[:,:,0]*.9)
 gold=(rgb[:,:,0]>rgb[:,:,1]*1.08)&(rgb[:,:,1]>rgb[:,:,2]*1.4)&~purple
 red=~gold&~purple
 ma[red,0]=255;ma[gold,1]=255;ma[purple,2]=255
 mask=Image.fromarray(ma);mask.save(O/'Ashra_VariantMask.png')
 palette=variants.entry(11);preview=Image.new('RGBA',(1024,256),(37,41,49,255))
 for i,v in enumerate(variants.VARIANTS):
  lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(O/f'Ashra_Lut_{v}.png')
  preview.alpha_composite(variants.recolor(frames[0].resize((256,256)),mask.crop((0,0,384,384)).resize((256,256)),lut),(i*256,0))
 dest=P/'Validation/AshraHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
 gif[0].save(R/'Ashra-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [native_path,native_path.with_suffix('.json'),classic_path]}
 (R/'source-hashes.json').write_text(json.dumps(hashes,indent=2));(R/'alignment.json').write_text(json.dumps(report,indent=2))
 print('Ashra75 poses,80 rectangles,7actions,8directions,3palette ramps installed.')

if __name__=='__main__':main()
