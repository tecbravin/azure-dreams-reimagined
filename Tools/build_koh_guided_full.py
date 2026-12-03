"""Assemble the native-guided Koh HD locomotion sheet and explicit mirrored runtime rows."""
from pathlib import Path
import argparse,json,hashlib,shutil,re
import numpy as np
from PIL import Image,ImageFilter
from pack_koh_guided_test import register,scores
P=Path(__file__).resolve().parents[1];B=P/'ArtExperiments/KohHDBase';O=B/'FullSheet-v1';E=B/'ExperimentalReduced-v1'
COLS=[0,1,3,5,7]
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def prepare():
    for name in ['Generated','Frames','Prompts','Before','References']: (O/name).mkdir(parents=True,exist_ok=True)
    reduced=Image.open(E/'koh-hd-reduced-final.png').convert('RGBA')
    for r in range(3):
        for slot,c in enumerate(COLS):reduced.crop((slot*512,r*512,(slot+1)*512,(r+1)*512)).save(O/'Frames'/f'r{r:02d}-c{c:02d}.png')
    paths=['Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png','Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.json']
    baseline=O/'baseline.json'
    if not baseline.exists():
        hashes={}
        for rel in paths:
            for name in [rel,rel+'.meta']:
                src=P/name;hashes[name]=digest(src);shutil.copy2(src,O/'Before'/src.name)
        native=P/'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-locomotion.png';hashes[str(native.relative_to(P)).replace('\\','/')]=digest(native)
        baseline.write_text(json.dumps(hashes,indent=2))
    for name in ['smooth-sheet-x8.png','parts/parts-sheet-x8.png','outline-sheet-x8.png']:
        im=Image.open(B/name);im.resize((2176,640),Image.Resampling.NEAREST).save(O/'References'/Path(name).name)
    print('Prepared; approved15 seeds and backup preserved')
