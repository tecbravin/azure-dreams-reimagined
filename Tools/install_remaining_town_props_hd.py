"""Install registered windmill, sign and remaining interior detail imagegen artwork."""
from pathlib import Path
import hashlib,json,shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import topology,palette_transfer
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/RemainingTownPropsHD'
R=P/'Assets/AzureDreams/Resources/Reimagined'

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def backup(path):
 target=A/'Before'/path.relative_to(P)
 if path.exists()and not target.exists():target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,target)

def install_windmills():
 refs={};sheet=Image.open(A/'windmill-generated.png').convert('RGB')
 for row in json.loads((A/'windmill-references.json').read_text(encoding='utf-8')):
  native=Image.open(P/row['source']).convert('RGBA').crop(row['box']);i=row['id'];x,y=i%4,i//4
  art=sheet.crop((round(x*sheet.width/4),round(y*sheet.height/4),round((x+1)*sheet.width/4),round((y+1)*sheet.height/4))).resize((128,128),Image.Resampling.LANCZOS)
  refs[topology(native)[0]]=dict(native=native,art=art,id=i)
 B=P/'ArtExperiments/BuildingExteriorsHD';manifestPath=B/'installed-manifest.json';backup(manifestPath);manifest=json.loads(manifestPath.read_text(encoding='utf-8'))
 paths={r['native']for r in manifest['sources']};inventory=json.loads((B/'inventory.json').read_text(encoding='utf-8'))
 for capture in inventory['captures']:
  if capture['capture']in ('ad_model_town_min','ad_model_town_max'):paths.update(r['path']for r in capture['textures'])
 seen={};changes=[];aliases={r['native']:r for r in manifest['sources']};records={r['nativeSha256']:r for r in manifest['overlays']}
 for path in sorted(paths):
  source=P/path;digest=sha(source)
  if digest not in seen:
   native=Image.open(source).convert('RGBA')
   if native.size!=(256,256):seen[digest]=None;continue
   target=R/'Town/BuildingExteriors'/(digest+'.png')
   archived=P/'Validation/HdMove/Originals/Town/BuildingExteriors'/(digest+'.png')
   previous=target if target.exists()else archived
   canvas=Image.open(previous).convert('RGBA')if previous.exists()else native.resize((1024,1024),Image.Resampling.NEAREST)
   old=np.asarray(canvas).copy();mask=np.zeros((1024,1024),bool);patches=[]
   for y in range(0,256,32):
    for x in range(0,256,32):
     tile=native.crop((x,y,x+32,y+32));ref=refs.get(topology(tile)[0])
     if ref is None:continue
     art=palette_transfer(ref['art'],ref['native'],tile).convert('RGBA');art.putalpha(tile.getchannel('A').resize((128,128),Image.Resampling.NEAREST));canvas.paste(art,(x*4,y*4));mask[y*4:(y+32)*4,x*4:(x+32)*4]=True;patches.append(dict(x=x,y=y,reference='windmill-'+str(ref['id'])))
   if not patches:seen[digest]=None;continue
   assert np.array_equal(np.asarray(canvas)[~mask],old[~mask]);backup(target);target.parent.mkdir(parents=True,exist_ok=True)
   archivedMeta=P/'Validation/HdMove/Metas/Town/BuildingExteriors'/(digest+'.png.meta')
   if archivedMeta.exists()and not Path(str(target)+'.meta').exists():shutil.copy2(archivedMeta,Path(str(target)+'.meta'))
   canvas.save(target)
   resource='Town/BuildingExteriors/'+digest;seen[digest]=resource
   previous=records.get(digest);merged={(r['x'],r['y']):r for r in previous.get('patches',[])}if previous else{}
   merged.update({(r['x'],r['y']):r for r in patches})
   record=dict(nativeSha256=digest,source=path,output=target.relative_to(P).as_posix(),resource=resource,size=list(canvas.size),patches=list(merged.values()));records[digest]=record
   changes.append(dict(source=path,output=record['output'],nativeSha256=digest,patches=patches))
  if seen[digest]:aliases[path]=dict(native=path,resource=seen[digest],nativeSha256=digest)
 manifestPath.write_text(json.dumps(dict(sources=list(aliases.values()),overlays=list(records.values())),indent=2),encoding='utf-8')
 return changes

def main():
 report=dict(windmills=install_windmills(),props=[])
 # The ceramic head uses its own UV layout. Always install both resources together.
 source=P/'Assets/AzureDreams/Resources/Town/Retail/RestaurantSign/pig_head.png'
 target=R/'Town/Retail/RestaurantSign/pig_head.png'
 target.parent.mkdir(parents=True,exist_ok=True)
 for name,path in [('pig-ceramic.png',target),('pig-ceramic.json',target.with_name('geometry.json'))]:
  backup(path)
  shutil.copyfile(A/name,path)
 with Image.open(target) as art:
  report['props'].append(dict(source=source.relative_to(P).as_posix(),output=target.relative_to(P).as_posix(),nativeSha256=sha(source),size=list(art.size)))
 sheet=Image.open(A/'sails-generated.png').convert('RGB')
 for i,name in enumerate(('WindmillTimber','WindmillCanvas')):
  art=sheet.crop((round(i*sheet.width/2),0,round((i+1)*sheet.width/2),sheet.height)).resize((512,512),Image.Resampling.LANCZOS);target=R/'Town/Details'/(name+'.png');backup(target);target.parent.mkdir(parents=True,exist_ok=True);art.save(target);report['props'].append(dict(output=target.relative_to(P).as_posix(),size=list(art.size)))
 (A/'installed-manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(dict(windmillAtlases=len(report['windmills']),props=len(report['props']))))

if __name__=='__main__':main()
