import sys,re,numpy as np
from PIL import Image
D=sys.argv[1]; x0,x1,y0,y1=map(int,sys.argv[2:6]); out=sys.argv[6]; tilt=float(sys.argv[7]); S=float(sys.argv[8])
V=[];VT=[];tris=[];mat=None;want=False;tex={}
def T(m):
    if m not in tex: tex[m]=np.array(Image.open(f'{D}/textures/{m}.png').convert('RGBA'))
    return tex[m]
for line in open(f'{D}/catalog.obj'):
    c=line[0]
    if c=='v':
        p=line.split()
        if p[0]=='v': V.append(tuple(map(float,p[1:4])))
        else: VT.append(tuple(map(float,p[1:3])))
    elif c=='g':
        mm=re.match(r'g cell_(\d+)_(\d+)',line); cx,cy=int(mm[1]),int(mm[2]); want=x0<=cx<=x1 and y0<=cy<=y1
    elif c=='u': mat=line.split()[1]
    elif c=='f' and want:
        tris.append((mat,[int(q.split('/')[0])-1 for q in line.split()[1:4]]))
V=np.array(V);VT=np.array(VT)
print(len(tris),'tris')
xs=V[[i for _,t in tris for i in t]]
minx,maxx=xs[:,0].min(),xs[:,0].max(); minz,maxz=xs[:,2].min(),xs[:,2].max()
ca=np.cos(tilt); sa=np.sin(tilt)
def proj(v): return ((v[0]-minx)*S, (maxz-v[2])*S*ca - v[1]*S*sa*1.0)
pts=[proj(V[i]) for _,t in tris for i in t]
ys=[p[1] for p in pts]; off=-min(ys)+4
W=int((maxx-minx)*S)+8; H=int(max(ys)+off)+8
img=np.zeros((H,W,4),np.uint8)
order=sorted(range(len(tris)),key=lambda k:-np.mean([ (V[i][2]*ca*-1 + V[i][1]*sa) for i in tris[k][1]]))
# painter: far first => larger z (far) with low height first
order=sorted(range(len(tris)),key=lambda k:np.mean([V[i][2]*ca - V[i][1]*sa for i in tris[k][1]])*-1)
for k in order:
    m,t=tris[k]; tx=T(m); th,tw=tx.shape[:2]
    P=np.array([[proj(V[i])[0],proj(V[i])[1]+off] for i in t]); UV=VT[t]
    mnx,mxx=int(np.floor(P[:,0].min())),int(np.ceil(P[:,0].max())); mny,mxy=int(np.floor(P[:,1].min())),int(np.ceil(P[:,1].max()))
    gx,gy=np.meshgrid(np.arange(mnx,mxx+1),np.arange(mny,mxy+1)); gx=gx+.5;gy=gy+.5
    d=(P[1,1]-P[2,1])*(P[0,0]-P[2,0])+(P[2,0]-P[1,0])*(P[0,1]-P[2,1])
    if abs(d)<1e-9: continue
    a=((P[1,1]-P[2,1])*(gx-P[2,0])+(P[2,0]-P[1,0])*(gy-P[2,1]))/d
    b=((P[2,1]-P[0,1])*(gx-P[2,0])+(P[0,0]-P[2,0])*(gy-P[2,1]))/d
    c=1-a-b; ok=(a>=-.02)&(b>=-.02)&(c>=-.02)
    if not ok.any(): continue
    u=a*UV[0,0]+b*UV[1,0]+c*UV[2,0]; v=a*UV[0,1]+b*UV[1,1]+c*UV[2,1]
    px=np.clip((u*tw).astype(int),0,tw-1); py=np.clip(((1-v)*th).astype(int),0,th-1)
    col=tx[py,px]; ok&=col[...,3]>0
    yy,xx=np.nonzero(ok)
    img[yy+mny,xx+mnx]=col[yy,xx]
im=Image.fromarray(img); bg=Image.new('RGBA',im.size,(60,80,60,255)); bg.alpha_composite(im); bg.save(out)
print(bg.size)
