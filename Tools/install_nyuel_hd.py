"""Pack imagegen Nyuel cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/NyuelHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def install(name):
    source=json.loads((ROOT/f'{name}-source-map.json').read_text());mounted=source['mounted'];poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/('Assets/AzureDreams/Resources/Monsters/RetailActions/monster_0e.png'if mounted else'Assets/AzureDreams/Resources/Town/Racetrack/NyuelIndexed.png')).convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/14_Nyuel.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3072));rects=[]
    for i,p in enumerate(poses):
        d=p//15;phase=p%15;anchor=box(d if mounted else d+5)
        ref=(10+d*12 if mounted else 16+d*12)+(phase-1) if 1<=phase<=6 else d if mounted else d+5
        b=box(ref)if phase<=6 else anchor
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        # GPU silhouette registration against the retail alpha contour.
        width,height=(b[2]-b[0])*6,(b[3]-b[1])*6
        height*=.64 if phase==12 else .58 if phase==14 else 1
        scale=min(1,440/width,430/height)
        im=im.resize((round(width*scale),round(height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'{name}_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Preserve the Classic source frame anchor; racing uses GroundedIdle.
        size=128 if mounted else 96
        old=classic.crop((0,d*size,size,(d+1)*size)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-size/2)*4.5
        ay=330+(((112 if mounted else 96)-old[3])*4.5)
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=3072-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    rects.extend([rects[0].copy()for _ in range(5)])
    layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for action_name,rows in source['actions'].items():layout['actions'].append(dict(name=action_name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/f'{name}.png');(OUT/f'{name}.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/f'{name}-HD-complete.png');(ROOT/f'{name}-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Species14 native CLUT: blue2..6, purple8..12, grey1/13..15. Jockey browns/skin retained.
    palette=variants.entry(14);ramps=[list(range(2,7)),list(range(8,13)),[1,13,14,15]]
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    rgb=rgba[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);sat=(mx-mn)/np.maximum(mx,1e-6)
    colored=(sat>.18)&(mx>25)
    blue=colored&(rgb[:,:,2]>rgb[:,:,0]*1.22)&(rgb[:,:,2]>rgb[:,:,1]*1.12)
    purple=colored&~blue&(rgb[:,:,2]>rgb[:,:,1]*1.3)&(rgb[:,:,0]>rgb[:,:,1]*1.3)
    grey=(rgba[:,:,3]>0)&(sat<.20)&(mx>45)
    ma[blue,0]=255;ma[purple,1]=255;ma[grey,2]=255
    if mounted:
        # Fixed rider palette occupies the upper-right of front/side views, upper middle of rear.
        for i,p in enumerate(poses):
            d=p//15;phase=p%15
            cel=ma[i//10*384:(i//10+1)*384,i%10*384:(i%10+1)*384]
            ys,xs=np.indices((384,384));left=.53 if d<3 else .40
            keep=(xs>384*left)&(xs<384*.72)&(ys<210)&(ys>40)
            cel[keep,0]=0;cel[keep,2]=0
    mask=Image.fromarray(ma);mask.save(OUT/f'{name}_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'{name}_Lut_{v}.png');im=frames[0].resize((256,256));ma=mask.crop((0,0,384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/NyuelHD';dest.mkdir(exist_ok=True);preview.save(dest/f'{name}-variants-preview.png')
    gif=[]
    for action_name,rows in source['actions'].items():
        for sample in range(12):
            out=Image.new('RGB',(1152,160),(37,41,49))
            for direction,d in enumerate(VIEWS):
                seq=rows[d];time=sample/12*sum(e['ticks']for e in seq);p=seq[-1]['frame']
                for e in seq:
                    time-=e['ticks']
                    if time<0:p=e['frame'];break
                pic=ImageOps.mirror(frames[p])if FLIPS[direction]else frames[p];pic=pic.resize((144,144));out.paste(pic,(direction*144,16),pic)
            gif.append(out)
    gif[0].save(ROOT/f'{name}-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/f'{name}-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in sorted(set([*ROOT.glob(f'{name}-*.png'),*ROOT.glob(f'{name}-*.json'),ROOT/f'{name}-all-actions.gif',ROOT/f'{name}-source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob(f'{name}_*.png'))])):z.write(f,str(f.relative_to(ROOT)))
    print(name+'75poses/80rectangles installed;3nativepalette ramps.')


if __name__=='__main__':
    for name in ['Nyuel','NyuelMounted']:install(name)
