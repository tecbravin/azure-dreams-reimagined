"""Deduplicate uncovered source UV motifs across room palettes before image generation."""
from pathlib import Path
import json
from PIL import Image,ImageDraw
from install_interior_objects_hd import topology
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/RemainingTownPropsHD'
def main():
 data=json.loads((A/'inventory.json').read_text(encoding='utf-8'));groups={};cache={}
 for row in data['selectedMotifs']+data['additionalCandidateMotifs']:
  path=row['sourceTexture'];t=row['sourceTile32'];x,y=t['x'],t['yTop'];box=[x,y,x+32,y+32]
  if path not in cache:cache[path]=Image.open(P/path).convert('RGBA')
  native=cache[path].crop(box);key,colors=topology(native)
  if colors<=5 or row['page']==44:continue
  score=row['elevatedCandidateTriangles'];g=groups.setdefault(key,dict(source=path,box=box,native=native,weight=0,uses=[]));g['weight']+=score;g['uses'].append(row)
 ordered=sorted(groups.values(),key=lambda r:-r['weight']);records=[];batches=[]
 for i,r in enumerate(ordered):records.append(dict(id=i,source=r['source'],box=r['box'],weight=r['weight'],uses=r['uses']))
 for start in range(0,len(ordered),16):
  name='interior-%02d'%(start//16);sheet=Image.new('RGB',(1024,1024),(128,128,128))
  for i,r in enumerate(ordered[start:start+16]):sheet.paste(r['native'].convert('RGB').resize((256,256),Image.Resampling.NEAREST),(i%4*256,i//4*256))
  sheet.save(A/(name+'-reference.png'));batches.append(dict(name=name,ids=list(range(start,min(start+16,len(ordered))))))
 (A/'interior-references.json').write_text(json.dumps(records,indent=2),encoding='utf-8');(A/'interior-batches.json').write_text(json.dumps(batches,indent=2),encoding='utf-8');print(json.dumps(dict(uniqueMotifs=len(ordered),sheets=len(batches))))
if __name__=='__main__':main()
