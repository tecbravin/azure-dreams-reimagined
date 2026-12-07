"""Install completed compact Koh extras, retaining native and generated source sheets."""
from pathlib import Path
import json,shutil,uuid,re
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];O=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohActionsHD'
for kit,banks in [('KohExtraSheetsHD',['bath','swimming','swimsuit']),('KohBagBikeHD',['bag','rider'])]:
 source=P/'ArtExperiments'/kit/'Guided-v1';m=json.loads((source/'manifest.json').read_text());assert all((source/'Generated'/(j['id']+'.png')).exists()for j in m['jobs'])
 for bank in banks:
  a=Image.open(source/'Sheets'/('koh-'+bank+'-hd-3x.png')).convert('RGBA')
  if bank=='swimming':
   ar=np.array(a);cell=192;bounds=[(20,15,24,19),(12,15,19,19),(11,13,20,20),(15,13,18,20),(23,12,21,17)]
   for row,(x,y,w,h) in enumerate(bounds):
    for col in range(7):
     c=ar[row*cell:(row+1)*cell,col*cell:(col+1)*cell];mask=np.zeros((cell,cell),bool);mask[y*3:(y+h)*3,x*3:(x+w)*3]=True;c[~mask]=0
   a=Image.fromarray(ar)
  dst=O/(bank+'.png');a.save(dst)
  if bank=='bag':
   from build_koh_bag_grounding import build
   build(dst)
  meta=Path(str(dst)+'.meta')
  if not meta.exists():
   template=Path(str(O/'attack.png')+'.meta').read_text();template=re.sub(r'guid: [0-9a-f]+','guid: '+uuid.uuid4().hex,template,count=1);meta.write_text(template)
  print(bank,a.size)
