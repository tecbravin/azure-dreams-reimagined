"""Register the owner-approved left/front head across Patty's locomotion and idle cels."""
from pathlib import Path
import hashlib,json,sys
import numpy as np
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/PattyHD/StableFrontHair-v2'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
FRAMES=[0,1,2,3,4,5,6,21,22]
EYES=(188,105,236,132)

def rect(f):return(f%8*432,f//8*432,f%8*432+432,f//8*432+432)

def build():
    atlas=Image.open(R/'backup/paty.png').convert('RGBA')
    data=json.loads((R/'backup/paty.json').read_text())
    approved=atlas.crop(rect(3));head=Image.new('RGBA',(432,432));head.paste(approved.crop((0,0,432,152)),(0,0))
    generated=Image.open(R/'Blink-generated.png').convert('RGBA')
    generated=generated.crop(generated.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()).resize((114,131),Image.Resampling.LANCZOS)
    registered=Image.new('RGBA',(432,432));registered.alpha_composite(generated,(162,21))
    closed=head.copy();patch=registered.crop(EYES)
    mask=np.full((EYES[3]-EYES[1],EYES[2]-EYES[0]),255,np.uint8)
    for i in range(3):
        v=i*85;mask[i,:]=v;mask[-i-1,:]=v;mask[:,i]=np.minimum(mask[:,i],v);mask[:,-i-1]=np.minimum(mask[:,-i-1],v)
    closed.paste(patch,EYES[:2],Image.fromarray(mask))
    records=[]
    for f in FRAMES:
        if f==3:continue # Approved cel remains byte-for-byte identical.
        before=atlas.crop(rect(f));scale=data['frameScales'][f];pivot=data['framePivots'][f]['y']
        # Register in rendered-pixel coordinates, respecting the existing per-cel PPU/pivot calibration.
        matrix=(scale,0,216*(1-scale),0,scale,324-(432-pivot*432)*scale)
        source=closed if f==22 else head
        aligned=source.transform((432,432),Image.Transform.AFFINE,matrix,Image.Resampling.BICUBIC)
        cut=round(432-pivot*432-(324-152)/scale)
        region=aligned.crop((0,0,432,cut));blend=np.full((cut,432),255,np.uint8)
        for i in range(3):blend[-1-i]=i*85
        before.paste(region,(0,0),Image.fromarray(blend));atlas.paste(before,(f%8*432,f//8*432))
        records.append(dict(frame=f,scale=scale,cut=cut,matrix=matrix,blink=f==22))
    atlas.save(O/'paty.png');atlas.save(R/'Patty-stable-front.png')
    (R/'registration.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    verify();preview(atlas,data)

def verify():
    old=Image.open(R/'backup/paty.png').convert('RGBA');now=Image.open(O/'paty.png').convert('RGBA')
    assert old.size==now.size==(3456,2160)
    assert (O/'paty.json').read_bytes()==(R/'backup/paty.json').read_bytes()
    records=json.loads((R/'registration.json').read_text());cuts={r['frame']:r['cut'] for r in records}
    for f in range(36):
        a,b=old.crop(rect(f)),now.crop(rect(f))
        if f not in cuts:assert a.tobytes()==b.tobytes(),f
        else:assert a.crop((0,cuts[f],432,432)).tobytes()==b.crop((0,cuts[f],432,432)).tobytes(),f
    native=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
    report=dict(changedFrames=sorted(cuts),approvedFrame=3,approvedUnchanged=True,otherFramesUnchanged=28,
                bodiesBelowNeckUnchanged=True,jsonAndCalibrationUnchanged=True,
                originalHashes={ext:hashlib.sha256((native/f'paty.{ext}').read_bytes()).hexdigest()for ext in ['png','json']})
    (R/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('Patty: approved left head preserved;8front cels stabilized;28other cels/body/metadata intact.')

def preview(atlas,data):
    images=[]
    for f in [3,21,22,21]:
        im=atlas.crop(rect(f)).resize((432,432));background=Image.new('RGB',(432,432),(35,42,52));background.paste(im,(0,0),im);images.append(background)
    images[0].save(R/'Patty-idle.gif',save_all=True,append_images=images[1:],duration=[1000,70,130,70],loop=0,disposal=2)
    contact=Image.new('RGB',(432*3,432),(35,42,52))
    for i,f in enumerate([3,21,22]):
        im=atlas.crop(rect(f));contact.paste(im,(i*432,0),im)
    contact.save(R/'after.png')

if __name__=='__main__':verify() if '--check' in sys.argv else build()
