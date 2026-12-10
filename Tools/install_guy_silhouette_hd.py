"""Pack Guy HD artwork against the authenticated HDBase/guy silhouettes.

Generated rows stay in ArtExperiments/GuySilhouetteHD/raw. This tool registers
their bounds, measures silhouette overlap, then replaces only the streamed HD
gy bank when all 60 frames pass. Original frame IDs and clip timing stay fixed.
"""
import argparse,gzip,hashlib,json,shutil
from pathlib import Path
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1]
W=P/'ArtExperiments/GuySilhouetteHD'
B=P/'ArtExperiments/HDBase/guy'
RES=P/'Assets/AzureDreams/Resources'
KEY='Town/Residents/Retail/gy'

def bounds(image):
    yy,xx=np.where(np.asarray(image)[...,3]>=128)
    if not len(xx): raise ValueError('Empty generated cel')
    return int(xx.min()),int(yy.min()),int(xx.max()+1),int(yy.max()+1)

def register(part,frame):
    ref=Image.open(B/'frames'/f'f{frame:03}_smooth.png').convert('RGBA')
    x,y,right,bottom=bounds(ref)
    part=part.crop(bounds(part)).resize((right-x,bottom-y),Image.Resampling.LANCZOS)
    out=Image.new('RGBA',(768,768));out.paste(part,(x,y))
    return out

def prepare():
    frames={};reports=[];jobs=json.loads((W/'jobs.json').read_text())
    (W/'frames').mkdir(exist_ok=True)
    for job in jobs:
        path=W/'raw'/(job['name']+'.png')
        if not path.exists():continue
        raw=Image.open(path).convert('RGBA');cols=len(job['frames'])
        for col,frame in enumerate(job['frames']):
            override=W/'raw'/f'f{frame:03}.png'
            part=Image.open(override).convert('RGBA') if override.exists() else raw.crop((round(col*raw.width/cols),0,round((col+1)*raw.width/cols),raw.height))
            frames[frame]=register(part,frame)
    native=Image.open(RES/(KEY+'.png')).convert('RGBA')
    for frame,image in frames.items():
        original=np.asarray(native.crop((frame%8*96,frame//8*96,(frame%8+1)*96,(frame//8+1)*96)))[...,3]>0
        got=np.asarray(image.resize((96,96),Image.Resampling.BOX))[...,3]>=128
        iou=float((original&got).sum()/(original|got).sum())
        image.save(W/'frames'/f'f{frame:03}.png')
        reports.append(dict(frame=frame,iou=round(iou,4),passed=iou>=.8))
    plan=json.loads((B/'layout.json').read_text())
    for sheet in plan['sheets']:
        atlas=Image.new('RGBA',(sheet['cols']*768,sheet['rows']*768))
        for c in sheet['cells']:
            if c['frame'] in frames:atlas.paste(frames[c['frame']],(c['col']*768,c['row']*768))
        atlas.save(W/(sheet['clip']+'.png'))
    (W/'conformance.json').write_text(json.dumps(reports,indent=2))
    print(json.dumps(dict(frames=len(frames),missing=sorted(set(range(60))-frames.keys()),failed=[r for r in reports if not r['passed']])))
    return frames,reports

def install(frames,reports):
    from build_streamed_hd_art import bleed,encode_chain
    from fix_minigame_resident_grounding import measure
    assert set(frames)==set(range(60)),'All 60 frames required'
    assert all(r['passed'] for r in reports),'Regenerate failed silhouettes'
    classic=[RES/(KEY+'.png'),RES/(KEY+'.json')]
    hashes={str(p.relative_to(P)):hashlib.sha256(p.read_bytes()).hexdigest() for p in classic}
    blob=P/('Assets/StreamingAssets/HdArt/'+KEY+'.dxt5z');meta=RES/('Reimagined/'+KEY+'.json')
    for path in [blob,meta]:
        before=W/'Before'/path.relative_to(P)
        if not before.exists():before.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,before)
    data=json.loads((W/'Before'/meta.relative_to(P)).read_text())
    cell=data['cellSize'];assert cell==324 and data['frameCount']==60
    atlas=Image.new('RGBA',(2592,2592))
    for frame,image in frames.items():atlas.paste(image.resize((cell,cell),Image.Resampling.LANCZOS),(frame%8*cell,frame//8*cell))
    atlas.save(W/'gy.png');pixels=np.asarray(atlas).copy();pixels[pixels[...,3]<32]=0
    raw=encode_chain(np.ascontiguousarray(np.flipud(bleed(pixels))),1)
    width=height=2592;expected=0
    while True:
        expected+=((width+3)//4)*((height+3)//4)*16
        if width==height==1:break
        width=max(1,width//2);height=max(1,height//2)
    assert len(raw)==expected,'Incomplete compressed mip chain'
    bottoms=measure(raw,2592,2592,cell,60)
    data['framePivots']=[dict(x=data['pivotX'],y=(b-.5)/cell) for b in bottoms]
    blob.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0));meta.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    assert all(hashlib.sha256((P/p).read_bytes()).hexdigest()==digest for p,digest in hashes.items())
    assert data['clips']==json.loads((W/'Before'/meta.relative_to(P)).read_text())['clips']
    result=dict(frames=60,dimensions=[2592,2592],blobBytes=blob.stat().st_size,
                meanIou=round(sum(r['iou'] for r in reports)/60,4),allPassed=True,editor='pending',
                classicHashes=hashes,clipsAndTicksPreserved=True,mipChainValid=True)
    (W/'result.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--install',action='store_true');args=parser.parse_args()
    frames,reports=prepare()
    if args.install:install(frames,reports)
