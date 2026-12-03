"""Install native shirt and screenshot-reconstructed counter, plus imagegen HD overlays.

The shirt is extracted from town object chain 0x800F8F08. Counter geometry/texture
are reconstructed from the owner's original-game reference, not a recovered mesh.
"""
from pathlib import Path
import hashlib,json,shutil
from PIL import Image
import numpy as np
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/TshirtStallHD';R=P/'Assets/AzureDreams/Resources'
def main():
    native=R/'Town/Retail/TshirtStall';hd=R/'Reimagined/Town/Retail/TshirtStall'
    native.mkdir(parents=True,exist_ok=True);hd.mkdir(parents=True,exist_ok=True)
    source=P.parent/'extracted_assets/town_objects/obj_f8f08.png';shutil.copy2(source,native/'Shirt.png')
    ref=Image.open(A/'original-reference.png').convert('RGB')
    ref.crop((74,244,350,330)).resize((96,32),Image.Resampling.NEAREST).save(native/'CounterFront.png')
    ref.crop((181,222,224,236)).resize((32,16),Image.Resampling.NEAREST).save(native/'CounterTimber.png')
    shirt=Image.open(A/'shirt-hd-generated.png').convert('RGBA')
    # Register the generated silhouette to the native rectangle; preserve generated alpha.
    bounds=Image.fromarray((np.array(shirt.getchannel('A'))>16).astype('uint8')*255).getbbox()
    rect=Image.open(source).convert('RGBA').getbbox();canvas=Image.new('RGBA',(512,512))
    nw,nh=Image.open(source).size
    box=tuple(round(v*512/(nw if i%2==0 else nh))for i,v in enumerate(rect))
    canvas.paste(shirt.crop(bounds).resize((box[2]-box[0],box[3]-box[1]),Image.Resampling.LANCZOS),box[:2]);canvas.save(hd/'Shirt.png')
    counter=Image.open(A/'counter-hd-generated.png').convert('RGB');w,h=counter.size
    counter.crop((0,0,w,h//2)).resize((1024,512),Image.Resampling.LANCZOS).save(hd/'CounterFront.png')
    counter.crop((0,h//2,w,h)).resize((512,256),Image.Resampling.LANCZOS).save(hd/'CounterTimber.png')
    files=[dict(path=f.relative_to(P).as_posix(),sha256=hashlib.sha256(f.read_bytes()).hexdigest(),size=list(Image.open(f).size))for folder in(native,hd)for f in sorted(folder.glob('*.png'))]
    (A/'installed-manifest.json').write_text(json.dumps(dict(nativeShirtSource=str(source),nativeShirtSha256=hashlib.sha256(source.read_bytes()).hexdigest(),counterReconstructed=True,shirtPrint='Koh facing forward; approved portrait reference',files=files),indent=2));print('installed',len(files))
if __name__=='__main__':main()
