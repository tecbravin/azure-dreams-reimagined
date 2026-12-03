"""Register imagegen walking cels to a fixed floor/head scale; preserve all other Vivian art."""
from pathlib import Path
from collections import deque
import hashlib
import json
import sys
import numpy as np
from PIL import Image, ImageFilter, ImageDraw, ImageOps

P = Path(__file__).resolve().parents[1]
R = P/'ArtExperiments/VivianHD/WalkGrounded-v3'
O = P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
SIZE = 432
BASELINE = 330


def rect(frame):
    return (frame%8*SIZE, frame//8*SIZE, frame%8*SIZE+SIZE, frame//8*SIZE+SIZE)


def alpha_bounds(image):
    return image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()


def clean_cell(image):
    """Remove disconnected matte speckles, retaining source edge antialiasing."""
    a = np.asarray(image)[:, :, 3]
    visited = np.zeros(a.shape, bool)
    largest = []
    for y, x in zip(*np.where(a >= 128)):
        if visited[y, x]: continue
        queue = deque([(int(y), int(x))]); visited[y, x] = True; group = []
        while queue:
            yy, xx = queue.popleft(); group.append((yy, xx))
            for dy, dx in ((-1,0),(1,0),(0,-1),(0,1),(-1,-1),(-1,1),(1,-1),(1,1)):
                ny, nx = yy+dy, xx+dx
                if 0 <= ny < a.shape[0] and 0 <= nx < a.shape[1] and not visited[ny,nx] and a[ny,nx] >= 128:
                    visited[ny,nx] = True; queue.append((ny,nx))
        if len(group) > len(largest): largest = group
    mask = np.zeros(a.shape, np.uint8)
    for y,x in largest: mask[y,x] = 255
    mask = np.asarray(Image.fromarray(mask).filter(ImageFilter.MaxFilter(5)))
    out = np.asarray(image).copy(); out[:,:,3] = np.minimum(out[:,:,3],mask)
    result = Image.fromarray(out)
    return result.crop(alpha_bounds(result))


def hair(image):
    a = np.asarray(image); c = a[:,:,:3].astype(float)
    mask = (a[:,:,3] >= 128)&(c[:,:,0] > c[:,:,1]*1.25)&(c[:,:,2] > c[:,:,1]*1.1)
    mask[int(image.height*.48):] = False
    yy, xx = np.where(mask)
    if len(xx) < 100: raise ValueError('No pink hair')
    return int(xx.min()), int(xx.max()+1)


def install():
    atlas = Image.open(R/'backup/vivian.png').convert('RGBA')
    manifest = json.loads((R/'backup/vivian.json').read_text())
    source = Image.open(R/'Walking-generated.png').convert('RGBA')
    contacts = Image.open(R/'Contacts-generated.png').convert('RGBA')
    records = []
    (R/'frames').mkdir(exist_ok=True)
    for row, rest in enumerate([18,23,28]):
        base = atlas.crop(rect(rest)); left,right = hair(base)
        head_width = right-left
        bb = alpha_bounds(base); body_height = bb[3]-bb[1]
        for column in range(5):
            f = 3+row*5+column
            box = (round(column*source.width/5),round(row*source.height/3),
                   round((column+1)*source.width/5),round((row+1)*source.height/3))
            cel = clean_cell(source.crop(box))
            hl,hr = hair(cel); scale = head_width/(hr-hl)
            cel = cel.resize((round(cel.width*scale),body_height),Image.Resampling.LANCZOS)
            hl,hr = hair(cel); b = alpha_bounds(cel)
            x = round(SIZE/2-(hl+hr)/2); y = BASELINE-b[3]
            if min(x,y)<8 or x+cel.width>SIZE-8: raise ValueError((f,x,y,cel.size))
            frame = Image.new('RGBA',(SIZE,SIZE));frame.alpha_composite(cel,(x,y))
            if row in (0,2) and column in (0,4):
                # Register the refined contact artwork, then assemble only its lower
                # body layer. Head, expression and torso remain the first sheet's pixels.
                ci = (0 if row==0 else 2)+(0 if column==0 else 1)
                box2 = (round(ci%2*contacts.width/2),round(ci//2*contacts.height/2),
                        round((ci%2+1)*contacts.width/2),round((ci//2+1)*contacts.height/2))
                contact = clean_cell(contacts.crop(box2));cl,cr=hair(contact)
                contact=contact.resize((round(contact.width*head_width/(cr-cl)),body_height),Image.Resampling.LANCZOS)
                cl,cr=hair(contact);cb=alpha_bounds(contact)
                registered=Image.new('RGBA',(SIZE,SIZE))
                registered.alpha_composite(contact,(round(SIZE/2-(cl+cr)/2),BASELINE-cb[3]))
                cut=245 if row==0 else 272
                patch=registered.crop((0,cut,SIZE,SIZE));mask=np.full((SIZE-cut,SIZE),255,np.uint8)
                mask[:6]=np.arange(6,dtype=np.uint8)[:,None]*51
                frame.paste(patch,(0,cut),Image.fromarray(mask))
            atlas.paste(frame,(f%8*SIZE,f//8*SIZE))
            frame.save(R/'frames'/f'Vivian_walk{f:02d}.png')
            bounds = alpha_bounds(frame)
            records.append(dict(frame=f,view=row,phase=column,sourceBox=box,bounds=bounds,hairWidth=hr-hl,
                                bodyHeight=bounds[3]-bounds[1],
                                floorOffset=(BASELINE-bounds[3])/160))
    atlas.save(O/'vivian.png');atlas.save(R/'Vivian-grounded-walk.png')
    # JSON, including FootTap idle and native clip timing, remains byte-for-byte identical.
    (O/'vivian.json').write_bytes((R/'backup/vivian.json').read_bytes())
    (R/'alignment.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    verify()
    preview(atlas,manifest)


def preview(atlas,manifest):
    images=[]
    for phase in range(8):
        canvas=Image.new('RGB',(864,280),(34,40,48));draw=ImageDraw.Draw(canvas)
        for d in range(4):
            f=manifest['clips'][1]['directions'][d]['frames'][phase]
            pic=atlas.crop(rect(f)).resize((216,216),Image.Resampling.LANCZOS)
            if d==2:pic=ImageOps.mirror(pic)
            draw.line((d*216,237,d*216+215,237),fill=(110,125,138))
            canvas.paste(pic,(d*216,72),pic)
        images.append(canvas)
    images[0].save(R/'Vivian-walk.gif',save_all=True,append_images=images[1:],duration=100,loop=0,disposal=2)
    images[0].save(R/'preview.png')


def verify():
    old=Image.open(R/'backup/vivian.png').convert('RGBA');atlas=Image.open(O/'vivian.png').convert('RGBA')
    assert atlas.size == old.size == (3456,2160)
    assert (O/'vivian.json').read_bytes() == (R/'backup/vivian.json').read_bytes()
    records=json.loads((R/'alignment.json').read_text())
    for view in range(3):
        heights = [row['bodyHeight'] for row in records if row['view']==view]
        assert max(heights)-min(heights) <= 1
    for f in range(39):
        before,after=old.crop(rect(f)),atlas.crop(rect(f))
        if 3<=f<=17:
            b=alpha_bounds(after);assert b[3]==BASELINE,(f,b)
        else:assert before.tobytes()==after.tobytes(),f
    native=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
    contacts=[]
    for f in [3,7,13,17]:
        a=np.asarray(atlas.crop(rect(f)));rgb=a[:,:,:3].astype(float)
        boots=(a[:,:,3]>=128)&(rgb[:,:,2]>rgb[:,:,0]*.9)&(rgb[:,:,2]>rgb[:,:,1]*1.15)
        boots[:310]=False
        yy,xx=np.where(boots)
        contacts.append(dict(frame=f,lowBootCenterX=float(xx.mean()),pixels=len(xx)))
    for left,right in [(contacts[0],contacts[1]),(contacts[2],contacts[3])]:
        assert left['lowBootCenterX']<211 and right['lowBootCenterX']>221
    (R/'alternating-contacts.json').write_text(json.dumps(contacts,indent=2),encoding='utf-8')
    checks=dict(walkPoses=15,unchangedOtherPoses=24,baseline=BASELINE,maxFloorOffset=0,
                clipsAndJsonUnchanged=True,originalHashes={ext:hashlib.sha256((native/f'vivian.{ext}').read_bytes()).hexdigest() for ext in ['png','json']},
                frames=records)
    (R/'validation.json').write_text(json.dumps(checks,indent=2),encoding='utf-8')
    print('Vivian:15 walk poses grounded,24 other poses and all JSON preserved.')


if __name__=='__main__':
    verify() if '--check' in sys.argv else install()
