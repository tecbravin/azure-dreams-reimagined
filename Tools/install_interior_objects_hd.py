"""Register imagegen furniture against exact native colour-index tile topology.

Only technical crop, resize, palette transfer, packing and alpha restoration.
Never put a generated motif on a native texture island with a different layout.
"""
from pathlib import Path
import hashlib
import json
import shutil
import numpy as np
from PIL import Image
from install_vivian_grounded_walk import clean_cell

P = Path(__file__).resolve().parents[1]
ART = P / 'ArtExperiments/InteriorObjectsHD'
OUTPUT = P / 'Assets/AzureDreams/Resources/Reimagined/Town/InteriorObjects'
CELL = 32
SCALE = 2


def topology(image):
    a = np.asarray(image.convert('RGB')).reshape(-1,3)
    _, index = np.unique(a,axis=0,return_inverse=True)
    _, first = np.unique(index,return_index=True)
    rank = np.empty(len(first),dtype=np.uint16)
    rank[np.argsort(first)] = np.arange(len(first))
    return rank[index].tobytes(), len(first)


def palette_transfer(painted, reference, target):
    # Low-frequency CLUT gains preserve warm/cool variants without repixelating art.
    ref = np.asarray(reference.convert('RGB'),dtype=np.float32)
    dst = np.asarray(target.convert('RGB'),dtype=np.float32)
    gains = np.clip((dst+16)/(ref+16),.05,8)
    rgb = np.asarray(painted.convert('RGB'),dtype=np.float32)
    channels = [np.asarray(Image.fromarray(gains[:,:,i],mode='F').resize((8,8),Image.Resampling.BILINEAR).resize(painted.size,Image.Resampling.BILINEAR)) for i in range(3)]
    return Image.fromarray(np.clip(rgb*np.stack(channels,axis=2),0,255).astype('uint8'),'RGB')


def references():
    furniture = Image.new('RGB',(512,512))
    for i in range(4):
        image = Image.open(ART / ('furniture-generated%d.png'%i)).convert('RGB').resize((256,256),Image.Resampling.LANCZOS)
        furniture.paste(image,(i%2*256,i//2*256))
    furniture.save(ART/'furniture-packed.png')
    originals = P/'Assets/AzureDreams/Textures/Town/CapturedScenes'
    entries = [
        ('furniture', Image.open(originals/'ad_model_building_01_koh_house_1/textures/page_22_clut_29062.png'),furniture),
        ('shelves',Image.open(originals/'ad_model_building_07_library/textures/page_149_clut_28672.png').crop((0,0,128,128)),
         Image.open(ART/'shelves-generated.png').convert('RGB').resize((256,256),Image.Resampling.LANCZOS))]
    found = {}
    for name,native,painted in entries:
        for y in range(0,native.height,CELL):
            for x in range(0,native.width,CELL):
                ref = native.crop((x,y,x+CELL,y+CELL)).convert('RGBA')
                signature,colours = topology(ref)
                if colours<=5:continue # Flat/unused checker tiles retain their original pixels.
                art=painted.crop((x*SCALE,y*SCALE,(x+CELL)*SCALE,(y+CELL)*SCALE))
                found.setdefault(signature,dict(name=name,x=x,y=y,native=ref,art=art))
    return found


def install():
    refs=references()
    catalog=json.loads((ART/'scene-textures.json').read_text(encoding='utf-8'))
    cache={};report=[];rooms=set()
    for room in catalog['rooms']:
        for surface in room['surfaces']:
            if surface['page'] not in (21,22,149):continue
            source=P/surface['texturePath']
            source_hash=hashlib.sha256(source.read_bytes()).hexdigest()
            if source_hash not in cache:
                native=Image.open(source).convert('RGBA')
                atlas=native.resize((512,512),Image.Resampling.NEAREST)
                before=np.asarray(atlas).copy();mask=np.zeros((512,512),bool);regions=[]
                for y in range(0,256,CELL):
                    for x in range(0,256,CELL):
                        tile=native.crop((x,y,x+CELL,y+CELL));signature,_=topology(tile)
                        ref=refs.get(signature)
                        if ref is None:continue
                        art=palette_transfer(ref['art'],ref['native'],tile).convert('RGBA')
                        art.putalpha(tile.getchannel('A').resize((64,64),Image.Resampling.NEAREST))
                        atlas.paste(art,(x*SCALE,y*SCALE));mask[y*2:(y+CELL)*2,x*2:(x+CELL)*2]=True
                        regions.append(dict(x=x,y=y,reference=ref['name'],referenceX=ref['x'],referenceY=ref['y']))
                if regions:
                    actual=np.asarray(atlas)
                    assert np.array_equal(before[~mask],actual[~mask])
                    assert np.array_equal(before[:,:,3],actual[:,:,3])
                    cache[source_hash]=(atlas,regions)
                else:cache[source_hash]=None
            packed=cache[source_hash]
            if packed is None:continue
            dest=OUTPUT/room['room']/source.name
            dest.parent.mkdir(parents=True,exist_ok=True)
            # Duplicate surface references in the same room use one shared overlay.
            if any(r['output']==str(dest.relative_to(P)).replace('\\','/') for r in report):continue
            packed[0].save(dest)
            report.append(dict(room=room['room'],source=str(source.relative_to(P)).replace('\\','/'),
                               output=str(dest.relative_to(P)).replace('\\','/'),nativeSha256=source_hash,
                               tiles=packed[1],size=[512,512]))
            rooms.add(room['room'])
    (ART/'manifest.json').write_text(json.dumps(dict(rooms=sorted(rooms),overlays=report),indent=2),encoding='utf-8')
    print(json.dumps(dict(rooms=len(rooms),overlays=len(report),uniqueNativeImages=len(cache),matchedTiles=sum(len(r['tiles'])for r in report))))


def install_small_props():
    output=P/'Assets/AzureDreams/Resources/Reimagined/Town/InteriorProps'
    output.mkdir(parents=True,exist_ok=True)
    records=[]
    for name in ('Bottle','Glass','TableProp','SmallCloth'):
        source=P/'Assets/AzureDreams/Resources/Town/InteriorProps'/(name+'.png')
        native=Image.open(source).convert('RGBA')
        bounds=native.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        generated=ART/('TableProp-generated.png' if name=='SmallCloth' else name+'-generated.png')
        body=clean_cell(Image.open(generated).convert('RGBA'))
        scale=2048/native.width
        body=body.resize((round((bounds[2]-bounds[0])*scale),round((bounds[3]-bounds[1])*scale)),Image.Resampling.LANCZOS)
        canvas=Image.new('RGBA',(2048,round(native.height*scale)))
        canvas.alpha_composite(body,(round(bounds[0]*scale),round(bounds[1]*scale)))
        canvas.save(output/(name+'.png'))
        records.append(dict(name=name,classicSha256=hashlib.sha256(source.read_bytes()).hexdigest(),
                            nativeBounds=bounds,nativeSize=list(native.size),scale=scale,size=list(canvas.size)))
    (ART/'small-props-manifest.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    print('4 HD prop canvases registered at native bounds, 2048px maximum.')


if __name__=='__main__':
    import sys
    if '--small-props' in sys.argv:install_small_props()
    else:install()
