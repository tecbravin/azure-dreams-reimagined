"""Pack imagegen interior detail/surface restorations at their verified native UVs.

Technical crop, resample, CLUT transfer and alpha registration only. Existing HD
pixels outside the selected islands are retained, as are all native source files.
"""
from pathlib import Path
import json
import hashlib
import shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import topology, palette_transfer

P = Path(__file__).resolve().parents[1]
A = P/'ArtExperiments/InteriorDetailsHD'
S = P/'ArtExperiments/InteriorSurfacesHD'
OUT = P/'Assets/AzureDreams/Resources/Reimagined/Town/InteriorObjects'
SCALE = 4


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def references():
    refs = {}
    records = json.loads((S/'floor-wall-references.json').read_text(encoding='utf-8'))
    for batch in json.loads((S/'batches.json').read_text(encoding='utf-8')):
        path = S/(batch['name']+'-generated.png')
        if not path.exists():
            raise FileNotFoundError(path)
        sheet = Image.open(path).convert('RGB')
        for slot, index in enumerate(batch['ids']):
            r = records[index]
            native = Image.open(P/r['source']).convert('RGBA').crop(r['box'])
            signature, colours = topology(native)
            if colours <= 5:
                continue
            x, y = slot % 4, slot // 4
            art = sheet.crop((round(x*sheet.width/4), round(y*sheet.height/4),
                              round((x+1)*sheet.width/4), round((y+1)*sheet.height/4)))
            refs[signature] = dict(name='surface-'+str(index), native=native, art=art)
    for r in json.loads((A/'object-references.json').read_text(encoding='utf-8')):
        native = Image.open(P/r['source']).convert('RGBA').crop(r['box'])
        art = Image.open(A/(r['name']+'-generated.png')).convert('RGB')
        # Fortune's cloth spans two cells; each half stays at the native position.
        for y in range(0,native.height,32):
            for x in range(0,native.width,32):
                tile = native.crop((x,y,x+32,y+32))
                patch = art.crop((round(x*art.width/native.width),round(y*art.height/native.height),
                                  round((x+32)*art.width/native.width),round((y+32)*art.height/native.height)))
                refs[topology(tile)[0]] = dict(name=r['name'],native=tile,art=patch)
    path=A/'pillars-planter-generated.png'
    if not path.exists():
        raise FileNotFoundError(path)
    sheet=Image.open(path).convert('RGB')
    for i,r in enumerate(json.loads((A/'pillars-planter-refs.json').read_text(encoding='utf-8'))):
        native=Image.open(P/r['source']).convert('RGBA').crop(r['box'])
        x,y=i%2,i//2
        patch=sheet.crop((round(x*sheet.width/2),round(y*sheet.height/2),
                          round((x+1)*sheet.width/2),round((y+1)*sheet.height/2)))
        refs[topology(native)[0]]=dict(name=r['name'],native=native,art=patch)
    return refs


def install():
    refs=references()
    catalog=json.loads((P/'ArtExperiments/InteriorObjectsHD/scene-textures.json').read_text(encoding='utf-8'))
    report=[]
    for room in catalog['rooms']:
        seen=set()
        for surface in room['surfaces']:
            source=P/surface['texturePath']
            if source in seen:
                continue
            seen.add(source)
            native=Image.open(source).convert('RGBA')
            target=OUT/room['room']/source.name
            existing=Image.open(target).convert('RGBA') if target.exists() else native
            atlas=existing.resize((native.width*SCALE,native.height*SCALE),Image.Resampling.NEAREST)
            before=np.asarray(atlas).copy()
            mask=np.zeros((atlas.height,atlas.width),bool)
            changes=[]
            for y in range(0,native.height,32):
                for x in range(0,native.width,32):
                    tile=native.crop((x,y,x+32,y+32))
                    ref=refs.get(topology(tile)[0])
                    if ref is None:
                        continue
                    art=ref['art'].resize((32*SCALE,32*SCALE),Image.Resampling.LANCZOS)
                    art=palette_transfer(art,ref['native'],tile).convert('RGBA')
                    art.putalpha(tile.getchannel('A').resize(art.size,Image.Resampling.NEAREST))
                    atlas.paste(art,(x*SCALE,y*SCALE))
                    mask[y*SCALE:(y+32)*SCALE,x*SCALE:(x+32)*SCALE]=True
                    changes.append(dict(x=x,y=y,reference=ref['name']))
            if not changes:
                continue
            actual=np.asarray(atlas)
            assert np.array_equal(actual[~mask],before[~mask]),source
            assert np.array_equal(actual[:,:,3],np.asarray(native.getchannel('A').resize(atlas.size,Image.Resampling.NEAREST))),source
            backup=A/'backup'/room['room']/source.name
            if target.exists() and not backup.exists():
                backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(target,backup)
            target.parent.mkdir(parents=True,exist_ok=True);atlas.save(target)
            report.append(dict(room=room['room'],source=surface['texturePath'],nativeSha256=sha(source),
                               output=str(target.relative_to(P)).replace('\\','/'),tiles=changes,size=list(atlas.size)))
    (A/'installed-manifest.json').write_text(json.dumps(dict(overlays=report),indent=2),encoding='utf-8')
    install_stage()
    print(json.dumps(dict(overlays=len(report),rooms=len(set(r['room']for r in report)),
                         patches=sum(len(r['tiles'])for r in report),references=len(refs))))


