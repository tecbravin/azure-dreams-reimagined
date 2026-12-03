"""Pack imagegen Baloon cels and install Reimagined-only atlas with native CLUT families."""
import json
import runpy
import sys
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'ArtExperiments/BaloonHD/FullSheet-v1'
OUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
VIEWS=[4,3,2,1,0,1,2,3]
FLIPS=[False,True,True,True,False,False,False,False]


def main():
    source=json.loads((ROOT/'source-map.json').read_text());poses=source['used'];ids={p:i for i,p in enumerate(poses)}
    split=runpy.run_path(str(PROJECT/'ArtExperiments/TrollHD/FullSheet-v1/pack.py'))['split'];cells={}
    for batch in source['batches']:
        grid=split(ROOT/'raw'/batch['file'])[0]
        cells.update({p:grid[i//5,i%5]for i,p in enumerate(batch['poses'])})
    classic=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_19.png').convert('RGBA')
    native=Image.open(PROJECT.parent/'extracted_assets/rom_monster_sprites/25_Baloon.png').convert('RGBA')
    def box(p):return native.crop((p%16*128,p//16*128,(p%16+1)*128,(p//16+1)*128)).getchannel('A').getbbox()
    (ROOT/'frames').mkdir(exist_ok=True);frames={};atlas=Image.new('RGBA',(3840,3456));rects=[]
    for i,p in enumerate(poses):
        d=p//4 if p<20 else (p-20)//4 if p<40 else (p-57)//10 if p<105 else (p-106)//2 if p<115 else (p-117)//3 if p<130 else (p-130)//3
        b=box(d*4) if p in (120,123) else box(p);anchor=box(d*4);im=cells[p];cb=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();im=im.crop(cb)
        height=(b[3]-b[1])*6;scale=min(height/im.height,440/im.width,430/im.height);im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
        cx=256+((b[0]+b[2]-anchor[0]-anchor[2])/2)*6;x=round(cx-im.width/2);y=440+(b[3]-anchor[3])*6-im.height
        x=max(10,min(x,502-im.width));y=max(10,min(y,502-im.height))
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(im,(x,y));frame.save(ROOT/'frames'/f'Baloon_pose{p:03d}.png');frames[p]=frame
        pic=frame.resize((384,384),Image.Resampling.LANCZOS);atlas.alpha_composite(pic,(i%10*384,i//10*384))
        # Classic retail uses128px cells at64PPU,16px pivot.
        old=classic.crop((0,d*128,128,(d+1)*128)).getchannel('A').getbbox()
        ax=192-((old[0]+old[2])/2-64)*4.5;ay=330+(112-old[3])*4.5
        l,t,r,b=pic.getchannel('A').getbbox();l=max(0,min(l-2,int(ax)));t=max(0,min(t-2,int(ay)));r=min(384,max(r+2,int(np.ceil(ax))));b=min(384,max(b+2,int(np.ceil(ay))))
        rects.append(dict(x=i%10*384+l,y=3456-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    # Pad the final row with valid duplicate cels, never blank sprites.
    for i in range(85,90):
        atlas.alpha_composite(frames[0].resize((384,384),Image.Resampling.LANCZOS),(i%10*384,i//10*384))
        rect=dict(rects[0]);rect['x']+=i%10*384;rect['y']-=i//10*384;rects.append(rect)
    layout=dict(cellSize=384,columns=10,rows=9,ticksPerSecond=60,pixelsPerUnit=288,flipX=FLIPS,frameRects=rects,actions=[])
    for name,rows in source['actions'].items():layout['actions'].append(dict(name=name,directions=[dict(frames=[ids[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    OUT.mkdir(exist_ok=True);atlas.save(OUT/'Baloon.png');(OUT/'Baloon.json').write_text(json.dumps(layout,indent=2));atlas.save(ROOT/'Baloon-HD-complete.png');(ROOT/'Baloon-HD-complete.json').write_text(json.dumps(layout,indent=2))
    # Native Baloon species25: gold2..7 and red sac8..13; neutral eye/teeth1,14 stay fixed.
    palette=variants.entry(25);ramps=[list(range(2,8)),list(range(8,14))]
    mask=variants.build_mask(atlas,palette,ramps)
    # The red dome's orange highlights overlap the gold hue band. Identify the
    # wide gold rim per cel; everything above it belongs to the red sac ramp.
    ma=np.array(mask);aa=np.array(atlas)
    for i in range(90):
        x,y=i%10*384,i//10*384
        m=ma[y:y+384,x:x+384];a=aa[y:y+384,x:x+384]
        opaque=a[:,:,3]>=128;ys,xs=np.where(opaque)
        top,bottom=ys.min(),ys.max()+1
        rgb=a[:,:,:3].astype(float);mx=rgb.max(-1);mn=rgb.min(-1);delta=np.maximum(mx-mn,1e-6)
        red,green,blue=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2]
        hue=np.where(mx==red,((green-blue)/delta)%6,np.where(mx==green,(blue-red)/delta+2,(red-green)/delta+4))/6
        sat=(mx-mn)/np.maximum(mx,1e-6)
        gold=(hue>.085)&(hue<.18)&(sat>.35)&opaque
        counts=gold.sum(axis=1);counts[top+int((bottom-top)*.62):]=0
        peak=int(counts.argmax());wide=counts>=counts[peak]*.5
        band=peak
        while band>top and wide[band-1]:band-=1
        # Keep neutral eye-white-style shine unmasked only when truly grey.
        chroma=(a[:,:,:3].max(axis=2).astype(int)-a[:,:,:3].min(axis=2))>10
        region=(np.arange(384)[:,None]<band)&opaque&chroma
        m[region,0]=0;m[region,1]=255
    mask=Image.fromarray(ma);mask.save(OUT/'Baloon_VariantMask.png');preview=Image.new('RGBA',(1024,256),(37,41,49,255))
    for c,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,ramps,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUT/f'Baloon_Lut_{v}.png');im=frames[0].resize((256,256));ma=mask.crop((0,0,384,384)).resize((256,256));preview.alpha_composite(variants.recolor(im,ma,lut),(c*256,0))
    dest=PROJECT/'Validation/BaloonHD';dest.mkdir(exist_ok=True);preview.save(dest/'variants-preview.png')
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
    gif[0].save(ROOT/'Baloon-all-actions.gif',save_all=True,append_images=gif[1:],duration=90,loop=0,disposal=2)
    with zipfile.ZipFile(ROOT/'Baloon-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
        for f in [*ROOT.glob('Baloon-*.png'),*ROOT.glob('Baloon-*.json'),*ROOT.glob('*.gif'),ROOT/'source-map.json',*ROOT.glob('*.md'),*sorted((ROOT/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(ROOT)))
    print('Baloon85poses/7actions8directions installed;2nativepalette ramps.')


if __name__=='__main__':main()
