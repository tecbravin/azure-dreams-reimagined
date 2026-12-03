"""Inventory and crop retail hand-held Koh weapons for faithful imagegen HD redraws.

Writes only ArtExperiments: 12 swords/9 wands (five views) and 900 animated
wand cells, exact aliases and retail hand offsets. Does not generate or install art.
"""
from pathlib import Path
import hashlib,json
from PIL import Image
import koh_hd_base as base

P=Path(__file__).resolve().parents[1]
O=P/'ArtExperiments/KohWeaponsHD/Guided-v1'

def sha(data):return hashlib.sha256(data).hexdigest()

def main():
 for folder in ['References/frames','Generated','Prompts']:(O/folder).mkdir(parents=True,exist_ok=True)
 native=P/'Assets/AzureDreams/Resources/Tower'
 offsets=json.loads((native/'KohWandEquipment.json').read_text())['offsets']
 sources=[];entries=[];unique={}
 for name,cell,cols,rows in [('KohEquipment',64,5,21),('KohWandEquipment',32,20,45)]:
  path=native/f'{name}.png';im=Image.open(path).convert('RGBA')
  sources.append({'path':str(path.relative_to(P)),'sha256':sha(path.read_bytes()),'size':list(im.size),'cell':cell})
  for r in range(rows):
   for c in range(cols):
    frame=im.crop((c*cell,r*cell,(c+1)*cell,(r+1)*cell))
    ident=f'{name}-r{r:02d}-c{c:02d}';digest=sha(frame.tobytes())
    if digest not in unique:
     unique[digest]=ident
     frame.resize((cell*8,cell*8),Image.Resampling.NEAREST).save(O/'References/frames'/f'{ident}-ref.png')
     Image.fromarray(base.upscale(__import__('numpy').array(frame),8,True)).save(O/'References/frames'/f'{ident}-smooth.png')
    e={'id':ident,'bank':name,'row':r,'col':c,'nativeCell':cell,'canonical':unique[digest],'rgbaSha256':digest}
    if name=='KohWandEquipment':e.update(subtype=r//5+1,view=r%5,pose=c,handOffset=offsets[r*20+c])
    else:e.update(kind='sword'if r<12 else 'wand',subtype=r+1 if r<12 else r-11,view=c)
    entries.append(e)
 # Record hand metadata byte-for-byte; any HD variant must scale offsets/pivots,
 # preserve draw order, and adapt the native dimension guards in KohSpriteView.
 path=native/'KohWandEquipment.json'
 sources.append({'path':str(path.relative_to(P)),'sha256':sha(path.read_bytes())})
 (O/'References/KohWandEquipment-native.json').write_bytes(path.read_bytes())
 result={'generatedArt':False,'installed':False,'swordTypes':12,'wandTypes':9,'directionalWeaponCells':105,'wandMotionCells':900,'uniqueReferenceImages':len(unique),'sources':sources,'entries':entries}
 (O/'manifest.json').write_text(json.dumps(result,indent=2))
 print(json.dumps({k:v for k,v in result.items()if k not in ['sources','entries']}))

if __name__=='__main__':main()
