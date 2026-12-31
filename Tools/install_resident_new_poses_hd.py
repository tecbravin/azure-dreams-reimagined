"""Append portrait-inspired remake poses without changing existing resident frames.

Sources and plans: ArtExperiments/HDBase/{weedy,mia,wreath,vivian}/new-poses.
Generated rows: ArtExperiments/ResidentsNewPosesHD/raw. Run prepare, posecheck,
inspect, then --install. Original compressed blocks are preserved when aligned.
"""
import argparse, gzip, io, json, math, shutil, struct
from pathlib import Path
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1]
W=P/'ArtExperiments/ResidentsNewPosesHD'
RES=P/'Assets/AzureDreams/Resources'
MANIFEST=RES/'Reimagined/hd_streamed.txt'

def decode(raw,w,h,dxt1):
    header=bytearray(128);header[:4]=b'DDS '
    struct.pack_into('<7I',header,4,124,0x81007,h,w,((w+3)//4)*((h+3)//4)*(8 if dxt1 else 16),0,0)
    struct.pack_into('<II4s',header,76,32,4,b'DXT1' if dxt1 else b'DXT5')
    struct.pack_into('<I',header,108,0x1000)
    return Image.open(io.BytesIO(header+raw)).convert('RGBA').transpose(Image.Transpose.FLIP_TOP_BOTTOM)

def prepare(who):
    plan=json.loads((P/f'ArtExperiments/HDBase/{who}/new-poses/pose-plan.json').read_text())
    cell=plan['cell']; sheet=Image.new('RGBA',(cell*3,cell*len(plan['poses'])))
    frames=[]; records=[]
    for row,pose in enumerate(plan['poses']):
        path=W/'raw'/f"{who}-{pose['id']}.png"
        extracted=W/f"{who}-{pose['id']}-extracted.png"
        if extracted.exists(): path=extracted
        if not path.exists(): raise ValueError(f'Missing row: {path}')
        im=Image.open(path).convert('RGBA')
        for index,view in enumerate(pose['views']):
            part=im.crop((round(index*im.width/len(pose['views'])),0,round((index+1)*im.width/len(pose['views'])),im.height))
            yy,xx=np.where(np.asarray(part)[...,3]>=128)
            assert len(xx),(who,pose['id'],view)
            part=part.crop((int(xx.min()),int(yy.min()),int(xx.max()+1),int(yy.max()+1)))
            height=plan['idleMeasure'][view]['height'];width=round(part.width*height/part.height)
            assert width<cell-4,(who,width)
            part=part.resize((width,height),Image.Resampling.LANCZOS)
            cel=Image.new('RGBA',(cell,cell));cel.paste(part,((cell-width)//2,plan['pivotRow']-height))
            col=['front','side','back'].index(view);sheet.paste(cel,(col*cell,row*cell))
            records.append(dict(pose=pose['id'],view=view));frames.append(cel)
    sheet.save(W/f'{who}-poses.png')
    return plan,frames,records

def backup(path):
    before=W/'Before'/path.relative_to(P)
    if path.exists() and not before.exists():
        before.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,before)
    return before

def install(who,plan,frames,records):
    from build_streamed_hd_art import bleed,encode_chain
    from fix_minigame_resident_grounding import measure
    key='Town/Residents/Retail/'+plan['bank']
    embedded=RES/('BaseGameData/'+key+'.bytes')
    blob=embedded if embedded.exists() else P/('Assets/StreamingAssets/HdArt/'+key+'.dxt5z')
    meta=RES/('Reimagined/'+key+'.json');info=P/('Validation/HdMove/Info/'+key+'.dxt5z.info')
    import pack_resident_atlases
    pack_resident_atlases.require_grid(blob.relative_to(pack_resident_atlases.BLOBS).with_suffix('').as_posix())
    old=json.loads(backup(meta).read_text());oldraw=gzip.decompress(backup(blob).read_bytes())
    before=backup(MANIFEST)
    fields=next(l.split('\t') for l in before.read_text().splitlines() if l.startswith(key+'\t'))
    width,oh=map(int,fields[1:3]);cell=old['cellSize'];count=old['frameCount'];total=count+len(frames)
    assert fields[7]=='0','Preservation currently supports DXT5 resident banks'
    height=max(oh,math.ceil(total/8)*cell)
    atlas=Image.new('RGBA',(width,height));atlas.paste(decode(oldraw,width,oh,False),(0,0))
    for i,cel in enumerate(frames,count):atlas.paste(cel,(i%8*cell,i//8*cell))
    atlas.save(W/f'{who}-atlas.png')
    pixels=np.asarray(atlas).copy();pixels[pixels[...,3]<32]=0
    raw=bytearray(encode_chain(np.ascontiguousarray(np.flipud(bleed(pixels))),1))
    oo=no=0;preserved=[];level=0;ww=width;hh=height;oldh=oh
    while (hh-oldh)%4==0 and cell%(4*2**level)==0 and ww>=4 and oldh>=4:
        stride=((ww+3)//4)*16;size=((oldh+3)//4)*stride;target=no+(hh-oldh)//4*stride
        # Only occupied original rows are copied: old trailing empty cells may now contain new art.
        fullrows=count//8; occupied=fullrows*cell//(2**level)
        occupiedBlocks=(occupied+3)//4
        start=target+size-occupiedBlocks*stride
        source=oo+size-occupiedBlocks*stride
        raw[start:start+occupiedBlocks*stride]=oldraw[source:source+occupiedBlocks*stride]
        # Preserve populated cells in the final partial row, block aligned at this level.
        if count%8 and cell%(4*2**level)==0:
            ch=cell//(2**level);cw=ch;blocks=count%8*cw//4
            for y in range(ch//4):
                dst=target+(oldh//4-occupiedBlocks-ch//4+y)*stride
                src=oo+(oldh//4-occupiedBlocks-ch//4+y)*stride
                raw[dst:dst+blocks*16]=oldraw[src:src+blocks*16]
        preserved.append(level);oo+=size;no+=((hh+3)//4)*stride
        level+=1;ww=max(1,ww//2);hh=max(1,hh//2);oldh=max(1,oldh//2)
    bottoms=measure(raw,width,height,cell,total)
    data=json.loads(json.dumps(old));data['frameCount']=total
    if not data.get('framePivots'):
        pivot=dict(x=old['pivotX'],y=old['pivotY']-old.get('groundingPixels',0)/cell)
        data['framePivots']=[dict(pivot) for _ in range(count)]
    if not data.get('frameScales'):data['frameScales']=[1.0]*count
    data['framePivots'] += [dict(x=.5,y=(bottoms[i]-.5)/cell) for i in range(count,total)]
    data['frameScales'] += [1.0]*len(frames)
    idle=next(c for c in old['clips'] if c['key']=='idle');dirs=len(idle['directions'])
    for pose in plan['poses']:
        views={r['view']:count+i for i,r in enumerate(records) if r['pose']==pose['id']}
        # Wreath's 8 directions use front=2/back=6. Diagonals retain their old idle.
        slots={0:'side',1:'front',2:'side',3:'back'} if dirs==4 else {0:'side',2:'front',4:'side',6:'back'}
        sequences=[]
        for d in range(dirs):
            frame=views.get(slots.get(d),idle['directions'][d]['frames'][0])
            sequences.append(dict(frames=[frame],ticks=[60],loop=True))
        data['clips'].append(dict(key='pose_'+pose['id'],directions=sequences))
    assert data['clips'][:len(old['clips'])]==old['clips']
    blob.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0));meta.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    lines=MANIFEST.read_text().splitlines()
    for i,line in enumerate(lines):
        if line.startswith(key+'\t'):
            f=line.split('\t');f[1:3]=[str(width),str(height)];lines[i]='\t'.join(f)
    MANIFEST.write_text('\n'.join(lines)+'\n',encoding='utf-8')
    if info.exists():
        backup(info);f=info.read_text().strip().split('\t');f[:2]=[str(width),str(height)];info.write_text('\t'.join(f)+'\n')
    result=dict(who=who,newFrames=len(frames),totalFrames=total,dimensions=[width,height],preservedMipLevels=preserved,editor='pending',records=records)
    (W/f'{who}-result.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('who',choices=['weedy','mia','wreath','vivian','patty','selfi','fur','cherrl','cherrl_nurse']);parser.add_argument('--install',action='store_true');args=parser.parse_args()
    plan,frames,records=prepare(args.who)
    if args.install:install(args.who,plan,frames,records)
