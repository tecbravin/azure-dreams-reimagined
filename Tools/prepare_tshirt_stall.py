"""Inspect native catalog cells and retain source UVs while identifying the souvenir counter."""
from pathlib import Path
import json,re
import numpy as np
from PIL import Image,ImageDraw,ImageOps
P=Path(__file__).resolve().parents[1];S=P.parent/'extracted_assets/virtual_monsbaia';A=P/'ArtExperiments/TshirtStallHD'
def parse():
    vertices=[];uv=[];groups={};group=None;material=None
    for line in (S/'type_00/catalog.obj').read_text().splitlines():
        q=line.split()
        if not q:continue
        if q[0]=='g':group=q[1];groups[group]=[]
        elif q[0]=='v':vertices.append(list(map(float,q[1:])))
        elif q[0]=='vt':uv.append(list(map(float,q[1:])))
        elif q[0]=='usemtl':material=q[1]
        elif q[0]=='f':
            ids=[list(map(int,x.split('/')[:2]))for x in q[1:]]
            groups[group].append((material,[(vertices[i-1]+uv[j-1])for i,j in ids]))
    return groups
def render(tris,size=120):
    allv=np.array([p[:3]for _,t in tris for p in t]);middle=(allv.min(0)+allv.max(0))*.5
    def proj(v):
        x,y,z=np.array(v[:3])-middle
        return np.array([x*.94+z*.34,z*.60-x*.22-y*.8])
    points=np.array([proj(p)for _,t in tris for p in t]);lo=points.min(0);scale=(size-10)/max(np.ptp(points,axis=0));image=Image.new('RGBA',(size,size),(45,49,48,255));textures={}
    for mat,t in sorted(tris,key=lambda t:sum(p[2]-.5*p[1]for p in t[1])):
        if mat not in textures:textures[mat]=Image.open(S/'textures'/(mat+'.png')).convert('RGBA')
        tex=textures[mat];dst=np.array([(proj(p)-lo)*scale+5 for p in t]);src=np.array([[p[3]*256,(1-p[4])*256]for p in t]);matrix=np.column_stack((dst,np.ones(3)))
        if abs(np.linalg.det(matrix))<1e-7:continue
        coef=np.linalg.solve(matrix,src);warped=tex.transform(image.size,Image.Transform.AFFINE,(coef[0,0],coef[1,0],coef[2,0],coef[0,1],coef[1,1],coef[2,1]),Image.Resampling.NEAREST);mask=Image.new('L',image.size);ImageDraw.Draw(mask).polygon([tuple(p)for p in dst],fill=255);alpha=np.minimum(np.array(mask),np.array(warped.getchannel('A')));image.paste(warped,(0,0),Image.fromarray(alpha))
    return image
def main():
    A.mkdir(parents=True,exist_ok=True);groups=parse();selected=[]
    for name,tris in groups.items():
        x,y=map(int,name.split('_')[1:])
        if not tris or y not in(0,8,14,15,17):continue
        selected.append((name,tris))
    out=Image.new('RGB',(16*128,((len(selected)+15)//16)*144),'#252525');draw=ImageDraw.Draw(out)
    for i,(name,tris)in enumerate(selected):
        x,y=i%16*128,i//16*144;out.paste(render(tris),(x,y));draw.text((x,y+122),name,fill='white')
    out.save(A/'catalog-candidates.png');(A/'catalog-candidates.json').write_text(json.dumps(dict(cells=[dict(cell=n,triangles=len(t))for n,t in selected]),indent=2));print(len(selected))
    shirt=Image.open(P.parent/'extracted_assets/town_objects/obj_f8f08.png');shirt.resize((shirt.width*16,shirt.height*16),Image.Resampling.NEAREST).save(A/'shirt-reference.png')
if __name__=='__main__':main()
