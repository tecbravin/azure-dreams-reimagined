"""Prepare only UV islands actually used by native minigame meshes and slot reels."""
from pathlib import Path
import collections,json
from PIL import Image,ImageDraw
from prepare_building_exteriors_hd import boxes
from install_interior_objects_hd import topology
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/CivicMinigameHD';N=P/'Assets/AzureDreams/Resources/Town/Minigames'
def main():
    A.mkdir(parents=True,exist_ok=True);uses=[]
    for asset in ('RouletteWheel','Roulette6','Roulette3','Roulette2','SlotLever','GymDumbbell','GymEmblem'):
        data=json.loads((N/(asset+'.json')).read_text())
        for section in data['sections']:
            points=section['uv']
            for i in range(0,len(section['triangles']),3):
                tri=[points[index]for index in section['triangles'][i:i+3]]
                for box in boxes([(v['x'],v['y'])for v in tri]):uses.append(dict(kind='minigame',asset=asset,source=(N/(section['texture']+'.png')).relative_to(P).as_posix(),box=box))
    inventory=json.loads((P/'ArtExperiments/InteriorObjectsHD/scene-textures.json').read_text())
    for room in inventory['rooms']:
        if room['room']!='Interior_2b_casino_1':continue
        seen=set()
        for surface in room['surfaces']:
            path=surface['texturePath']
            if 'page_134_'not in path or path in seen:continue
            seen.add(path)
            for y in range(0,96,32):
                for x in range(0,128,32):uses.append(dict(kind='slots',room=room['room'],source=path,box=[x,y,x+32,y+32]))
    town=A/'town-inventory.json'
    if town.exists():uses.extend(json.loads(town.read_text())['uses'])
    planters=A/'planter-inventory.json'
    if planters.exists():uses.extend(json.loads(planters.read_text())['uses'])
    unique={};records=[]
    for use in uses:
        tile=Image.open(P/use['source']).convert('RGBA').crop(use['box']);key=topology(tile)[0]
        if key not in unique:
            unique[key]=len(records);records.append(dict(id=len(records),source=use['source'],box=use['box'],uses=[]))
        records[unique[key]]['uses'].append(use)
    batches=[]
    for start in range(0,len(records),16):
        name='motifs-%02d'%(start//16);sheet=Image.new('RGB',(1024,1024),'#808080');ids=[]
        for slot,r in enumerate(records[start:start+16]):
            tile=Image.open(P/r['source']).convert('RGB').crop(r['box']);sheet.paste(tile.resize((256,256),Image.Resampling.NEAREST),(slot%4*256,slot//4*256));ids.append(r['id'])
        sheet.save(A/(name+'-reference.png'));batches.append(dict(name=name,ids=ids))
    (A/'references.json').write_text(json.dumps(records,indent=2));(A/'batches.json').write_text(json.dumps(batches,indent=2));print(json.dumps(dict(motifs=len(records),batches=len(batches),uses=len(uses),slots=sum(r['kind']=='slots'for r in uses))))
if __name__=='__main__':main()
