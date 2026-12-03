"""Pack ten imagegen Soilclaw poses; preserve native clips, scale and origin in Reimagined only."""
import hashlib,json,zipfile
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SoilclawHD'
S=P/'Assets/AzureDreams/Resources/Town/Minigames/SoilclawOriginal'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Minigames/SoilclawOriginal'
def main():
 O.mkdir(parents=True,exist_ok=True);(R/'frames').mkdir(exist_ok=True)
 raw=Image.open(R/'raw-v1.png').convert('RGBA');atlas=Image.new('RGBA',(1536,2048))
 hashes={str(p):hashlib.sha256(p.read_bytes()).hexdigest()for p in [S/'Animations.json',S/'Sprites.png',*sorted(S.glob('frame_*.png'))]}
 previous=R/'source-hashes.json'
 if previous.exists():assert json.loads(previous.read_text())==hashes,'Original source changed'
 previous.write_text(json.dumps(hashes,indent=2))
 for i in range(10):
  x,y=i%5,i//5
  im=raw.crop((round(x*raw.width/5),round(y*raw.height/2),round((x+1)*raw.width/5),round((y+1)*raw.height/2)))
  box=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();assert box
  im=im.crop(box)
  old=Image.open(S/f'frame_{i:02d}.png').convert('RGBA').getchannel('A').getbbox()
  im=im.resize(((old[2]-old[0])*8,(old[3]-old[1])*8),Image.Resampling.LANCZOS)
  cel=Image.new('RGBA',(512,512));cel.alpha_composite(im,(old[0]*8,old[1]*8));cel.save(R/'frames'/f'frame_{i:02d}.png')
  atlas.alpha_composite(cel,(i%3*512,i//3*512))
 bank=json.loads((S/'Animations.json').read_text());bank.update(cellSize=512,columns=3,originX=256,originY=384,pixelsPerUnit=192)
 atlas.save(O/'Sprites.png');atlas.save(R/'Soilclaw-HD.png');(O/'Animations.json').write_text(json.dumps(bank,indent=2));(R/'Animations.json').write_text(json.dumps(bank,indent=2))
 for clip in bank['clips']:
  frames=[Image.open(R/'frames'/f'frame_{i:02d}.png').resize((256,256))for i in clip['frames']]
  frames[0].save(R/f'{clip["name"]}.gif',save_all=True,append_images=frames[1:],duration=[round(t/60*1000)for t in clip['ticks']],loop=0,disposal=2)
 with zipfile.ZipFile(R/'Soilclaw-HD.zip','w',zipfile.ZIP_DEFLATED)as z:
  for p in [R/'Soilclaw-HD.png',R/'Animations.json',R/'source-hashes.json',*R.glob('*.md'),*R.glob('*.gif'),*sorted((R/'frames').glob('*.png'))]:z.write(p,str(p.relative_to(R)))
 print('Soilclaw10poses HD installed; native timing, scale and origins retained.')
if __name__=='__main__':main()
