"""Restore the native breathing/skipping trajectories in child HD metadata.

Only framePivots/frameScales are calibrated. Native clips/ticks and every pixel
stay unchanged. Source: authenticated NTSC-U TOWN.BIN; Miru s16=800d63bc,
Kiku s16=800d5e80. initialize_person_object selects s16[0] at rest;
choose_random_movement_direction selects s16[1] while moving.
"""
from pathlib import Path
import argparse, ast, hashlib, json, shutil, struct
import build_resident_visible_heights as H

P=Path(__file__).resolve().parents[1]
RES=P/'Assets/AzureDreams/Resources'
OUT=P/'Validation/ChildrenAnimations'
EXPECTED='907725012d8d9e1deab18c28b62f4d304057e86a6415df605b9ffb87cfb2fe18'
BANKS={'Retail/miru':'miru','Retail/kiku':'kiku','ArcadeBoy':'miru','ArcadeGirl':'kiku','Retail/pool_miru':'pool_miru','Retail/pool_kiku':'pool_kiku'}

def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def native_town():
    raw=(P.parent/'TOWN/TOWN.BIN').read_bytes()
    assert hashlib.sha256(raw).hexdigest()==EXPECTED,'Unexpected original TOWN.BIN'
    source=(P/'Tools/extract_retail_town_residents.py').read_text()
    node=next(n for n in ast.parse(source).body if isinstance(n,ast.ClassDef) and n.name=='Town')
    env={'struct':struct,'BASE':0x8007d760}
    exec(ast.get_source_segment(source,node),env)
    return env['Town'](raw)

