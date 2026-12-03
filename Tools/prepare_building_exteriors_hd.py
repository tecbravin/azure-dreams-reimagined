"""Inventory actual exterior mesh UV islands and prepare imagegen reference sheets."""
from pathlib import Path
import collections
import hashlib
import io
import json
import math
import struct
from PIL import Image, ImageDraw
from install_interior_objects_hd import topology

P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/BuildingExteriorsHD'
NATIVE=P/'Assets/AzureDreams'
EXCLUDED={10,13,44}


def read_string(stream):
    count=0;shift=0
    while True:
        value=stream.read(1)[0];count|=(value&127)<<shift
        if value<128:break
        shift+=7
    return stream.read(count).decode('utf-8')


def candidates():
    selected=collections.Counter()
    for capture in ('ad_model_town_min','ad_model_town_max'):
        root=NATIVE/'Models/Town/CapturedScenes'/capture
        vertices=[];uv=[];material=None
        model=root/'Monsbaiya.obj'
        if not model.exists():model=root/'catalog.obj'
        with model.open(encoding='utf-8') as stream:
            for line in stream:
                parts=line.split()
                if not parts:continue
                if parts[0]=='v':vertices.append(tuple(float(v)for v in parts[1:4]))
                elif parts[0]=='vt':uv.append(tuple(float(v)for v in parts[1:3]))
                elif parts[0]=='usemtl':material=parts[1]
                elif parts[0]=='f' and material:
                    page=int(material.split('_')[1])
                    if page in EXCLUDED:continue
                    refs=[v.split('/')for v in parts[1:]]
                    if max(vertices[int(v[0])-1][1]*64 for v in refs)<.75:continue
                    path=NATIVE/'Textures/Town/CapturedScenes'/capture/'textures'/(material+'.png')
                    if not path.exists():continue
                    points=[uv[int(v[1])-1]for v in refs]
                    for box in boxes(points):selected[str(path.relative_to(P)).replace('\\','/'),box]+=1
    folder=NATIVE/'Resources/Town/Retail/Construction'
    for asset in folder.glob('*.bytes'):
        stream=io.BytesIO(asset.read_bytes());sections=struct.unpack('<i',stream.read(4))[0]
        for _ in range(sections):
            name=read_string(stream);count=struct.unpack('<i',stream.read(4))[0]
            data=struct.unpack('<'+'f'*count*5,stream.read(count*20))
            if int(name.split('_')[1])in EXCLUDED:continue
            path=folder/'Textures'/(name+'.png')
            for i in range(0,count,3):
                tri=[data[k*5:k*5+5]for k in range(i,i+3)]
                if max(v[1]for v in tri)<.75:continue
                for box in boxes([(v[3],v[4])for v in tri]):selected[str(path.relative_to(P)).replace('\\','/'),box]+=1
    return selected


def boxes(uv):
    xmin=max(0,min(7,int(min(u for u,v in uv)*8)))
    xmax=max(0,min(7,int(max(u for u,v in uv)*8)))
    ymin=max(0,min(7,int((1-max(v for u,v in uv))*8)))
    ymax=max(0,min(7,int((1-min(v for u,v in uv))*8)))
    return [(x*32,y*32,x*32+32,y*32+32)for y in range(ymin,ymax+1)for x in range(xmin,xmax+1)]


def main():
    A.mkdir(parents=True,exist_ok=True)
    entries={};images={}
    for (path,box),weight in candidates().items():
        if path not in images:images[path]=Image.open(P/path).convert('RGBA')
        tile=images[path].crop(box);signature,colours=topology(tile)
        if colours<=5:continue
        score=weight
        if signature not in entries:entries[signature]=dict(score=0,representativeScore=-1,sources=set())
        r=entries[signature];r['score']+=score;r['sources'].add(path)
        if score>r['representativeScore']:r.update(representativeScore=score,source=path,box=list(box),tile=tile)
    ordered=sorted(entries.values(),key=lambda r:-r['score']);records=[];batches=[]
    contact=Image.new('RGB',(8*128,math.ceil(len(ordered)/8)*148),(24,24,24));draw=ImageDraw.Draw(contact)
    for i,r in enumerate(ordered):
        contact.paste(r['tile'].convert('RGB').resize((128,128),Image.Resampling.NEAREST),(i%8*128,i//8*148+20))
        draw.text((i%8*128,i//8*148),str(i)+' / '+str(r['score']),fill='white')
        records.append(dict(id=i,score=r['score'],source=r['source'],box=r['box'],sources=sorted(r['sources'])))
    contact.save(A/'reference-contact.png')
    for first in range(0,len(ordered),16):
        name='exteriors-%02d'%(first//16);sheet=Image.new('RGB',(1024,1024),(128,128,128))
        for i,r in enumerate(ordered[first:first+16]):sheet.paste(r['tile'].convert('RGB').resize((256,256),Image.Resampling.NEAREST),(i%4*256,i//4*256))
        sheet.save(A/(name+'-reference.png'));batches.append(dict(name=name,ids=list(range(first,min(first+16,len(ordered))))))
    (A/'references.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    (A/'batches.json').write_text(json.dumps(batches,indent=2),encoding='utf-8')
    print(json.dumps(dict(references=len(records),batches=len(batches),nativeTextures=len(images))))


if __name__=='__main__':main()
