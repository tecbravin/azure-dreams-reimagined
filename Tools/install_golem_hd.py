"""Pack generated Golem art with native scale, command weights and colour variants."""
from pathlib import Path
import hashlib,json,runpy
import numpy as np
import build_monster_hd_variants as variants
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/GolemHD/FullSheet-v1';O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3];FLIPS=[False,True,True,True,False,False,False,False]

def main():
 original=P/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_2c.png';classic=Image.open(original).convert('RGBA')
 native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/44_Golem.json').read_text());split=runpy.run_path(str(P/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split']
 grids=[split(R/'raw'/f'{n}.png')[0]for n in ['idle','walk','actions']]
 def head_width(im):
  a=np.asarray(im);c=a[:,:,:3].astype(float);mask=(a[:,:,3]>127)&(c[:,:,0]>c[:,:,1]*1.05)&(c[:,:,1]>c[:,:,2]*1.08)
  mask[int(im.height*.25):]=False;yy,xx=np.where(mask)
  if not len(xx):raise ValueError('Missing bronze head')
  return int(xx.max()-xx.min()+1)
 atlas=Image.new('RGBA',(3840,3072));rects=[];frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for d in range(5):
  old=classic.crop((0,d*128,128,(d+1)*128)).getbbox();neutral=grids[0][d,0]
  sx=(old[2]-old[0])*6/neutral.width;sy=(old[3]-old[1])*6/neutral.height;head=head_width(neutral)
  for phase in range(15):
   p=d*15+phase;im=grids[phase//5][d,phase%5];ratio=head/head_width(im)
   w=round(im.width*sx*ratio);h=round(im.height*sy*ratio);fit=min(1,460/w,430/h)
   im=im.resize((round(w*fit),round(h*fit)),Image.Resampling.LANCZOS)
   frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(256-im.width//2,440-im.height));frames[p]=frame;frame.save(R/'frames'/f'Golem_pose{p:03d}.png')
   pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(p%10*384,p//10*384))
   # Retail Golem atlas uses128px cells,64PPU and pivot16 (MonsterTurnSpriteView.BuildFrames).
   ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
   l,t,r,b=pic.getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
   rects.append(dict(x=p%10*384+l,y=3072-(p//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
   report.append(dict(pose=p,bounds=frame.getbbox(),headScaleRatio=ratio,footY=440))
 actions={n:[]for n in ['idle','walk','attack','magic','sleep','hit','defeated']}
 for d in range(5):
  def seq(phases,ticks):return [dict(frame=d*15+f,ticks=t)for f,t in zip(phases,ticks)]
  # Species44 bank0x16fc800: native command weights; authored HD poses.
  def ticks(a):return [e['ticks']for e in native['animations'][a+d]if e.get('frame')is not None]
  actions['idle'].append(seq([0,1,0,2,3,2,3,4,0,4,0,1,2,3,4,1],ticks(0)))
  actions['walk'].append(seq([0,5,6,7],ticks(5)))
  actions['attack'].append(seq([9,10,11,10],ticks(15)))
  actions['magic'].append(seq([0]+[12]*(len(ticks(50))-2)+[0],ticks(50)))
  actions['sleep'].append(seq([13]*len(ticks(10)),ticks(10)))
  actions['hit'].append(seq([14,0],[6,2]));actions['defeated'].append(seq([14,13,13,13],[2,4,4,6]))
 rects.extend([rects[0].copy()for _ in range(5)])
 layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[dict(name=n,directions=[dict(frames=[e['frame']for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS])for n,rows in actions.items()])
 # Retail default direction table uses group5 (fidget), not the static group0.
 idle_actions = {a['name']: a for a in layout['actions']}
 idle_actions['idle']['directions'] = json.loads(json.dumps(idle_actions['walk']['directions']))
 O.mkdir(exist_ok=True);atlas.save(O/'Golem.png');(O/'Golem.json').write_text(json.dumps(layout,indent=2));atlas.save(R/'Golem-HD-complete.png');(R/'Golem-HD-complete.json').write_text(json.dumps(layout,indent=2))
 (R/'source-map.json').write_text(json.dumps(dict(species=44,bank='0x16fc800',used=list(range(75)),actions=actions,authoredSpecialActions=True,nativePaletteRamps=[list(range(1,7))+[12]]),indent=2))
 (R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [original,P.parent/'extracted_assets/rom_monster_sprites/44_Golem.png',P.parent/'extracted_assets/rom_monster_sprites/44_Golem.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 # Bronze native1..6+12 form one value ramp; neutral black mechanics stay fixed.
 ramps=[list(range(1,7))+[12]];palette=variants.entry(44)
 mask=variants.build_mask(atlas,palette,ramps);mask.save(O/'Golem_VariantMask.png')
 preview=Image.new('RGBA',(1024,256),(37,41,49,255))
 for i,v in enumerate(variants.VARIANTS):
  lut=variants.build_lut(palette,ramps,v)
  # Keep the generated volume below/above the native six-colour brightness range.
  # Interior knots still use the exact native palette; endpoints extend to black/white.
  lo=min(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in ramps[0])
  hi=max(float(variants.luminance(variants.rgb(palette['enemy'][p])))for p in ramps[0])
  for level in range(256):
   if level<lo:lut[0,level]*=level/lo
   elif level>hi:lut[0,level]+=(255-lut[0,level])*(level-hi)/(255-hi)
  Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(O/f'Golem_Lut_{v}.png')
  preview.alpha_composite(variants.recolor(frames[0].resize((256,256)),mask.crop((0,0,384,384)).resize((256,256)),lut),(i*256,0))
 dest=P/'Validation/GolemHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
 gif[0].save(R/'Golem-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
 print('Golem75poses/80rects/7actions/8directions installed; native bronze colour variants.')
if __name__=='__main__':main()
