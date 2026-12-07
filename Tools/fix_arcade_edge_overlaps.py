"""Remove coplanar coverage conflicts from captured mole-board and bowling borders.

Small detail faces take precedence over larger backing walls. Subtract coverage
in the face plane and interpolate original UVs; preserve all non-overlapping faces.
Run after regenerating captured interior geometry. Originals backed up once.
"""
import json, math, shutil
from pathlib import Path

P=Path(__file__).resolve().parents[1]
ROOMS=('Interior_09_arcade_1','Interior_0c_alley')
EPS=1e-7
def cross(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def area(p):return abs(sum(p[i-1][0]*q[1]-q[0]*p[i-1][1] for i,q in enumerate(p)))/2
def half(poly,a,b,sign,keep_inside):
    out=[]
    for i,q in enumerate(poly):
        prev=poly[i-1];f=cross(a,b,q)*sign;g=cross(a,b,prev)*sign
        ok=f>=-EPS if keep_inside else f<=EPS
        before=g>=-EPS if keep_inside else g<=EPS
        if ok!=before and abs(g-f)>EPS:
            t=g/(g-f);out.append((prev[0]+t*(q[0]-prev[0]),prev[1]+t*(q[1]-prev[1])))
        if ok:out.append(q)
    return out
def subtract(poly,tri):
    sign=1 if cross(*tri)>0 else -1;inside=poly;pieces=[]
    for i,a in enumerate(tri):
        if not inside:break
        b=tri[(i+1)%3];out=half(inside,a,b,sign,False)
        if len(out)>=3 and area(out)>EPS:pieces.append(out)
        inside=half(inside,a,b,sign,True)
    return pieces
def disjoint(a,b):
    return any(max(min(q[k] for q in a),min(q[k] for q in b))>=min(max(q[k] for q in a),max(q[k] for q in b))-EPS for k in (0,1))
def fix(room):
    path=P/f'Assets/AzureDreams/Resources/Town/Interiors/{room}/geometry.json'
    backup=P/f'Validation/ArcadeEdgeFlicker/Before/{room}.json';backup.parent.mkdir(parents=True,exist_ok=True)
    if not backup.exists():shutil.copy2(path,backup)
    data=json.loads(path.read_text());groups={};records=[]
    for s,surf in enumerate(data['surfaces']):
        tris=surf['triangles']
        for t in range(0,len(tris),3):
            ids=tris[t:t+3];p=[tuple(data['vertices'][i][k] for k in ('x','y','z')) for i in ids]
            a=[p[1][k]-p[0][k] for k in range(3)];b=[p[2][k]-p[0][k] for k in range(3)]
            n=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];length=math.sqrt(sum(x*x for x in n))
            if length<EPS:continue
            axis=max(range(3),key=lambda k:abs(n[k]));sign=1 if n[axis]>0 else -1;n=[x/length*sign for x in n]
            key=tuple(round(x,5) for x in n)+(round(sum(n[k]*p[0][k] for k in range(3)),5),)
            axes=[k for k in range(3) if k!=axis];q=[tuple(x[k] for k in axes) for x in p]
            rec=dict(surface=s,offset=t,ids=ids,p=p,q=q,axes=axes,key=key)
            groups.setdefault(key,[]).append(rec);records.append(rec)
    changed={};removed=0;lost_area=0
    for group in groups.values():
        accepted=[]
        for r in sorted(group,key=lambda r:(area(r['q']),-r['surface'],r['offset'])):
            pieces=[r['q']]
            for prev in accepted:
                if disjoint(r['q'],prev['q']):continue
                pieces=[part for poly in pieces for part in ([poly] if disjoint(poly,prev['q']) else subtract(poly,prev['q']))]
                if not pieces:break
            original=area(r['q']);remaining=sum(area(p) for p in pieces)
            if original-remaining>1e-5:
                changed[(r['surface'],r['offset'])]=(r,pieces);lost_area+=original-remaining
                if not pieces:removed+=1
            accepted.append(r)
    for s,surf in enumerate(data['surfaces']):
        output=[];tris=surf['triangles']
        for t in range(0,len(tris),3):
            item=changed.get((s,t))
            if item is None:output.extend(tris[t:t+3]);continue
            r,pieces=item;a,b,c=r['q'];den=cross(a,b,c)
            for poly in pieces:
                ids=[]
                for q in poly:
                    w=[cross(q,b,c)/den,cross(a,q,c)/den,cross(a,b,q)/den]
                    point={k:sum(w[j]*r['p'][j][i] for j in range(3)) for i,k in enumerate(('x','y','z'))}
                    uv={k:sum(w[j]*data['uv'][r['ids'][j]][k] for j in range(3)) for k in ('x','y')}
                    ids.append(len(data['vertices']));data['vertices'].append(point);data['uv'].append(uv)
                for i in range(1,len(ids)-1):
                    if abs(cross(poly[0],poly[i],poly[i+1]))>EPS:output.extend((ids[0],ids[i],ids[i+1]))
        surf['triangles']=output
    path.write_text(json.dumps(data,separators=(',',':')),encoding='utf-8')
    return dict(room=room,changedTriangles=len(changed),fullyCoveredRemoved=removed,overdrawArea=lost_area)
if __name__=='__main__':
    result=[fix(r) for r in ROOMS];print(json.dumps(result))
    (P/'Validation/ArcadeEdgeFlicker/fix-result.json').write_text(json.dumps(result,indent=2))
