"""Split nine imagegen save badges and install transparent HD Resources overlays."""
from pathlib import Path
import json,hashlib
from PIL import Image
from install_patty_hd import split
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SaveIconsHD'
N=P/'Assets/AzureDreams/Sprites/UI/ADStateDisplay/save_icons'
O=P/'Assets/AzureDreams/Resources/Reimagined/UI/SaveIcons'
NAMES=['question_mark','nico','selfi','fur','vivian','cherrl','patty','mia','beldo']

def install():
    O.mkdir(parents=True,exist_ok=True)
    cells,reports=split(R/'SaveIcons-generated.png',3,3)
    summary=[]
    for i,name in enumerate(NAMES):
        pic=cells[i//3,i%3];scale=224/max(pic.size)
        pic=pic.resize((round(pic.width*scale),round(pic.height*scale)),Image.Resampling.LANCZOS)
        out=Image.new('RGBA',(256,256));out.alpha_composite(pic,((256-pic.width)//2,(256-pic.height)//2))
        out.save(O/f'{name}_save_icon.png')
        b=out.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        assert b and min(b[:2])>=12 and max(b[2:])<=244
        original=N/f'{name}_save_icon.png'
        summary.append(dict(index=i,name=name,bounds=b,original=str(original.relative_to(P)),originalSha=hashlib.sha256(original.read_bytes()).hexdigest()))
    (R/'manifest.json').write_text(json.dumps(dict(icons=summary,sourceCells=reports),indent=2))
    # Preview uses exactly the menu's25px scale, plus a larger presentation.
    preview=Image.new('RGB',(576,130),(28,44,68))
    for i,name in enumerate(NAMES):
        im=Image.open(O/f'{name}_save_icon.png');small=im.resize((25,25),Image.Resampling.LANCZOS);large=im.resize((60,60),Image.Resampling.LANCZOS)
        preview.paste(small,(i*64+19,12),small);preview.paste(large,(i*64+2,55),large)
    preview.save(R/'Menu-preview.png')
    print('9 HD save icons installed;256px alpha, Classic SHA recorded.')

if __name__=='__main__':install()
