"""Pack corrected, alternating Koh gait art without changing playback or Classic."""
import hashlib
import json
import shutil
import statistics
from pathlib import Path
from PIL import Image, ImageDraw
from pack_koh_directional_atlas import read_page

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'ArtExperiments/KohWalkHD/AlternatingGait-v2'
DEST = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png'

def bbox(im):
    return im.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()

def study_rows(path, count):
    """Crop generated one/two-row repair studies; never repaint character pixels."""
    im=Image.open(path).convert('RGBA')
    alpha=im.getchannel('A').point(lambda a:255 if a>=128 else 0)
    bands=[]
    start=None
    for y in range(im.height+1):
        active=y<im.height and alpha.crop((0,y,im.width,y+1)).getbbox() is not None
        if active and start is None:start=y
        elif not active and start is not None:
            if y-start>20:bands.append((start,y))
            start=None
    assert len(bands)==count,(path,bands)
    rows=[]
    for y0,y1 in bands:
        xb=[];start=None
        for x in range(im.width+1):
            active=x<im.width and alpha.crop((x,y0,x+1,y1)).getbbox() is not None
            if active and start is None:start=x
            elif not active and start is not None:
                if x-start>10:xb.append((start,x))
                start=None
        assert len(xb)==4,(path,xb)
        row=[]
        for x0,x1 in xb:
            tile=im.crop((x0,y0-2,x1,y1+2));b=bbox(tile)
            head=tile.getchannel('A').point(lambda a:255 if a>=128 else 0).crop((0,b[1],tile.width,b[1]+max(12,(b[3]-b[1])//4))).getbbox()
            row.append((tile,b,(head[0]+head[2])/2,(x0,y0-2,x1,y1+2)))
        rows.append(row)
    return rows

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    backup = OUT / 'backup'
    backup.mkdir(exist_ok=True)
    for path in (DEST, DEST.with_suffix('.json')):
        if not (backup / path.name).exists():
            shutil.copy2(path, backup / path.name)
    original = Image.open(backup / DEST.name).convert('RGBA')
    atlas = original.copy()
    records = []
    for action, start, duration in [('walk', 1, 125), ('run', 9, 100)]:
        raw = Image.open(OUT / (action+'-raw.png')).convert('RGBA')
        raw.putalpha(raw.getchannel('A').point(lambda a: 0 if a < 32 else a))
        raw.save(OUT / (action+'-source.png'))
        rows, info = read_page(OUT / (action+'-source.png'), 4)
        if action=='walk':
            rows[0]=study_rows(OUT/'front-key-study.png',1)[0]
            rows[4]=study_rows(OUT/'back-key-study.png',1)[0]
        else:
            repairs=study_rows(OUT/'run-front-back-study.png',2)
            rows[0],rows[4]=repairs
        diagonal_path=OUT/(action+'-diagonals.png')
        if diagonal_path.exists():
            for index, repaired in zip((1,3,5,7),study_rows(diagonal_path,4)):
                rows[index]=repaired
        for row, tiles in enumerate(rows):
            old_bounds = [bbox(original.crop((c*192,row*192,(c+1)*192,(row+1)*192))) for c in range(start,start+8)]
            scale = statistics.median(b[3]-b[1] for b in old_bounds) / statistics.median(t[1][3]-t[1][1] for t in tiles)
            row_bottom = max(t[1][3]+t[3][1] for t in tiles)
            for phase in range(8):
                # Four anatomically authored key poses, held for two ticks each.
                # This is a full left/right stride, not the old repeated one-leg half-cycle.
                tile, b, head, rect = tiles[phase//2]
                # Keep shared scale and authored vertical motion; anchor the head, not a swinging foot.
                assert not ((b[1] == 0 and rect[1] == 0) or (b[3] == tile.height and rect[3] == raw.height)), (action,row,phase,'clipped source')
                tile = tile.crop(b).resize((round((b[2]-b[0])*scale),round((b[3]-b[1])*scale)), Image.Resampling.LANCZOS)
                target = Image.new('RGBA',(192,192))
                x = round(96-(head-b[0])*scale)
                y = round(176-(row_bottom-(rect[1]+b[1]))*scale)
                target.alpha_composite(tile,(x,y))
                tb = bbox(target)
                assert tb and min(tb[:2]) > 0 and max(tb[2:]) < 192, (action,row,phase,tb)
                atlas.paste(target,((start+phase)*192,row*192))
                records.append(dict(action=action,row=row,phase=phase,bounds=tb,scale=scale,source_rect=rect))
        previews=[]
        contact=Image.new('RGB',(8*192,8*208),'#293641')
        draw=ImageDraw.Draw(contact)
        for phase in range(8):
            frame=Image.new('RGBA',(768,384),'#293641')
            for row in range(8):
                tile=atlas.crop(((start+phase)*192,row*192,(start+phase+1)*192,(row+1)*192))
                frame.alpha_composite(tile,((row%4)*192,(row//4)*192))
                contact.paste(tile,(phase*192,row*208),tile)
                draw.text((phase*192+4,row*208+192),str(phase+1),fill='white')
            previews.append(frame.convert('RGB'))
        previews[0].save(OUT/(action+'-preview.gif'),save_all=True,append_images=previews[1:],duration=duration,loop=0)
        contact.save(OUT/(action+'-phases.png'))
    depth_checks=[]
    for action,start in [('walk',1),('run',9)]:
        for row in (0,4):
            depths=[]
            for phase in range(8):
                cel=atlas.crop(((start+phase)*192,row*192,(start+phase+1)*192,(row+1)*192))
                alpha=cel.getchannel('A').point(lambda a:255 if a>=128 else 0)
                feet=alpha.crop((0,125,192,192)).getbbox()
                lx=round(feet[0]+(feet[2]-feet[0])*.25)
                rx=round(feet[0]+(feet[2]-feet[0])*.75)
                # Sample boot centers; a large toe can cross the pelvis centerline.
                left=alpha.crop((lx-1,125,lx+2,192)).getbbox()
                right=alpha.crop((rx-1,125,rx+2,192)).getbbox()
                assert left and right,(action,row,phase,'missing boot')
                depths.append(left[3]-right[3])
            assert min(depths)<=-3 and max(depths)>=3,(action,row,'same leading foot',depths)
            depth_checks.append(dict(action=action,row=row,leftMinusRightBootDepth=depths,alternating=True))
    atlas.save(OUT/'KohLocomotion.png')
    shutil.copy2(OUT/'KohLocomotion.png',DEST)
    assert DEST.with_suffix('.json').read_bytes()==(backup/'KohLocomotion.json').read_bytes()
    report=dict(frames=136,redrawn=128,uniqueGaitPoses=64,keysPerCycle=4,heldTicksPerKey=2,idlePreserved=8,layoutPreserved=True,bootDepthChecks=depth_checks,sha256=hashlib.sha256(DEST.read_bytes()).hexdigest(),records=records)
    (OUT/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in report.items() if k!='records'}))

if __name__=='__main__':
    main()
