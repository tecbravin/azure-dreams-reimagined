"""Pack imagegen Flame cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/FlameHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/Community/monster_06.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/06_Flame.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,2304));rects=[]
    for i,p in enumerate(poses):
        d=p//5 if p<25 else (p-25)//4 if p<45 else (p-137)//3
        b=box(p);anchor=box(d*5+2);im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        height=(b[3]-b[1])*6;scale=min(height/im.height,440/im.width,430/im.height);im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Flame_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS)
        correction=ROOT/'boot-corrections'/f'frame{i:02d}.png'
        if correction.is_file():
            pic=Image.open(correction).convert('RGBA')
            frame=pic.resize((512,512),Image.Resampling.LANCZOS)
            frame.save(ROOT/'frames'/f'Flame_pose{p:03d}.png');frames[p]=frame
        atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Existing community view uses96px cells at64PPU with pivot0.
        old=classic.crop((0,d*96,96,(d+1)*96)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-48)*4.5;ay=330+(96-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=2304-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    layout=dict(cellSize=384,columns=10,rows=6,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Flame.png');(OUT/'Flame.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Flame-HD-complete.png');(ROOT/'Flame-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native species6: blue accents2..5 and red cloth/shield6..9.
    palette=variants.entry(6);ramps=[list(range(2,6)),list(range(6,10))]
    mask=variants.build_mask(atlas,palette,ramps);mask.save(OUT/'Flame_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Flame_Lut_{v}.png');im=frames[2].resize((256,256));ma=mask.crop((2*384,0,3*384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/FlameHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
    gif[0].save(ROOT/'Flame-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Flame-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Flame-*.png'),*ROOT.glob('Flame-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
        for f in sorted((ROOT/'boot-corrections').glob('*.png')):z.write(f,str(f.relative_to(ROOT)))
    print('Flame60poses/7actions8directions installed;2nativepalette ramps.')


if __name__=='__main__':main()
