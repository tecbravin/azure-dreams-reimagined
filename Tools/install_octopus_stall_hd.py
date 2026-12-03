"""Reconstruct Shin's captured kiosk textures and install imagegen HD counterparts.

The supplied retail screenshot is the source for Classic crops; the extracted
red f8f14/f8f20 objects do not match the displayed green trays reliably.
"""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image,ImageDraw
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/OctopusStallHD';R=P/'Assets/AzureDreams/Resources'
def main():
    classic=R/'Town/Retail/OctopusStall';hd=R/'Reimagined/Town/Retail/OctopusStall'
    for folder in(classic,hd):folder.mkdir(parents=True,exist_ok=True)
    ref=Image.open(A/'original-reference.png').convert('RGBA')
    crops={'CounterFront':((247,578,624,670),(96,32)),'CounterTimber':((255,540,626,564),(64,8)),'Fascia':((44,74,694,245),(128,32)),'Wall':((59,263,247,543),(32,64)),'Timber':((62,402,84,533),(16,32))}
    for name,(box,size)in crops.items():ref.crop(box).resize(size,Image.Resampling.NEAREST).save(classic/(name+'.png'))
    mask=Image.new('L',ref.size);ImageDraw.Draw(mask).polygon([(289,480),(323,454),(342,458),(382,499),(348,533),(313,511)],fill=255)
    food=ref.copy();food.putalpha(mask);food.crop((282,450,386,536)).resize((36,30),Image.Resampling.NEAREST).save(classic/'Food.png')
    food=Image.open(A/'food-hd-generated.png').convert('RGBA');box=Image.fromarray((np.asarray(food.getchannel('A'))>16).astype('uint8')*255).getbbox();canvas=Image.new('RGBA',(512,432));body=food.crop(box);body.thumbnail((480,400),Image.Resampling.LANCZOS);canvas.paste(body,((512-body.width)//2,(432-body.height)//2));canvas.save(hd/'Food.png')
    art=Image.open(A/'facade-hd-generated.png').convert('RGB');w,h=art.size
    for name,box,size in [('Fascia',(0,0,w,h//2),(1024,256)),('Wall',(0,h//2,w//2,h),(512,512)),('Timber',(w//2,h//2,w,h),(512,512))]:art.crop(box).resize(size,Image.Resampling.LANCZOS).save(hd/(name+'.png'))
    # The two souvenir vendors share the same reference-backed timber counter style.
    for name in('CounterFront','CounterTimber'):shutil.copy2(R/'Reimagined/Town/Retail/TshirtStall'/(name+'.png'),hd/(name+'.png'))
    files=[dict(path=f.relative_to(P).as_posix(),size=list(Image.open(f).size),sha256=hashlib.sha256(f.read_bytes()).hexdigest())for folder in(classic,hd)for f in sorted(folder.glob('*.png'))]
    (A/'installed-manifest.json').write_text(json.dumps(dict(reconstructedFromUserCapture=True,crops=crops,foodPolygon=[[289,480],[323,454],[342,458],[382,499],[348,533],[313,511]],files=files),indent=2));print('installed',len(files))
if __name__=='__main__':main()
