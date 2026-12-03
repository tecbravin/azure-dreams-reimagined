"""Pack imagegen Mandara cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/MandaraHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        if batch['file']=='batch-0.png':order=list(range(25))
        else:order=[k*5+d for d in range(5)for k in range(3)]+[15+k*5+d for d in range(5)for k in range(2)]
        cells.update({p:grid[order[i]//5,order[i]%5]for i,p in enumerate(batch['poses'])})
    # Generated rear casting/rest views swapped the equipment hands; retain correctly oriented approved body.
    rear=split(ROOT/'raw/batch-0.png')[0]
    for d in [3,4]:
        for k in range(2):cells[200+d*2+k]=rear[d,k]
        for k in range(3):cells[300+d*3+k]=rear[d,k]
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_27.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/39_Mandara.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3072));rects=[]
    for i,p in enumerate(poses):
        d=p//3 if p<15 else (p-15)//5 if p<40 else (p-40)//3 if p<55 else (p-200)//2 if p<300 else (p-300)//3 if p<400 else (p-400)//2
        anchor=box(d*3);b=box(p) if p<55 else anchor
        if 300<=p<400:b=(anchor[0],anchor[3]-round((anchor[3]-anchor[1])*.82),anchor[2],anchor[3])
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        width,height=(b[2]-b[0])*6,(b[3]-b[1])*6
        scale=min(1,440/width,430/height)
        im=im.resize((round(width*scale),round(height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Mandara_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Retail view uses128px cells at64PPU with16px pivot.
        old=classic.crop((0,d*128,128,(d+1)*128)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=3072-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    # Five unused padding cells satisfy the fixed rectangular loader contract.
    for i in range(75,80):
        atlas.alpha_composite(frames[0].resize((384,384),Image.Resampling.LANCZOS),(i%10*384,i//10*384))
        rect=dict(rects[0]);rect['x']=i%10*384+rect['x']%384;rect['y']=3072-(i//10+1)*384+rect['y']%384;rects.append(rect)
    layout=dict(cellSize=384,columns=10,rows=8,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Mandara.png');(OUT/'Mandara.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Mandara-HD-complete.png');(ROOT/'Mandara-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native species39 ramps: red lacquer10..14, gold2..8, blue shield/staff18..24.
    palette=variants.entry(39);ramps=[list(range(10,15)),list(range(2,9)),list(range(18,25))]
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    rgb=rgba[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);sat=(mx-mn)/np.maximum(mx,1e-6)
    colored=sat>.15;blue=colored&(rgb[:,:,2]>rgb[:,:,0]*1.05)&(rgb[:,:,2]>rgb[:,:,1]*.95)
    red=colored&~blue&(rgb[:,:,0]>rgb[:,:,1]*1.6);gold=colored&~blue&~red
    ma[red,0]=255;ma[gold,1]=255;ma[blue,2]=255
    mask=Image.fromarray(ma);mask.save(OUT/'Mandara_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Mandara_Lut_{v}.png');im=frames[0].resize((256,256));ma=mask.crop((0,0,384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/MandaraHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
    gif[0].save(ROOT/'Mandara-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Mandara-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Mandara-*.png'),*ROOT.glob('Mandara-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Mandara75poses/7actions8directions installed;3nativepalette ramps.')


if __name__=='__main__':main()
