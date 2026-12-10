"""Pack Nico's seven remake poses, append HD clips without replacing retail frames.

References: ArtExperiments/HDBase/nico/new-poses/README-GPT.md.
Run first without --install; inspect poses.png and run hd_frame_base posecheck.
"""
import argparse
import gzip
import hashlib
import json
import shutil
from pathlib import Path
import numpy as np
from PIL import Image

P = Path(__file__).resolve().parents[1]
W = P / 'ArtExperiments/NicoNewPosesHD'
KEY = 'Town/Residents/Retail/niko'
RES = P / 'Assets/AzureDreams/Resources'
META = RES / ('Reimagined/'+KEY+'.json')
BLOB = P / ('Assets/StreamingAssets/HdArt/'+KEY+'.dxt5z')
MANIFEST = RES / 'Reimagined/hd_streamed.txt'
INFO = P / ('Validation/HdMove/Info/'+KEY+'.dxt5z.info')

def prepare():
    plan = json.loads((P/'ArtExperiments/HDBase/nico/new-poses/pose-plan.json').read_text())
    sheet = Image.new('RGBA', (864, 2016))
    frames, records = [], []
    for row, pose in enumerate(plan['poses']):
        raw = Image.open(W/'raw'/f"{pose['id']}.png").convert('RGBA')
        for index, view in enumerate(pose['views']):
            col = ['front','side','back'].index(view)
            part = raw.crop((round(index*raw.width/len(pose['views'])), 0,
                             round((index+1)*raw.width/len(pose['views'])), raw.height))
            yy, xx = np.where(np.asarray(part)[...,3] >= 128)
            assert len(xx), (pose['id'], view)
            part = part.crop((int(xx.min()),int(yy.min()),int(xx.max()+1),int(yy.max()+1)))
            height = plan['idleMeasure'][view]['height']
            width = round(part.width*height/part.height)
            assert width < 280, (pose['id'], width)
            part = part.resize((width,height),Image.Resampling.LANCZOS)
            cel = Image.new('RGBA',(288,288))
            cel.paste(part,((288-width)//2,230-height))
            sheet.paste(cel,(col*288,row*288))
            records.append(dict(pose=pose['id'],view=view,frame=48+len(frames)))
            frames.append(cel)
    assert len(frames)==14
    sheet.save(W/'poses.png')
    return frames, records

def install(frames, records):
    from build_streamed_hd_art import bleed, encode_chain
    from fix_minigame_resident_grounding import measure
    paths = [META,BLOB,MANIFEST,INFO]
    for path in paths:
        before = W/'Before'/path.relative_to(P)
        if path.exists() and not before.exists():
            before.parent.mkdir(parents=True,exist_ok=True)
            shutil.copy2(path,before)
    old = json.loads((W/'Before'/META.relative_to(P)).read_text())
    oldraw = gzip.decompress((W/'Before'/BLOB.relative_to(P)).read_bytes())
    assert old['frameCount']==48 and old['cellSize']==288
    native = [RES/(KEY+'.png'),RES/(KEY+'.json')]
    hashes = [hashlib.sha256(p.read_bytes()).hexdigest() for p in native]
    atlas=Image.new('RGBA',(2304,2304))
    # Preview source only; the original compressed blocks are copied back below.
    atlas.paste(Image.open(P/('Validation/HdMove/Originals/'+KEY+'.png')).convert('RGBA'),(0,0))
    for i,cel in enumerate(frames,48):
        atlas.paste(cel,(i%8*288,i//8*288))
    atlas.save(W/'niko.png')
    px=np.asarray(atlas).copy(); px[px[...,3]<32]=0
    raw=bytearray(encode_chain(np.ascontiguousarray(np.flipud(bleed(px))),1))
    oldoff=newoff=0
    preserved=[]
    for level in range(5):
        width=2304>>level; oh=1728>>level; nh=2304>>level
        stride=((width+3)//4)*16
        size=((oh+3)//4)*stride
        target=newoff+(nh-oh)//4*stride
        raw[target:target+size]=oldraw[oldoff:oldoff+size]
        assert raw[target:target+size]==oldraw[oldoff:oldoff+size]
        preserved.append(level)
        oldoff+=size; newoff+=((nh+3)//4)*stride
    bottoms=measure(raw,2304,2304,288,62)
    data=json.loads(json.dumps(old))
    data['frameCount']=62
    for name in ['wave','shy','parcel','think','pout','playful','look_back']:
        views={r['view']:r['frame'] for r in records if r['pose']==name}
        ids=[views.get('side',44),views.get('front',42),views.get('side',44),views.get('back',46)]
        data['clips'].append(dict(key='pose_'+name,directions=[dict(frames=[f],ticks=[60],loop=True) for f in ids]))
    data['framePivots']+= [dict(x=.5,y=(bottoms[i]-.5)/288) for i in range(48,62)]
    data['frameScales']+= [1.0]*14
    assert data['clips'][:len(old['clips'])]==old['clips']
    assert data['framePivots'][:48]==old['framePivots']
    BLOB.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0))
    META.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    lines=MANIFEST.read_text(encoding='utf-8-sig').splitlines()
    matches=0
    for i,line in enumerate(lines):
        fields=line.split('\t')
        if fields[0]==KEY:
            fields[1:3]=['2304','2304']; lines[i]='\t'.join(fields); matches+=1
    assert matches==1
    MANIFEST.write_text('\n'.join(lines)+'\n',encoding='utf-8')
    if INFO.exists():
        fields=INFO.read_text().strip().split('\t'); fields[:2]=['2304','2304']
        INFO.write_text('\t'.join(fields)+'\n',encoding='utf-8')
    assert hashes==[hashlib.sha256(p.read_bytes()).hexdigest() for p in native]
    result=dict(status='offline PASS; Editor pending',newFrames=14,totalFrames=62,
                preservedOriginalMipLevels=preserved,classicUnchanged=True,records=records,
                blobBytes=BLOB.stat().st_size,dimensions=[2304,2304])
    (W/'result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(result))

if __name__=='__main__':
    parser=argparse.ArgumentParser(); parser.add_argument('--install',action='store_true')
    args=parser.parse_args(); frames,records=prepare()
    if args.install: install(frames,records)
