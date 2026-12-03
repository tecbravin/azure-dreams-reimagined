"""Install approved/generated Manoeva poses and three native palette regions."""
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image
import build_monster_hd_variants as variants

PROJECT=Path(__file__).resolve().parents[1]
SOURCE=PROJECT/'ArtExperiments/ManoevaHD/FullSheet-v1'
OUTPUT=PROJECT/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
RAMPS=[list(range(1,9)),list(range(9,14)),[14,15]]
VIEWS=[4,3,2,1,0,1,2,3]


def make_mask(atlas):
    a=np.asarray(atlas).astype(np.float32);rgb=a[...,:3]/255
    hi,lo=rgb.max(-1),rgb.min(-1);d=np.maximum(hi-lo,1e-6);sat=(hi-lo)/np.maximum(hi,1e-6)
    r,g,b=rgb[...,0],rgb[...,1],rgb[...,2]
    hue=np.where(hi==r,((g-b)/d)%6,np.where(hi==g,(b-r)/d+2,(r-g)/d+4))/6
    gold=np.clip((hue-.035)/.025,0,1)*np.clip((.22-hue)/.035,0,1)*np.clip((sat-.08)/.12,0,1)
    eye=np.clip((hue-.45)/.08,0,1)*np.clip((.81-hue)/.08,0,1)*np.clip((sat-.045)/.10,0,1)
    accent=np.maximum(np.clip((.065-hue)/.035,0,1),np.clip((hue-.80)/.08,0,1))*np.clip((sat-.20)/.15,0,1)
    out=np.zeros_like(a);out[...,0]=gold*255;out[...,1]=eye*255;out[...,2]=accent*255;out[...,3]=a[...,3]
    return Image.fromarray(out.clip(0,255).astype(np.uint8))


def main():
    OUTPUT.mkdir(parents=True,exist_ok=True)
    source=json.loads((SOURCE/'source-map.json').read_text());poses=source['used'];indices={p:i for i,p in enumerate(poses)}
    original=Image.open(PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions/monster_1e.png').convert('RGBA')
    size=original.height//5;anchors=[]
    for d in range(5):
        b=original.crop((0,d*size,size,(d+1)*size)).getchannel('A').getbbox()
        # Match Classic's opaque-foot height and body centre, not just the
        # bank's internal origin. Its128px retail cel has a16px pivot.
        foot=size-b[3]-(size-96)/2
        centre=(b[0]+b[2])/2-size/2
        anchors.append((192-centre*4.5,330+foot*4.5))
    atlas=Image.new('RGBA',(3840,3456));rects=[]
    for i in range(90):
        p=poses[i]if i<len(poses)else poses[0]
        d=p//3 if p<15 else (p-15)//4 if p<35 else (p-35)//4 if p<55 else (p-55)//3 if p<70 else (p-160)//3
        ax,ay=anchors[d]
        im=Image.open(SOURCE/'frames'/f'Manoeva_pose{p:03d}.png').convert('RGBA').resize((384,384),Image.Resampling.LANCZOS)
        atlas.alpha_composite(im,(i%10*384,i//10*384));l,t,r,b=im.getchannel('A').getbbox()
        l=max(0,min(l-2,math.floor(ax)));t=max(0,min(t-2,math.floor(ay)));r=min(384,max(r+2,math.ceil(ax)));b=min(384,max(b+2,math.ceil(ay)))
        rects.append(dict(x=i%10*384+l,y=3456-(i//10*384+b),width=r-l,height=b-t,pivotX=(ax-l)/(r-l),pivotY=(b-ay)/(b-t)))
    layout=dict(cellSize=384,columns=10,rows=9,ticksPerSecond=60,pixelsPerUnit=288,flipX=[False,True,True,True,False,False,False,False],frameRects=rects,actions=[])
    for name,rows in source['actions'].items():
        layout['actions'].append(dict(name=name,directions=[dict(frames=[indices[e['frame']]for e in rows[d]],ticks=[e['ticks']for e in rows[d]])for d in VIEWS]))
    atlas.save(OUTPUT/'Manoeva.png');(OUTPUT/'Manoeva.json').write_text(json.dumps(layout,indent=2))
    mask=make_mask(atlas);mask.save(OUTPUT/'Manoeva_VariantMask.png')
    palette=variants.entry(30);preview=Image.new('RGBA',(4*256,256),(37,41,49,255))
    for col,v in enumerate(variants.VARIANTS):
        lut=variants.build_lut(palette,RAMPS,v);Image.fromarray(lut.clip(0,255).astype(np.uint8)).save(OUTPUT/f'Manoeva_Lut_{v}.png')
        im=atlas.crop((0,0,384,384)).resize((256,256),Image.Resampling.LANCZOS);m=mask.crop((0,0,384,384)).resize((256,256),Image.Resampling.LANCZOS)
        preview.alpha_composite(variants.recolor(im,m,lut),(col*256,0))
    dest=PROJECT/'Validation/ManoevaHD';dest.mkdir(exist_ok=True)
    preview.save(dest/'variants-preview.png')
    (dest/'install-result.json').write_text(json.dumps(dict(species=30,poses=85,sprites=90,padding=5,ppu=288,ramps=RAMPS),indent=2))
    print('Installed85poses+5padding,7actions8directions,three palette regions.')


if __name__=='__main__':main()
