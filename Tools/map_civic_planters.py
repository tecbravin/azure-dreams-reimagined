"""Locate captured planter bases beneath verified flower sprite material/UV islands."""
from pathlib import Path
import json,math
from prepare_building_exteriors_hd import boxes
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/CivicMinigameHD'
def main():
    uses=[];anchors=[]
    for capture in('ad_model_town_min','ad_model_town_max'):
        v=[];uv=[];triangles=[];mat=''
        model=P/'Assets/AzureDreams/Models/Town/CapturedScenes'/capture/'Monsbaiya.obj'
        if not model.exists():model=model.with_name('catalog.obj')
        for line in model.read_text().splitlines():
            q=line.split()
            if not q:continue
            if q[0]=='v':v.append((64-64*float(q[1]),64*float(q[2]),64-64*float(q[3])))
            elif q[0]=='vt':uv.append(tuple(map(float,q[1:3])))
            elif q[0]=='usemtl':mat=q[1]
            elif q[0]=='f':
                indices=[tuple(int(n)-1 for n in item.split('/')[:2])for item in q[1:]]
                points=[v[i]for i,j in indices];textureUv=[uv[j]for i,j in indices];center=tuple(sum(p[k]for p in points)/3 for k in range(3))
                triangles.append((mat,points,textureUv,center))
        flowers=[]
        for mat,points,textureUv,center in triangles:
            if mat not in('page_8_clut_29708','page_8_clut_29709','page_8_clut_29710'):continue
            # Ignore other co-resident atlas motifs: these are the flower petals recognized by TownFlowerDetail.
            if not all(.499<=u<=.626 and .12<=w<=.255 for u,w in textureUv):continue
            flowers.append(center)
        anchors.extend(dict(capture=capture,position=c)for c in flowers)
        bins={}
        for c in flowers:bins.setdefault((math.floor(c[0]),math.floor(c[2])),[]).append(c)
        selected=set()
        for mat,points,textureUv,center in triangles:
            heights=[p[1]for p in points]
            if max(heights)<.06 or min(heights)<-.01:continue
            nearby=[c for dx in(-1,0,1)for dz in(-1,0,1)for c in bins.get((math.floor(center[0])+dx,math.floor(center[2])+dz),[])if abs(c[0]-center[0])<.85 and abs(c[2]-center[2])<.85 and max(heights)<c[1]+.1]
            if not nearby or mat.startswith('page_12_'):continue
            if mat in('page_8_clut_29708','page_8_clut_29709','page_8_clut_29710'):continue
            for box in boxes(textureUv):
                source='Assets/AzureDreams/Textures/Town/CapturedScenes/'+capture+'/textures/'+mat+'.png';key=(source,tuple(box))
                if key in selected:continue
                selected.add(key);uses.append(dict(kind='town',asset='planter',source=source,box=box,bounds=dict(min=[min(p[k]for p in points)for k in range(3)],max=[max(p[k]for p in points)for k in range(3)])))
    (A/'planter-inventory.json').write_text(json.dumps(dict(method='Planter candidates: elevated captured faces within0.85tile beneath verified flower petal sprites; inspect motif references before installation.',anchors=anchors,uses=uses),indent=2));print(len(anchors),'flower triangles,',len(uses),'unique atlas islands')
if __name__=='__main__':main()