def assemble():
    sheet=Image.new('RGBA',(8704,2560));records=[];missing=[]
    for r in range(5):
        for c in range(17):
            ref=Image.open(B/'frames'/f'r{r:02d}_c{c:02d}_ref.png').convert('RGBA')
            raw=O/'Generated'/f'r{r:02d}-c{c:02d}.png';frame=O/'Frames'/f'r{r:02d}-c{c:02d}.png'
            if r<3 and c in COLS: final=Image.open(frame).convert('RGBA');processing='approved reduced'
            elif raw.exists():
                aligned=register(Image.open(raw),ref);arr=np.array(aligned)
                mask=ref.getchannel('A').point(lambda v:255 if v else 0).filter(ImageFilter.MaxFilter(17));arr[:,:,3]*=np.array(mask)>0;clipped=Image.fromarray(arr)
                sa,sc=scores(ref,aligned),scores(ref,clipped)
                useClip=sa['iou']<.80 and sc['iou']>sa['iou']
                final=clipped if useClip else aligned;processing='uniform registration+guide clip' if useClip else 'uniform registration'
            else:missing.append([r,c]);continue
            final.save(frame);sheet.paste(final,(c*512,r*512));records.append(dict(row=r,col=c,processing=processing,**scores(ref,final)))
    sheet.save(O/'koh-hd-sheet.png')
    report=dict(frames=len(records),expected=85,missing=missing,failed=[x for x in records if x['iou']<.80],meanIou=round(float(np.mean([x['iou']for x in records])),3),cells=records)
    (O/'conformance-selected.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items()if k!='cells'}))
    if missing:return
    # Source five views are mirror-safe. Runtime keeps its existing eight explicit rows.
    directions=[(0,False),(1,False),(2,False),(3,False),(4,False),(3,True),(2,True),(1,True)]
    # Match Classic's recovered run-pivot and sole-clearance corrections, baked into
    # the atlas so KohSpriteView's existing global HD pivot contract stays unchanged.
    code=(P/'Assets/AzureDreams/Scripts/KohSpriteView.cs').read_text(encoding='utf-8')
    block=code.split('RunPivotOffsets =',1)[1].split('};',1)[0]
    offsets=[tuple(map(int,x))for x in re.findall(r'new\((-?\d+),\s*(-?\d+)\)',block)];assert len(offsets)==40
    bottoms=json.loads((P/'Assets/AzureDreams/Resources/Tower/koh-retail-grounding.json').read_text())['locomotion']
    corrections=[]
    for r in range(5):
        row=[]
        for c in range(17):
            ox,oy=offsets[r*8+c-9]if c>=9 else (0,0)
            clearance=max(0.,bottoms[r*17+c]-(53+oy)+.25)
            row.append([ox,oy,clearance])
        corrections.append(row)
    runClearance=max(corrections[r][c][2]for r in range(5)for c in range(9,17))
    for r in range(5):
        for c in range(9,17):corrections[r][c][2]=runClearance
    runtime=Image.new('RGBA',(3264,1536))
    for dest,(src,mirror) in enumerate(directions):
        strip=sheet.crop((0,src*512,8704,(src+1)*512))
        for c in range(17):
            cell=strip.crop((c*512,0,(c+1)*512,512))
            ox,oy,clearance=corrections[src][c]
            shifted=Image.new('RGBA',(512,512));shifted.paste(cell,(-round(ox*8),-round((oy+clearance)*8)));cell=shifted
            if mirror:cell=cell.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            runtime.paste(cell.resize((192,192),Image.Resampling.LANCZOS),(c*192,dest*192))
    runtime.save(O/'KohLocomotion.png')
    (O/'runtime-grounding.json').write_text(json.dumps(dict(source='KohSpriteView.CreateRetailBodyFrame/RunPivotOffsets + koh-retail-grounding.json',runClearance=runClearance,sourceRowCorrections=corrections),indent=2))
    layout=dict(cellSize=192,pixelsPerUnit=144.0,pivotY=33.0,pivotX=[96.0]*136,rows=8,rowByOctant=[4,5,6,7,0,1,2,3],walkRate=8.0,runRate=10.0)
    (O/'KohLocomotion.json').write_text(json.dumps(layout,indent=2))
    for gait,start,duration in [('walk',1,125),('run',9,100)]:
        frames=[]
        for col in range(start,start+8):
            canvas=Image.new('RGBA',(960,384),(42,49,59,255))
            for row in range(8):
                cell=runtime.crop((col*192,row*192,(col+1)*192,(row+1)*192));canvas.alpha_composite(cell,((row%5)*192,(row//5)*192))
            frames.append(canvas.convert('RGB'))
        frames[0].save(O/f'{gait}-eight-directions.gif',save_all=True,append_images=frames[1:],duration=duration,loop=0,disposal=2)
def install():
    report=json.loads((O/'conformance-selected.json').read_text())
    if report['frames']!=85 or report['missing'] or report['failed']:raise SystemExit('Refusing incomplete/nonconforming art')
    baseline=json.loads((O/'baseline.json').read_text())
    native=P/'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-locomotion.png'
    assert digest(native)==baseline[native.relative_to(P).as_posix()]
    for name in ['KohLocomotion.png','KohLocomotion.json']:
        target=P/'Assets/AzureDreams/Resources/Reimagined/Tower'/name
        assert digest(target)==baseline[target.relative_to(P).as_posix()],f'Runtime changed concurrently: {target}'
    for name in ['KohLocomotion.png','KohLocomotion.json']:
        target=P/'Assets/AzureDreams/Resources/Reimagined/Tower'/name;shutil.copyfile(O/name,target)
    assert digest(native)==baseline[native.relative_to(P).as_posix()]
    result=dict(installed=True,classicUnchanged=True,sourceFrames=85,runtimeCells=136,layout=[17,8,192],backup=str(O/'Before'),files={name:digest(O/name)for name in ['KohLocomotion.png','KohLocomotion.json']})
    (O/'install-result.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))
if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('command',choices=['prepare','assemble','install']);args=ap.parse_args();globals()[args.command]()
