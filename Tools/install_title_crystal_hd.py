"""Technically register fourteen imagegen title-crystal cels into the existing7x2 UV layout."""
from pathlib import Path
import json,hashlib
from PIL import Image
from install_vivian_grounded_walk import clean_cell
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/TitleCrystalHD'
N=P/'Assets/AzureDreams/Resources/Title/RetailEffects/Crystals.png'
O=P/'Assets/AzureDreams/Resources/Reimagined/Title/RetailEffects/Crystals.png'

def install():
    native=Image.open(N).convert('RGBA');source=Image.open(R/'Crystals-generated.png').convert('RGBA')
    atlas=Image.new('RGBA',(3584,1024));records=[];frames={}
    for row in range(2):
        for col in range(7):
            raw=source.crop((round(col*source.width/7),round(row*source.height/2),round((col+1)*source.width/7),round((row+1)*source.height/2)))
            cel=clean_cell(raw)
            old=native.crop((col*64,row*64,col*64+64,row*64+64));b=old.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
            cel=cel.resize(((b[2]-b[0])*8,(b[3]-b[1])*8),Image.Resampling.LANCZOS)
            frame=Image.new('RGBA',(512,512));frame.alpha_composite(cel,(b[0]*8,b[1]*8));frames[row,col]=frame
            atlas.alpha_composite(frame,(col*512,row*512))
            records.append(dict(row=row,frame=col,nativeBounds=b,hdBounds=frame.getbbox()))
    O.parent.mkdir(parents=True,exist_ok=True);atlas.save(O);atlas.save(R/'Crystals-HD.png')
    assert atlas.size==(native.width*8,native.height*8)
    gif=[]
    for f in range(7):
        canvas=Image.new('RGB',(256,128),(20,40,70))
        for row in range(2):
            im=frames[row,f].resize((384,384),Image.Resampling.LANCZOS)
            canvas.paste(im,(row*128-128,-128),im)
        gif.append(canvas)
    gif[0].save(R/'Crystals-preview.gif',save_all=True,append_images=gif[1:],duration=67,loop=0,disposal=2)
    (R/'manifest.json').write_text(json.dumps(dict(frames=records,classicSha256=hashlib.sha256(N.read_bytes()).hexdigest(),nativeTicks=[4]*7),indent=2),encoding='utf-8')
    print('14crystalcels packed3584x1024;nativeUVbounds/timing/Classic preserved.')

if __name__=='__main__':install()