def classic_bounds(path,cell,cols,count):
    w,h,ch,depth,rows,pa=H.png_alpha_rows(path.read_bytes())
    alpha=[]
    for row in rows:
        if ch==4:alpha.append(bytearray(row[x*4+3]>16 for x in range(w)))
        elif ch==3 or pa is None:alpha.append(bytearray([1])*w)
        elif depth==8:alpha.append(bytearray(pa[x]>16 for x in row))
        else:alpha.append(bytearray(pa[(row[x*depth//8]>>(8-depth-x*depth%8))&((1<<depth)-1)]>16 for x in range(w)))
    out=[]
    for f in range(count):
        x0,y0=f%cols*cell,f//cols*cell
        xy=[(x,y)for y in range(cell)for x in range(cell)if alpha[y0+y][x0+x]]
        assert xy,('empty native cel',path,f)
        out.append((min(x for x,y in xy),min(y for x,y in xy),max(x for x,y in xy)+1,max(y for x,y in xy)+1))
    return out

def hd_bounds(blob,cell,cols,count):
    # Raw Unity DXT5 rows are bottom-up; masks hold four x bits per block row.
    rows=H.dxt5_alpha_rows(blob.read_bytes(),cell*cols,((count+cols-1)//cols)*cell,cell)
    out=[]
    for f in range(count):
        x0=f%cols*cell;y0=len(rows)-(f//cols+1)*cell
        left=cell;right=-1;top=cell;bottom=-1
        for y in range(cell):
            row=rows[y0+cell-1-y]
            for bx in range(cell//4):
                mask=row[x0//4+bx]
                if not mask:continue
                lo=(mask&-mask).bit_length()-1;hi=mask.bit_length()
                left=min(left,bx*4+lo);right=max(right,bx*4+hi);top=min(top,y);bottom=max(bottom,y+1)
        assert right>=0,('empty HD cel',blob,f)
        out.append((left,top,right,bottom))
    return out

def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def backup(p):
    q=OUT/'Before'/p.relative_to(P);q.parent.mkdir(parents=True,exist_ok=True)
    if not q.exists():shutil.copy2(p,q)
    meta=p.with_suffix(p.suffix+'.meta')
    if meta.exists() and not q.with_suffix(q.suffix+'.meta').exists():shutil.copy2(meta,q.with_suffix(q.suffix+'.meta'))

def restore(key,native_name,town,check):
    np=RES/f'Town/Residents/Retail/{native_name}.json';native=read(np)
    hp=RES/f'Reimagined/Town/Residents/{key}.json';hd=read(hp)
    tables=[int(x,16)for x in native['source']['tables']]
    clips=town.clips(*tables)
    pointers=sorted({c for directions in clips for seq in directions for _,c in town.sequence(seq)['entries']});ids={c:i for i,c in enumerate(pointers)}
    for clip_index in [0,1]:
        expected=[]
        for ptr in clips[clip_index]:
            seq=town.sequence(ptr);expected.append(dict(frames=[ids[c]for t,c in seq['entries']],ticks=[t for t,c in seq['entries']],loop=seq['loop']))
        assert native['clips'][clip_index]['directions']==expected,(key,'native sequence mismatch')
        assert hd['clips'][clip_index]['directions']==expected,(key,'HD sequence mismatch')
    assert native['ticksPerSecond']==hd['ticksPerSecond']==60
    n=hd['frameCount'];assert n==native['frameCount']==len(pointers)
    cb=classic_bounds(np.with_suffix('.png'),native['cellSize'],native['columns'],n)
    blob,kind=H.source_for(hp,True);assert blob and kind=='dxt5'
    hb=hd_bounds(blob,hd['cellSize'],hd['columns'],n)
    scales=list(hd.get('frameScales')or[1.0]*n)
    pivots=list(hd.get('framePivots')or[{'x':hd['pivotX'],'y':hd['pivotY']-hd.get('groundingPixels',0)/hd['cellSize']}for _ in range(n)])
    old_scales=list(scales);old_pivots=list(pivots);done=set();directions=[]
    idle,walk=native['clips'][:2]
    stand=next(c for c in native['clips'] if c['key'] in ('stand','action_00'))
    for d in range(len(idle['directions'])):
        frames=sorted(set(idle['directions'][d]['frames']+walk['directions'][d]['frames']))
        ref=stand['directions'][d]['frames'][0]
        ch=cb[ref][3]-cb[ref][1];hh=hb[ref][3]-hb[ref][1]
        ratio=hh*old_scales[ref]/ch
        deepest=max(cb[f][3]for f in frames)
        anchor=((hb[ref][0]+hb[ref][2])/2-old_pivots[ref]['x']*hd['cellSize'])*old_scales[ref]
        for f in frames:
            if f in done:continue # opposite profile is the same native cel, mirrored by the renderer
            scale=old_scales[ref] if f==ref else ratio*(cb[f][3]-cb[f][1])/(hb[f][3]-hb[f][1])
            native_air=deepest-cb[f][3]
            px=old_pivots[ref]['x'] if f==ref else ((hb[f][0]+hb[f][2])/2-(anchor+((cb[f][0]+cb[f][2]-cb[ref][0]-cb[ref][2])/2)*ratio)/scale)/hd['cellSize']
            # Half a scaled HD pixel at support; native air/bob distance retained.
            py=(hd['cellSize']-hb[f][3]-(.5+native_air*ratio)/scale)/hd['cellSize']
            scales[f]=scale;pivots[f]={'x':px,'y':py};done.add(f)
            assert 0<scale<4 and 0<px<1 and 0<py<1,(key,f,scale,px,py)
            actual=(hd['cellSize']-hb[f][3]-py*hd['cellSize'])*scale
            assert abs(actual-(.5+native_air*ratio))<1e-8
        directions.append({'direction':d,'reference':ref,'nativeAirPixels':[deepest-cb[f][3]for f in walk['directions'][d]['frames']], 'nativeToHdRatio':ratio})
    assert len(done)==n
    mismatch=any(abs(a-b)>1e-10 for a,b in zip(old_scales,scales))or any(abs(a[k]-b[k])>1e-10 for a,b in zip(old_pivots,pivots)for k in ['x','y'])
    if check:assert not mismatch,(key,'recalibration needed')
    elif mismatch:
        backup(hp);hd['frameScales']=scales;hd['framePivots']=pivots
        hp.write_text(json.dumps(hd,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    return dict(bank=key,frames=n,changed=mismatch,originalSource=native['source'],townSha=EXPECTED,atlasSha=digest(blob),nativePngSha=digest(np.with_suffix('.png')),directions=directions)

def main():
    ap=argparse.ArgumentParser();ap.add_argument('--check',action='store_true');args=ap.parse_args()
    town=native_town();reports=[restore(k,n,town,args.check)for k,n in BANKS.items()]
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/('native-motion-check.json'if args.check else'native-motion-result.json')).write_text(json.dumps(reports,indent=2)+'\n',encoding='utf-8')
    print(('CHECK PASS'if args.check else'UPDATED'),len(reports),'banks',sum(r['frames']for r in reports),'frames')
if __name__=='__main__':main()
