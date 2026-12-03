"""Prepare exact windmill UV islands and the rotating sign atlas for imagegen."""
from pathlib import Path
from PIL import Image
import json,collections
from prepare_building_exteriors_hd import boxes
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/RemainingTownPropsHD'

def main():
 A.mkdir(parents=True,exist_ok=True)
 capture='ad_model_town_min';verts=[];uv=[];material=None;selected=collections.Counter()
 source=P/'Assets/AzureDreams/Models/Town/CapturedScenes'/capture/'Monsbaiya.obj'
 for line in source.read_text(encoding='utf-8').splitlines():
  v=line.split()
  if not v:continue
  if v[0]=='v':verts.append((64-64*float(v[1]),64*float(v[2]),64-64*float(v[3])))
  elif v[0]=='vt':uv.append(tuple(map(float,v[1:3])))
  elif v[0]=='usemtl':material=v[1]
  elif v[0]=='f'and material:
   refs=[n.split('/')for n in v[1:]];points=[verts[int(n[0])-1]for n in refs]
   if not all(42<=p[0]<=47 and 88<=p[2]<=93 and p[1]>=0 for p in points):continue
   if max(p[1]for p in points)<.3:continue
   for box in boxes([uv[int(n[1])-1]for n in refs]):selected[material,box]+=1
 records=[];sheet=Image.new('RGB',(1024,1024),(128,128,128))
 for index,((material,box),faces)in enumerate(selected.most_common()):
  path=Path('Assets/AzureDreams/Textures/Town/CapturedScenes')/capture/'textures'/(material+'.png')
  tile=Image.open(P/path).convert('RGB').crop(box);sheet.paste(tile.resize((256,256),Image.Resampling.NEAREST),(index%4*256,index//4*256))
  records.append(dict(id=index,source=path.as_posix(),box=box,faces=faces))
 assert len(records)<=16
 sheet.save(A/'windmill-reference.png');(A/'windmill-references.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
 pig=Image.open(P/'Assets/AzureDreams/Resources/Town/Retail/RestaurantSign/pig_head.png').convert('RGBA')
 pig.resize((pig.width*4,pig.height*4),Image.Resampling.NEAREST).save(A/'pig-reference.png')
 print(json.dumps(dict(windmillMotifs=len(records),pigSize=pig.size)))

if __name__=='__main__':main()
