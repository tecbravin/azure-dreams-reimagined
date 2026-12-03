"""Pack Mia's imagegen redraw with equal standing height, fixed feet and a restrained HD idle."""
from pathlib import Path
import json, shutil, hashlib
from PIL import Image, ImageOps
from install_patty_hd import split
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/MiaHD/StableAnimation-v2'
N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def install():
    (R/'frames').mkdir(exist_ok=True)
    cells,source_bounds=split(R/'Mia-generated-36poses.png',6,6,36)
    manifest=json.loads((R/'backup/mia.json').read_text())
    atlas=Image.new('RGBA',(3456,2160)); frames=[]; measures=[]
    for i in range(36):
        im=cells[i//6,i%6]
        # Technical atlas registration only; all artwork is generated, never painted here.
        h=264; w=round(im.width*h/im.height)
        im=im.resize((w,h),Image.Resampling.LANCZOS)
        cel=Image.new('RGBA',(432,432)); cel.alpha_composite(im,(216-w//2,294-h))
        cel.save(R/'frames'/f'Mia_pose{i:03d}.png')
        atlas.alpha_composite(cel,(i%8*432,i//8*432));frames.append(cel)
        b=cel.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        measures.append(dict(frame=i,bounds=b,height=b[3]-b[1],feet=b[3],centre=(b[0]+b[2])/2))
    # Preserve native actions/walk, but idle should only breathe/blink, not raise/drop an arm at 7.5 Hz.
    idle=next(c for c in manifest['clips'] if c['key']=='idle')
    for direction,seq in enumerate(idle['directions']):
        neutral=[1,0,1,2][direction];blink=[24,18,24,30][direction]
        seq['frames']=[neutral,neutral,blink,neutral]
        seq['ticks']=[80,80,8,80]
    # Avoid leftover calibration from another atlas version.
    manifest['frameScales']=[264/m['height'] for m in measures]
    manifest['framePivots']=[dict(x=m['centre']/432,y=(432-m['feet'])/432) for m in measures]
    atlas.save(R/'Mia-HD-stable.png');atlas.save(O/'mia.png')
    text=json.dumps(manifest,indent=2)
    (R/'Mia-HD-stable.json').write_text(text);(O/'mia.json').write_text(text)
    (R/'alignment.json').write_text(json.dumps(dict(source=source_bounds,packed=measures),indent=2))
    (R/'source-hashes.json').write_text(json.dumps({str(N/f'mia.{ext}'):hashlib.sha256((N/f'mia.{ext}').read_bytes()).hexdigest() for ext in ['png','json']},indent=2))
    for clipname in ['idle','walk']:
        clip=next(c for c in manifest['clips'] if c['key']==clipname);pics=[];dur=[]
        for phase in range(len(clip['directions'][0]['frames'])):
            strip=Image.new('RGB',(560,170),(35,40,48))
            for d,seq in enumerate(clip['directions']):
                cel=frames[seq['frames'][phase]].resize((140,140))
                if d==2:cel=ImageOps.mirror(cel)
                strip.paste(cel,(140*d,15),cel)
            pics.append(strip);dur.append(round(clip['directions'][0]['ticks'][phase]/60*1000))
        pics[0].save(R/f'Mia-{clipname}.gif',save_all=True,append_images=pics[1:],duration=dur,loop=0,disposal=2)
    print('Mia:36 poses, height spread',max(x['height'] for x in measures)-min(x['height'] for x in measures),'feet spread',max(x['feet'] for x in measures)-min(x['feet'] for x in measures))

if __name__=='__main__':install()