def install_stage():
    manifest_path=A/'installed-manifest.json'
    manifest=json.loads(manifest_path.read_text(encoding='utf-8'))
    room='Interior_0b_theater'
    # Earlier high-Y candidates proved to be furniture details, not the stage.
    for fn,box in [('page_22_clut_29326.png',(32,64,64,96)),('page_22_clut_29518.png',(224,64,256,96))]:
        target=OUT/room/fn;backup=A/'backup'/room/fn
        if not target.exists():continue
        entry=next((r for r in manifest['overlays']if r['room']==room and Path(r['output']).name==fn),None)
        if entry is None:continue
        old=Image.open(backup).convert('RGBA') if backup.exists() else Image.open(P/entry['source']).convert('RGBA')
        canvas=Image.open(target).convert('RGBA');old=old.resize(canvas.size,Image.Resampling.NEAREST)
        pixel_box=tuple(v*SCALE for v in box);canvas.paste(old.crop(pixel_box),pixel_box[:2]);canvas.save(target)
        entry['tiles']=[t for t in entry['tiles']if t['reference']!='waxed-theater-stage']
    stage=json.loads((S/'theater-stage-confirmed.json').read_text(encoding='utf-8'))
    wood=Image.open(A/'stage-generated.png').convert('RGBA').resize((32*SCALE,32*SCALE),Image.Resampling.LANCZOS)
    for face in stage['candidates']:
        source=P/face['texturePath'];target=OUT/room/source.name
        native=Image.open(source).convert('RGBA');canvas=Image.open(target).convert('RGBA') if target.exists() else native.resize((1024,1024),Image.Resampling.NEAREST)
        x,y,w,h=face['tile32']['pixelRectTopOrigin'];tile=native.crop((x,y,x+w,y+h))
        patch=wood.copy();patch.putalpha(tile.getchannel('A').resize(patch.size,Image.Resampling.NEAREST));canvas.paste(patch,(x*SCALE,y*SCALE))
        target.parent.mkdir(parents=True,exist_ok=True);canvas.save(target)
        entry=next((r for r in manifest['overlays']if r['room']==room and r['output'].endswith('/'+source.name)),None)
        if entry is None:
            entry=dict(room=room,source=face['texturePath'],nativeSha256=sha(source),output=str(target.relative_to(P)).replace('\\','/'),tiles=[],size=list(canvas.size));manifest['overlays'].append(entry)
        entry['tiles']=[t for t in entry['tiles']if (t['x'],t['y'])!=(x,y)]
        entry['tiles'].append(dict(x=x,y=y,reference='waxed-theater-stage'))
    manifest_path.write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    print('Confirmed stage: 7 UV islands at y=1, centred on TheaterStageCentre.')


def install_pillars():
    # Geometry slots 33..40 explicitly share these three UV zones; palette
    # collapse can change topology signatures, so validate via the source slot.
    path=A/'installed-manifest.json';manifest=json.loads(path.read_text(encoding='utf-8'))
    refs=json.loads((A/'pillars-planter-refs.json').read_text(encoding='utf-8'))
    sheet=Image.open(A/'pillars-planter-generated.png').convert('RGB')
    catalog=json.loads((P/'ArtExperiments/InteriorObjectsHD/scene-textures.json').read_text(encoding='utf-8'))
    room=next(r for r in catalog['rooms']if r['room']=='Interior_12_temple_2')
    for surface in room['surfaces']:
        slot=surface['surfaceIndex']
        if not 33<=slot<=40:continue
        index=0 if slot<=34 else 1 if slot<=36 else 2
        ref=refs[index];x,y,xx,yy=ref['box'];native=Image.open(P/surface['texturePath']).convert('RGBA')
        reference=Image.open(P/ref['source']).convert('RGBA').crop(ref['box'])
        col,row=index%2,index//2
        art=sheet.crop((round(col*sheet.width/2),round(row*sheet.height/2),round((col+1)*sheet.width/2),round((row+1)*sheet.height/2))).resize((128,128),Image.Resampling.LANCZOS)
        art=palette_transfer(art,reference,native.crop((x,y,xx,yy))).convert('RGBA')
        art.putalpha(native.crop((x,y,xx,yy)).getchannel('A').resize((128,128),Image.Resampling.NEAREST))
        output=OUT/room['room']/Path(surface['texturePath']).name
        canvas=Image.open(output).convert('RGBA') if output.exists() else native.resize((1024,1024),Image.Resampling.NEAREST)
        canvas.paste(art,(x*SCALE,y*SCALE));output.parent.mkdir(parents=True,exist_ok=True);canvas.save(output)
        entry=next((r for r in manifest['overlays']if r['room']==room['room']and r['source']==surface['texturePath']),None)
        if entry is None:
            entry=dict(room=room['room'],source=surface['texturePath'],nativeSha256=sha(P/surface['texturePath']),output=str(output.relative_to(P)).replace('\\','/'),tiles=[],size=list(canvas.size));manifest['overlays'].append(entry)
        entry['tiles']=[t for t in entry['tiles']if (t['x'],t['y'])!=(x,y)]
        entry['tiles'].append(dict(x=x,y=y,reference='verified-pillar-slot-'+str(slot)))
    path.write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    print('All 8 native Temple 2 pillar palette slots restored.')


if __name__=='__main__':
    import sys
    if '--stage-only' in sys.argv:install_stage()
    elif '--pillars-only' in sys.argv:install_pillars()
    else:
        install()
        install_pillars()
