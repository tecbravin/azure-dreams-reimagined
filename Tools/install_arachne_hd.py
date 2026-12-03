"""Pack imagegen Arachne cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/ArachneHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch_index,batch in enumerate(source['batches']):
        path=ROOT/'raw'/batch['file']
        if batch_index==2:
            # Generator grouped4roll phases per row,21cels; retain measured
            # cell assignments, pad unused column only for alpha segmentation.
            im=Image.open(path).convert('RGBA');w,h=im.size
            for row in range(1,5):
                cel=im.crop((round(w*3/5),round(h*row/5),round(w*4/5),round(h*(row+1)/5)))
                cel=cel.resize((round(cel.width*.8),round(cel.height*.8)),Image.Resampling.NEAREST)
                im.alpha_composite(cel,(round(w*4/5+w*.02),round(h*row/5+h*.02)))
            path=ROOT/'raw'/'batch-2-segmentation-pad.png';im.save(path)
            grid=split(path)[0];positions=[(0,c)for c in range(5)]+[(r,c)for r in range(1,5)for c in range(4)]
            cells.update({p:grid[positions[i]]for i,p in enumerate(batch['poses'])})
        else:
            grid=split(path)[0];cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_0c.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/12_Arachne.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3456));rects=[]
    for i,p in enumerate(poses):
        d=p//3 if p<15 else (p-15)//8 if p<55 else (p-55)//3 if p<70 else (p-70)//8 if p<110 else (p-134)//2
        anchor=box(d*3);b=box(p)
        if p>=134:b=anchor
        if 74<=p<110 and (p-74)%8<4:
            q=d*3;original=native.crop((q%16*96,q//16*96,q%16*96+96,q//16*96+96));original=original.crop(anchor).rotate([-60,0,60,180][(p-74)%8],expand=True)
            rb=original.getchannel('A').getbbox();width,height=rb[2]-rb[0],rb[3]-rb[1];cx=(anchor[0]+anchor[2])/2
            b=(cx-width/2,anchor[3]-height,cx+width/2,anchor[3])
        if p in [72+8*v for v in range(5)]:
            b=(anchor[0],anchor[3]-round((anchor[3]-anchor[1])*.75),anchor[2],anchor[3])
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        width,height=(b[2]-b[0])*6,(b[3]-b[1])*6
        scale=min(1,440/width,430/height)
        im=im.resize((round(width*scale),round(height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Arachne_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Retail view uses128px cells at64PPU with16px pivot.
        old=classic.crop((0,d*128,128,(d+1)*128)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=3456-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    layout=dict(cellSize=384,columns=10,rows=9,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Arachne.png');(OUT/'Arachne.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Arachne-HD-complete.png');(ROOT/'Arachne-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native species12: jade legs3..7, olive shell8..15, purple sockets19..23.
    palette=variants.entry(12);ramps=[list(range(3,8)),list(range(8,16)),list(range(19,24))]
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    rgb=rgba[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);delta=np.maximum(mx-mn,1e-6);sat=(mx-mn)/np.maximum(mx,1e-6)
    r,g,b=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2];hue=np.where(mx==r,((g-b)/delta)%6,np.where(mx==g,(b-r)/delta+2,(r-g)/delta+4))/6
    colored=sat>.12;green=colored&(hue>.25)&(hue<.55);blue=colored&~green&(hue>.06)&(hue<.25);pink=colored&~green&~blue
    ma[green,0]=255;ma[blue,1]=255;ma[pink,2]=255
    mask=Image.fromarray(ma);mask.save(OUT/'Arachne_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Arachne_Lut_{v}.png');im=frames[2].resize((256,256));ma=mask.crop((2*384,0,3*384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/ArachneHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
    gif[0].save(ROOT/'Arachne-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Arachne-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Arachne-*.png'),*ROOT.glob('Arachne-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Arachne90poses/7actions8directions installed;3nativepalette ramps.')


if __name__=='__main__':main()
