"""Pack special slot attendant with native128px-bank pivot at sixfold density."""
from pathlib import Path
import json,sys,shutil,hashlib
from PIL import Image
import numpy as np
from install_patty_hd import split
p=Path(__file__).resolve().parents[1];r=p/'ArtExperiments/Resident_SlotAttendantHD/FullSheet-v1';src=Path(sys.argv[1]);a=np.array(Image.open(src).convert('RGBA'));a[a[:,:,3]<200]=0;Image.fromarray(a).save(r/'prepared-source.png');grid,_=split(r/'prepared-source.png',3,6,15)
n=p/'Assets/AzureDreams/Resources/Town/Residents';o=p/'Assets/AzureDreams/Resources/Reimagined/Town/Residents';native=json.loads((n/'SlotAttendant.json').read_text());im=Image.open(n/'SlotAttendant.png');atlas=Image.new('RGBA',(3456,864));(r/'frames').mkdir(exist_ok=True)
for f in range(15):
 b=im.crop((f%8*128,f//8*128,f%8*128+128,f//8*128+128)).getbbox();ref=grid[0,2];pic=grid[f//6,f%6];w=(b[2]-b[0])*6;h=(b[3]-b[1])*6;pic=pic.resize((w,h),Image.Resampling.LANCZOS);x=round((b[0]+b[2])*3-168-w/2);y=b[3]*6-240-h;assert min(x,y)>=0 and x+w<432 and y+h<432,(f,x,y,w,h);cel=Image.new('RGBA',(432,432));cel.alpha_composite(pic,(x,y));cel.save(r/'frames'/f'Resident_SlotAttendant_pose{f:03d}.png');atlas.alpha_composite(cel,(f%8*432,f//8*432))
hd=dict(native);hd.update(cellSize=432,columns=8,pivotX=.5,pivotY=1-360/432,pixelsPerUnitScale=6);atlas.save(o/'SlotAttendant.png');(o/'SlotAttendant.json').write_text(json.dumps(hd,indent=2));shutil.copyfile(src,r/'accepted-generation.png');(r/'source-hashes.json').write_text(json.dumps({str(n/f'SlotAttendant.{e}'):hashlib.sha256((n/f'SlotAttendant.{e}').read_bytes()).hexdigest()for e in ['png','json']},indent=2));print('Slot installed')
