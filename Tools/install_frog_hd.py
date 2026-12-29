"""Pack imagegen Frog cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/FrogHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/Authored/FrogActions.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/46_Frog.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(1920,1920));rects=[]
    for i,p in enumerate(poses):
        d=p//5;phase=p%5;anchor=box(d)
        ref=d if phase in [0,4]else 5+d*3+(phase-1)
        b=box(ref)
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        # GPU silhouette registration against the retail alpha contour.
        width,height=(b[2]-b[0])*6,(b[3]-b[1])*6
        height*=.90 if phase==4 else 1
        scale=min(1,440/width,430/height)
        im=im.resize((round(width*scale),round(height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Frog_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%5*384,i//5*384))
        # Retail view uses128px cells at64PPU with16px pivot.
        old=classic.crop((0,d*96,96,(d+1)*96)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-48)*4.5;ay=330+(96-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%5*384+l,y=1920-(i//5*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    layout=dict(cellSize=384,columns=5,rows=5,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Frog.png');(OUT/'Frog.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Frog-HD-complete.png');(ROOT/'Frog-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # FrogActions is specialized RGB, not a genus-recolored monster. Preserve its fixed original green/ivory/red.
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    Image.fromarray(ma).save(OUT/'Frog_VariantMask.png')
    identity=np.repeat(np.arange(256,dtype=np.uint8)[None,:,None],4,axis=0);identity=np.repeat(identity,3,axis=2)
    for variant in ['enemy','fire','water','wind']:Image.fromarray(identity).save(OUT/f'Frog_Lut_{variant}.png')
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
    gif[0].save(ROOT/'Frog-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Frog-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Frog-*.png'),*ROOT.glob('Frog-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Frog25poses/25rectangles/7actions8directions installed;1nativepalette ramp.')


if __name__=='__main__':main()
