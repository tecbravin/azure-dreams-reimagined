"""Merge imagegen fountain/plaza motifs into identity-matched exterior overlays."""
from pathlib import Path
import hashlib,json,shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import topology,palette_transfer
P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/FountainPlazaHD'
B=P/'ArtExperiments/BuildingExteriorsHD'
OUT=P/'Assets/AzureDreams/Resources/Reimagined/Town/BuildingExteriors'
# Pure grass cels are not part of the requested fountain/ramp/paving repaint.
EXCLUDED={18,19,20,21}

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
 refs={};records=json.loads((A/'references.json').read_text(encoding='utf-8'))
 for batch in json.loads((A/'batches.json').read_text(encoding='utf-8')):
  sheet=Image.open(A/(batch['name']+'-generated.png')).convert('RGB')
  for slot,index in enumerate(batch['ids']):
   if index in EXCLUDED:continue
   row=records[index];native=Image.open(P/row['source']).convert('RGBA').crop(row['box']);col,y=slot%4,slot//4
   art=sheet.crop((round(col*sheet.width/4),round(y*sheet.height/4),round((col+1)*sheet.width/4),round((y+1)*sheet.height/4))).resize((128,128),Image.Resampling.LANCZOS)
   refs[topology(native)[0]]=dict(native=native,art=art,id=index)
 inventory=json.loads((B/'inventory.json').read_text(encoding='utf-8'));paths=set()
 for r in inventory['townPrefabMaterials']:paths.update(t['path']for t in r['textures'])
 for capture in inventory['captures']:
  if capture['capture']in ('ad_model_town_min','ad_model_town_max'):paths.update(t['path']for t in capture['textures'])
 paths.update(r['path']for r in inventory['constructionTextures'])
 basePath=B/'installed-manifest.json';base=json.loads(basePath.read_text(encoding='utf-8'))
 backup=A/'Before';backup.mkdir(exist_ok=True);backupManifest=backup/'exterior-manifest.json'
 if not backupManifest.exists():shutil.copy2(basePath,backupManifest)
 sources={r['native']:r for r in base['sources']};overlays={r['nativeSha256']:r for r in base['overlays']};seen={};changed=[];usedSources=[]
 for path in sorted(paths):
  nativePath=P/path;digest=sha(nativePath)
  if digest not in seen:
   native=Image.open(nativePath).convert('RGBA');target=OUT/(digest+'.png')
   atlas=Image.open(target).convert('RGBA')if target.exists()else native.resize((1024,1024),Image.Resampling.NEAREST)
   before=np.asarray(atlas).copy();mask=np.zeros((1024,1024),bool);patches=[]
   for y in range(0,256,32):
    for x in range(0,256,32):
     tile=native.crop((x,y,x+32,y+32));r=refs.get(topology(tile)[0])
     if r is None:continue
     art=palette_transfer(r['art'],r['native'],tile).convert('RGBA');art.putalpha(tile.getchannel('A').resize((128,128),Image.Resampling.NEAREST));atlas.paste(art,(x*4,y*4));mask[y*4:(y+32)*4,x*4:(x+32)*4]=True
     patches.append(dict(x=x,y=y,reference=r['id'],set='fountain-plaza'))
   if patches:
    assert np.array_equal(np.asarray(atlas)[~mask],before[~mask])
    assert np.array_equal(np.asarray(atlas)[:,:,3],np.asarray(native.getchannel('A').resize(atlas.size,Image.Resampling.NEAREST)))
    previous=sha(target)if target.exists()else None
    if target.exists()and not(backup/target.name).exists():shutil.copy2(target,backup/target.name)
    atlas.save(target);resource='Town/BuildingExteriors/'+digest
    record=dict(nativeSha256=digest,source=path,output=target.relative_to(P).as_posix(),resource=resource,size=list(atlas.size),patches=patches,beforeSha256=previous)
    changed.append(record);seen[digest]=resource
    old=overlays.get(digest);merged={(r['x'],r['y']):r for r in old.get('patches',[])}if old else{}
    merged.update({(r['x'],r['y']):r for r in patches});overlays[digest]={k:v for k,v in record.items()if k!='beforeSha256'};overlays[digest]['patches']=list(merged.values())
   else:seen[digest]=None
  if seen[digest]:
   row=dict(native=path,resource=seen[digest],nativeSha256=digest);sources[path]=row;usedSources.append(row)
 manifest=dict(sources=usedSources,overlays=changed,excludedPureGrassMotifs=sorted(EXCLUDED))
 (A/'installed-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
 basePath.write_text(json.dumps(dict(sources=list(sources.values()),overlays=list(overlays.values())),indent=2),encoding='utf-8')
 print(json.dumps(dict(sources=len(usedSources),overlays=len(changed),patches=sum(len(r['patches'])for r in changed),catalogBindings=len(sources),catalogOverlays=len(overlays))))

if __name__=='__main__':main()
