"""Pack imagegen Griffon cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/GriffonHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_08.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/08_Griffon.png').convert('RGBA')
    def box(p):return native.crop((p%16*96,p//16*96,(p%16+1)*96,(p//16+1)*96)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,2304));rects=[]
    for i,p in enumerate(poses):
        d=p//5 if p<25 else (p-55)//4 if p<75 else (p-75)//2 if p<85 else (p-135)//2
        anchor=box(d*5);b=box(p)
        if b is None:b=(anchor[0],anchor[3]-round((anchor[3]-anchor[1])*.65),anchor[2],anchor[3])
        im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        height=(b[3]-b[1])*6;scale=min(height/im.height,440/im.width,430/im.height);im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Griffon_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Current retail view uses128px cells at64PPU with16px pivot.
        old=classic.crop((0,d*128,128,(d+1)*128)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=2304-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    layout=dict(cellSize=384,columns=10,rows=6,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    # Retail default direction table uses group5 (fidget), not the static group0.
    idle_actions = {a['name']: a for a in layout['actions']}
    idle_actions['idle']['directions'] = json.loads(json.dumps(idle_actions['walk']['directions']))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Griffon.png');(OUT/'Griffon.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Griffon-HD-complete.png');(ROOT/'Griffon-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native Griffon8: body1..6, grey-olive legs7..9, burgundy head/wings10..14.
    palette=variants.entry(8);ramps=[list(range(1,7)),list(range(10,15)),list(range(7,10))]
    rgba=np.array(atlas);ma=np.zeros_like(rgba);ma[:,:,3]=rgba[:,:,3]
    rgb=rgba[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);delta=np.maximum(mx-mn,1e-6);sat=(mx-mn)/np.maximum(mx,1e-6)
    r,g,b=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2]
    hue=np.where(mx==r,((g-b)/delta)%6,np.where(mx==g,(b-r)/delta+2,(r-g)/delta+4))/6
    # Explicit colour families avoid broad automatic hue bands merging burgundy
    # and olive. Neutral ivory eyes/claws remain unmasked.
    colored=sat>.12
    red=colored&((hue<.105)|(hue>.8));green=colored&~red
    legs=colored&(sat<.42)&(hue>.105)&(hue<.3)
    ma[red,1]=255;ma[green&~legs,0]=255;ma[legs,2]=255
    mask=Image.fromarray(ma);mask.save(OUT/'Griffon_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Griffon_Lut_{v}.png');im=frames[2].resize((256,256));ma=mask.crop((2*384,0,3*384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/GriffonHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
    gif[0].save(ROOT/'Griffon-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Griffon-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Griffon-*.png'),*ROOT.glob('Griffon-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Griffon60poses/7actions8directions installed;3nativepalette ramps.')


if __name__=='__main__':main()
