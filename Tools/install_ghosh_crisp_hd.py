"""Pack crisp imagegen Ghosh views, registering body height and feet across 45 native poses."""
from pathlib import Path
import json, hashlib
from PIL import Image, ImageOps
from install_patty_hd import split
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/GhoshHD/CrispSprites-v2'
N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def install():
    grids=[split(R/'raw'/f'view{i}.png',3,3)[0] for i in range(5)]
    gestures=split(R/'raw/view5.png',2,6)[0]
    manifest=json.loads((R/'backup/gosh.json').read_text())
    atlas=Image.new('RGBA',(3456,2592)); frames=[]; measures=[]
    (R/'frames').mkdir(exist_ok=True)
    for i in range(45):
        im=grids[i//7][(i%7)//3,i%7%3] if i<35 else gestures[(i-35)//5,(i-35)%5]
        # Technical crop/resampling only. Generated artwork is never repainted.
        h=278; w=round(im.width*h/im.height)
        if w>400: raise ValueError(f'Pose too wide: {i}')
        im=im.resize((w,h),Image.Resampling.LANCZOS)
        cel=Image.new('RGBA',(432,432));cel.alpha_composite(im,(216-w//2,328-h))
        b=cel.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        measures.append(dict(frame=i,bounds=b,height=b[3]-b[1],feet=b[3],centre=(b[0]+b[2])/2))
        cel.save(R/'frames'/f'Ghosh_pose{i:03d}.png');frames.append(cel)
        atlas.alpha_composite(cel,(i%8*432,i//8*432))
    # Subpixel metadata removes the remaining rounding drift without changing native cadence.
    manifest['frameScales']=[278/m['height'] for m in measures]
    manifest['framePivots']=[dict(x=m['centre']/432,y=(432-m['feet']-8/manifest['frameScales'][i])/432) for i,m in enumerate(measures)]
    atlas.save(R/'Ghosh-HD-crisp.png');atlas.save(O/'gosh.png')
    text=json.dumps(manifest,indent=2)
    (R/'Ghosh-HD-crisp.json').write_text(text);(O/'gosh.json').write_text(text)
    (R/'alignment.json').write_text(json.dumps(measures,indent=2))
    (R/'source-hashes.json').write_text(json.dumps({str(N/f'gosh.{e}'):hashlib.sha256((N/f'gosh.{e}').read_bytes()).hexdigest() for e in ['png','json']},indent=2))
    for key in ['idle','walk']:
        clip=next(c for c in manifest['clips'] if c['key']==key);pics=[]
        for phase in range(len(clip['directions'][0]['frames'])):
            strip=Image.new('RGB',(1120,170),(35,40,48))
            for d,seq in enumerate(clip['directions']):
                cel=frames[seq['frames'][phase]].resize((140,140))
                if 3<=d<=5:cel=ImageOps.mirror(cel)
                strip.paste(cel,(140*d,15),cel)
            pics.append(strip)
        pics[0].save(R/f'Ghosh-{key}.gif',save_all=True,append_images=pics[1:],duration=[round(t/60*1000) for t in clip['directions'][0]['ticks']],loop=0,disposal=2)
    print('Ghosh45 poses installed; native12clips/8directions retained; consistent278px body and feet.')

if __name__=='__main__':install()
