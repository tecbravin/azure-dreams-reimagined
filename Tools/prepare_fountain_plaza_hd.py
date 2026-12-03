"""Prepare source-backed fountain UV motifs for a registered imagegen repaint."""
from pathlib import Path
import collections,io,json,math,struct
from PIL import Image,ImageDraw
from prepare_building_exteriors_hd import read_string,boxes
from install_interior_objects_hd import topology
P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/FountainPlazaHD'
F=P/'Assets/AzureDreams/Resources/Town/Retail/Construction'

def main():
 A.mkdir(parents=True,exist_ok=True)
 stream=io.BytesIO((F/'fountain.bytes').read_bytes());sections=struct.unpack('<i',stream.read(4))[0]
 entries={};surfaces=[]
 for section in range(sections):
  name=read_string(stream);count=struct.unpack('<i',stream.read(4))[0]
  data=struct.unpack('<'+'f'*count*5,stream.read(count*20));used=collections.Counter()
  vertices=[data[k*5:k*5+5]for k in range(count)]
  path=F/'Textures'/(name+'.png');atlas=Image.open(path).convert('RGBA')
  for i in range(0,count,3):
   for box in boxes([(v[3],v[4])for v in vertices[i:i+3]]):used[box]+=1
  surfaces.append(dict(name=name,source=path.relative_to(P).as_posix(),bounds=[[min(v[k]for v in vertices)for k in range(3)],[max(v[k]for v in vertices)for k in range(3)]],tiles=[dict(box=b,faces=n)for b,n in used.items()]))
  for box,weight in used.items():
   tile=atlas.crop(box);signature,colors=topology(tile)
   if colors<=5:continue
   entry=entries.setdefault(signature,dict(weight=0,representativeWeight=-1,sources=[]))
   entry['weight']+=weight;entry['sources'].append(dict(source=path.relative_to(P).as_posix(),box=box))
   if weight>entry['representativeWeight']:entry.update(source=path.relative_to(P).as_posix(),box=box,tile=tile,representativeWeight=weight)
 records=[];batches=[];ordered=sorted(entries.values(),key=lambda r:-r['weight'])
 for index,entry in enumerate(ordered):records.append(dict(id=index,source=entry['source'],box=entry['box'],sources=entry['sources'],weight=entry['weight']))
 for start in range(0,len(ordered),16):
  name='fountain-%02d'%(start//16);sheet=Image.new('RGB',(1024,1024),(128,128,128))
  for slot,entry in enumerate(ordered[start:start+16]):sheet.paste(entry['tile'].convert('RGB').resize((256,256),Image.Resampling.NEAREST),(slot%4*256,slot//4*256))
  sheet.save(A/(name+'-reference.png'));batches.append(dict(name=name,ids=list(range(start,min(start+16,len(ordered))))))
 (A/'references.json').write_text(json.dumps(records,indent=2),encoding='utf-8');(A/'batches.json').write_text(json.dumps(batches,indent=2),encoding='utf-8');(A/'surfaces.json').write_text(json.dumps(surfaces,indent=2),encoding='utf-8')
 print(json.dumps(dict(motifs=len(records),batches=len(batches),surfaces=sections)))

if __name__=='__main__':main()
