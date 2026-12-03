"""Pack imagegen Picket cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/PicketHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_20.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/32_Picket.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3072));rects=[]
    for i,p in enumerate(poses):
        d=p//3 if p<15 else (p-15)//7 if p<50 else (p-50)//3 if p<65 else (p-66)//2 if p<75 else (p-75)//4 if p<95 else (p-120)//5
        anchor=box(d*3);b=box(p)
        if 75<=p<95 or p>=120:b=anchor
        if p in [66+2*v for v in range(5)]:
            b=(anchor[0],anchor[3]-round((anchor[3]-anchor[1])*.65),anchor[2],anchor[3])
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        width,height=(b[2]-b[0])*6,(b[3]-b[1])*6
        scale=min(1,440/width,430/height)
        im=im.resize((round(width*scale),round(height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Picket_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Retail view uses128px cells at64PPU with16px pivot.
        old=classic.crop((0,d*128,128,(d+1)*128)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=3072-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    # Five duplicate padding cels complete final row; no blank runtime sprites.
    for i in range(75,80):
        atlas.alpha_composite(frames[0].resize((384,384),Image.Resampling.LANCZOS),(i%10*384,i//10*384))
        rect=dict(rects[0]);rect['x']+=i%10*384;rect['y']-=i//10*384;rects.append(rect)
    layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Picket.png');(OUT/'Picket.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Picket-HD-complete.png');(ROOT/'Picket-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native species32: green1..7, coral mouth8..12, golden bulbs24..28/30/31.
    palette=variants.entry(32);ramps=[list(range(1,8)),list(range(8,13)),list(range(24,29))+[30,31]]
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    rgb=rgba[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);delta=np.maximum(mx-mn,1e-6);sat=(mx-mn)/np.maximum(mx,1e-6)
    r,g,b=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2];hue=np.where(mx==r,((g-b)/delta)%6,np.where(mx==g,(b-r)/delta+2,(r-g)/delta+4))/6
    colored=sat>.12;green=colored&(hue>.16)&(hue<.5);pink=colored&(hue>=.06)&(hue<=.16);blue=colored&~green&~pink
    ma[green,0]=255;ma[blue,1]=255;ma[pink,2]=255
    # Warm lip highlights overlap bulb gold; keep the face band on the coral
    # ramp while antenna bulbs/toes retain their own golden palette.
    for i in range(80):
        x,y=i%10*384,i//10*384;m=ma[y:y+384,x:x+384];a=rgba[y:y+384,x:x+384,3]
        ys,xs=np.where(a>=128);top,bottom=ys.min(),ys.max()+1;yy=np.arange(384)[:,None]
        mouth=(m[:,:,2]>0)&(yy>=top+(bottom-top)*.26)&(yy<top+(bottom-top)*.55)
        m[mouth,2]=0;m[mouth,1]=255
    mask=Image.fromarray(ma);mask.save(OUT/'Picket_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Picket_Lut_{v}.png');im=frames[2].resize((256,256));ma=mask.crop((2*384,0,3*384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/PicketHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
    gif=[]
    for name,rows in source['actions'].items():
        for sample in range(12):
            out=Image.new('RGB',(1152,160),(37,41,49))
            for direction,d in enumerate(VIEWS):
                seq=rows[d];time=sample/12*sum(e['ticks']for e in seq);p=seq[-1]['frame']
                for e in seq:
                    time-=e['ticks']
                    if time<0:p=e['frame'];break
                pic=ImageOps.mirror(frames[p])if FLIPS[direction]else frames[p];pic=pic.resize((144,144));out.paste(pic,(direction*144,16),pic)
            gif.append(out)
    gif[0].save(ROOT/'Picket-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Picket-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Picket-*.png'),*ROOT.glob('Picket-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Picket75poses/7actions8directions installed;3nativepalette ramps.')


if __name__=='__main__':main()
