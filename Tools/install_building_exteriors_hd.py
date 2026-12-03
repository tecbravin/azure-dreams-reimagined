"""Register imagegen exterior textures; preserve source identity, UV layout and alpha."""
from pathlib import Path
import hashlib
import json
import numpy as np
from PIL import Image
from install_interior_objects_hd import topology, palette_transfer

P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/BuildingExteriorsHD'
OUT=P/'Assets/AzureDreams/Resources/Reimagined/Town/BuildingExteriors'
SCALE=4


def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()


def references():
    records=json.loads((A/'references.json').read_text(encoding='utf-8'));found={}
    for batch in json.loads((A/'batches.json').read_text(encoding='utf-8')):
        sheet=Image.open(A/(batch['name']+'-generated.png')).convert('RGB')
        for slot,index in enumerate(batch['ids']):
            r=records[index];native=Image.open(P/r['source']).convert('RGBA').crop(r['box'])
            col,row=slot%4,slot//4
            art=sheet.crop((round(col*sheet.width/4),round(row*sheet.height/4),round((col+1)*sheet.width/4),round((row+1)*sheet.height/4))).resize((128,128),Image.Resampling.LANCZOS)
            found[topology(native)[0]]=dict(native=native,art=art,id=index)
    return found


def main():
    OUT.mkdir(parents=True,exist_ok=True)
    refs=references();inventory=json.loads((A/'inventory.json').read_text(encoding='utf-8'))
    paths=set()
    for material in inventory['townPrefabMaterials']:
        paths.update(t['path']for t in material['textures'])
    for capture in inventory['captures']:
        if capture['capture']in ('ad_model_town_min','ad_model_town_max'):
            paths.update(t['path']for t in capture['textures'])
    paths.update(t['path']for t in inventory['constructionTextures'])
    packed={};sources=[];overlays=[]
    for path in sorted(paths):
        source=P/path;digest=sha(source)
        if digest not in packed:
            native=Image.open(source).convert('RGBA');atlas=native.resize((1024,1024),Image.Resampling.NEAREST)
            before=np.asarray(atlas).copy();mask=np.zeros((1024,1024),bool);changes=[]
            for y in range(0,256,32):
                for x in range(0,256,32):
                    tile=native.crop((x,y,x+32,y+32));ref=refs.get(topology(tile)[0])
                    if ref is None:continue
                    patch=palette_transfer(ref['art'],ref['native'],tile).convert('RGBA')
                    patch.putalpha(tile.getchannel('A').resize((128,128),Image.Resampling.NEAREST));atlas.paste(patch,(x*SCALE,y*SCALE))
                    mask[y*SCALE:(y+32)*SCALE,x*SCALE:(x+32)*SCALE]=True
                    changes.append(dict(x=x,y=y,reference=ref['id']))
            if changes:
                assert np.array_equal(np.asarray(atlas)[~mask],before[~mask])
                assert np.array_equal(np.asarray(atlas)[:,:,3],np.asarray(native.getchannel('A').resize(atlas.size,Image.Resampling.NEAREST)))
                target=OUT/(digest+'.png');atlas.save(target)
                resource='Town/BuildingExteriors/'+digest
                packed[digest]=resource
                overlays.append(dict(nativeSha256=digest,source=path,output=str(target.relative_to(P)).replace('\\','/'),resource=resource,size=list(atlas.size),patches=changes))
            else:packed[digest]=None
        if packed[digest]:sources.append(dict(native=path,resource=packed[digest],nativeSha256=digest))
    sheet=Image.open(A/'doors-generated.png').convert('RGB')
    for door in json.loads((A/'doors.json').read_text(encoding='utf-8')):
        source=P/door['source'];native=Image.open(source).convert('RGBA');digest=sha(source);i=door['cell'];col,row=i%3,i//3
        patch=sheet.crop((round(col*sheet.width/3),round(row*sheet.height/2),round((col+1)*sheet.width/3),round((row+1)*sheet.height/2))).resize((512,1024),Image.Resampling.LANCZOS).convert('RGBA')
        patch.putalpha(native.getchannel('A').resize(patch.size,Image.Resampling.NEAREST));target=OUT/(digest+'.png');patch.save(target)
        resource='Town/BuildingExteriors/'+digest
        sources.append(dict(native=door['source'],resource=resource,nativeSha256=digest))
        overlays.append(dict(nativeSha256=digest,source=door['source'],output=str(target.relative_to(P)).replace('\\','/'),resource=resource,size=list(patch.size),door=door['name']))
    manifest=dict(sources=sources,overlays=overlays)
    (A/'installed-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    print(json.dumps(dict(sourceBindings=len(sources),overlays=len(overlays),doorStyles=5,patches=sum(len(r.get('patches',[]))for r in overlays))))


if __name__=='__main__':
    main()
    # Keep the approved fountain/plaza refinement when rebuilding the base exterior set.
    if (P/'ArtExperiments/FountainPlazaHD/installed-manifest.json').exists():
        from install_fountain_plaza_hd import main as refine_fountain
        refine_fountain()
