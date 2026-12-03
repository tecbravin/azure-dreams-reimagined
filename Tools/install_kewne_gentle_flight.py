"""Register imagegen Kewne flight cels to fixed head/feet anchors and patch only HD locomotion."""
from pathlib import Path
import json, math, shutil, sys, hashlib
import numpy as np
from PIL import Image
from install_patty_hd import split
from normalize_kewne_hd import head_bounds

P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/KewneSpriteHD/GentleFlight-v3'
O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
V=P/'ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned/frames'

def foot(im):
    a=np.asarray(im);rgb=a[:,:,:3].astype(float)
    mask=(a[:,:,3]>127)&(rgb[:,:,0]>rgb[:,:,1]*1.12)&(rgb[:,:,1]>rgb[:,:,2]*1.4)
    yy,xx=np.where(mask)
    return int(yy.max())+1

def main(source):
    R.mkdir(parents=True,exist_ok=True)
    for ext in ('png','json'):
        backup=R/f'before.{ext}'
        if not backup.exists():shutil.copyfile(O/f'Kewne.{ext}',backup)
    shutil.copyfile(source,R/'generated.png')
    cells,_=split(R/'generated.png',5,4)
    atlas=Image.open(R/'before.png').convert('RGBA')
    data=json.loads((R/'before.json').read_text())
    records=[];frames=[]
    for d in range(5):
        reference=Image.open(V/f'Kewne_pose{d*8:03d}.png').convert('RGBA')
        rh=head_bounds(reference);rhy=(rh[1]+rh[3])/2
        for phase in range(4):
            im=cells[d,phase];h=head_bounds(im);cy=(h[1]+h[3])/2;cx=(h[0]+h[2])/2
            scale=(440-rhy)/(foot(im)-cy)
            frame=im.transform((512,512),Image.Transform.AFFINE,
                (1/scale,0,cx-256/scale,0,1/scale,cy-rhy/scale),Image.Resampling.BICUBIC)
            bounds=frame.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
            assert bounds and min(bounds[:2])>2 and max(bounds[2:])<510,(d,phase,bounds)
            frame.save(R/f'view{d}-phase{phase}.png');frames.append(frame)
            nh=head_bounds(frame)
            records.append(dict(view=d,phase=phase,head=nh,headCenter=[(nh[0]+nh[2])/2,(nh[1]+nh[3])/2],foot=foot(frame),bounds=bounds))
        # Lock the helmet width too: cleanup can slightly change its proportions between cels.
        target_width=min(head_bounds(frames[d*4+p])[2]-head_bounds(frames[d*4+p])[0] for p in range(4))
        for phase in range(4):
            index=d*4+phase;frame=frames[index];h=head_bounds(frame)
            for registration_pass in range(5):
                h=head_bounds(frame)
                sx=target_width/(h[2]-h[0]);cx=(h[0]+h[2])/2
                frame=frame.transform((512,512),Image.Transform.AFFINE,(1/sx,0,cx-256/sx,0,1,0),Image.Resampling.BICUBIC)
            frames[index]=frame;frame.save(R/f'view{d}-phase{phase}.png')
            h=head_bounds(frame)
            records[index].update(head=h,headCenter=[(h[0]+h[2])/2,(h[1]+h[3])/2],foot=foot(frame),bounds=frame.getbbox())
        for phase in range(8):
            index=d*8+phase;pic=frames[d*4+phase%4].resize((384,384),Image.Resampling.LANCZOS)
            r=data['frameRects'][index];col=index%10*384;row=index//10*384
            ax=r['x']-col+r['pivotX']*r['width'];ay=3840-r['y']-row-r['pivotY']*r['height']
            atlas.paste((0,0,0,0),(col,row,col+384,row+384));atlas.alpha_composite(pic,(col,row))
            l,t,rr,b=pic.getbbox();l=max(0,min(l-2,math.floor(ax)));t=max(0,min(t-2,math.floor(ay)))
            rr=min(384,max(rr+2,math.ceil(ax)));b=min(384,max(b+2,math.ceil(ay)))
            data['frameRects'][index]=dict(x=col+l,y=3840-(row+b),width=rr-l,height=b-t,pivotX=(ax-l)/(rr-l),pivotY=(b-ay)/(b-t))
    # Equal HD display weights make the gentle four-phase loop evenly paced.
    for action in data['actions']:
        if action['name'] in ('idle','walk'):
            for direction in action['directions']:direction['ticks']=[6]*len(direction['frames'])
    # Other actions and their atlas pixels remain exactly as installed.
    before=Image.open(R/'before.png').convert('RGBA')
    assert before.crop((0,1536,3840,3840)).tobytes()==atlas.crop((0,1536,3840,3840)).tobytes()
    atlas.save(O/'Kewne.png');(O/'Kewne.json').write_text(json.dumps(data,indent=2),encoding='utf8')
    atlas.save(R/'Kewne-HD-gentle-flight.png')
    (R/'registration.json').write_text(json.dumps(records,indent=2))
    measurements=[]
    for d in range(5):
        group=[r for r in records if r['view']==d]
        xs=[r['headCenter'][0] for r in group];ys=[r['headCenter'][1] for r in group]
        widths=[r['head'][2]-r['head'][0] for r in group]
        assert max(xs)-min(xs)<=2 and max(ys)-min(ys)<=2
        assert max(widths)/min(widths)<1.06
        measurements.append(dict(view=d,xDrift=max(xs)-min(xs),yDrift=max(ys)-min(ys),widthRatio=max(widths)/min(widths)))
    (R/'offline-result.json').write_text(json.dumps(dict(passed=True,views=measurements,other60FramesUnchanged=True),indent=2))
    previews=[]
    for phase in range(4):
        out=Image.new('RGB',(960,256),(42,46,54))
        for d in range(5):
            im=frames[d*4+phase].crop((128,224,384,480)).resize((192,192))
            out.paste(im,(d*192,32),im)
        previews.append(out)
    previews[0].save(R/'flight-preview.gif',save_all=True,append_images=previews[1:],duration=125,loop=0)
    previews[0].save(R/'preview.png')
    print(json.dumps(records))

if __name__=='__main__':main(sys.argv[1])
