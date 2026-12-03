"""Merge generated missing motifs into native-layout interior atlases; retain prior HD."""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import topology,palette_transfer
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/RemainingTownPropsHD';OUT=P/'Assets/AzureDreams/Resources/Reimagined/Town/InteriorObjects'
def main():
 refs={};rows=json.loads((A/'interior-references.json').read_text(encoding='utf-8'))
 for batch in json.loads((A/'interior-batches.json').read_text(encoding='utf-8')):
  sheet=Image.open(A/(batch['name']+'-generated.png')).convert('RGB')
  for slot,index in enumerate(batch['ids']):
   r=rows[index];native=Image.open(P/r['source']).convert('RGBA').crop(r['box']);x,y=slot%4,slot//4
   art=sheet.crop((round(x*sheet.width/4),round(y*sheet.height/4),round((x+1)*sheet.width/4),round((y+1)*sheet.height/4))).resize((128,128),Image.Resampling.LANCZOS)
   refs[topology(native)[0]]=(native,art,index)
 covered={}
 for filename in ('ArtExperiments/InteriorObjectsHD/manifest.json','ArtExperiments/InteriorDetailsHD/installed-manifest.json'):
  data=json.loads((P/filename).read_text(encoding='utf-8'))
  for r in data['overlays']:
   key=r['room'],Path(r['source']).name
   covered.setdefault(key,set()).update((t['x'],t['y'])for t in r.get('tiles',r.get('regions',[])))
 inventory=json.loads((P/'ArtExperiments/InteriorObjectsHD/scene-textures.json').read_text(encoding='utf-8'));report=[]
 for room in inventory['rooms']:
  seen=set()
  for surface in room['surfaces']:
   path=surface['texturePath']
   if path in seen:continue
   seen.add(path);source=P/path;native=Image.open(source).convert('RGBA');target=OUT/room['room']/source.name
   streamedOriginal=P/'Validation/HdMove/Originals/Town/InteriorObjects'/room['room']/source.name
   previous=target if target.exists()else streamedOriginal
   canvas=Image.open(previous).convert('RGBA').resize((1024,1024),Image.Resampling.NEAREST)if previous.exists()else native.resize((1024,1024),Image.Resampling.NEAREST)
   before=np.asarray(canvas).copy();mask=np.zeros((1024,1024),bool);patches=[]
   for y in range(0,256,32):
    for x in range(0,256,32):
     if (x,y)in covered.get((room['room'],source.name),set()):continue
     tile=native.crop((x,y,x+32,y+32));r=refs.get(topology(tile)[0])
     if r is None:continue
     patch=palette_transfer(r[1],r[0],tile).convert('RGBA');patch.putalpha(tile.getchannel('A').resize((128,128),Image.Resampling.NEAREST));canvas.paste(patch,(x*4,y*4));mask[y*4:(y+32)*4,x*4:(x+32)*4]=True;patches.append(dict(x=x,y=y,reference=r[2]))
   if not patches:continue
   assert np.array_equal(np.asarray(canvas)[~mask],before[~mask]);assert np.array_equal(np.asarray(canvas)[:,:,3],np.asarray(native.getchannel('A').resize(canvas.size,Image.Resampling.NEAREST)))
   backup=A/'Before'/target.relative_to(P)
   if previous.exists()and not backup.exists():backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(previous,backup)
   # Preserve Unity-owned metadata when restoring a streamed source for rebuilding its blob.
   streamedMeta=P/'Validation/HdMove/Metas/Town/InteriorObjects'/room['room']/(source.name+'.meta')
   if streamedMeta.exists()and not Path(str(target)+'.meta').exists():
    target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(streamedMeta,Path(str(target)+'.meta'))
   target.parent.mkdir(parents=True,exist_ok=True);canvas.save(target)
   report.append(dict(room=room['room'],source=path,output=target.relative_to(P).as_posix(),nativeSha256=hashlib.sha256(source.read_bytes()).hexdigest(),patches=patches,size=list(canvas.size)))
 (A/'interior-installed-manifest.json').write_text(json.dumps(dict(overlays=report),indent=2),encoding='utf-8');print(json.dumps(dict(overlays=len(report),rooms=len({r['room']for r in report}),patches=sum(len(r['patches'])for r in report),referenceMotifs=len(refs))))
if __name__=='__main__':main()
