"""Technically pack imagegen Patty poses into the original36-frame/timing layout."""
from pathlib import Path
from collections import defaultdict
import hashlib,json
import numpy as np
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/PattyHD/FullSheet-v1'
N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def split(path, rows, cols, count=None):
    """Connected alpha runs retain weapons crossing nominal grid boundaries."""
    im = Image.open(path).convert('RGBA')
    a = np.array(im)
    visible = a[:, :, 3] >= 16
    parents, runs, prior = [], [], []

    def find(n):
        while parents[n] != n:
            parents[n] = parents[parents[n]]
            n = parents[n]
        return n

    for y, row in enumerate(visible):
        edges = np.diff(np.pad(row.astype(np.int8), (1, 1)))
        starts, ends = np.where(edges == 1)[0], np.where(edges == -1)[0]
        current = []
        for left, right in zip(starts.tolist(), ends.tolist()):
            n = len(runs)
            runs.append((y, left, right))
            parents.append(n)
            current.append(n)
            for p in prior:
                py, pl, pr = runs[p]
                if pl <= right and pr >= left:
                    parents[find(n)] = find(p)
        prior = current
    groups = defaultdict(list)
    for n, run in enumerate(runs):
        groups[find(n)].append(run)
    assigned = defaultdict(list)
    for group in groups.values():
        area = sum(r-l for _, l, r in group)
        if area < 12:
            continue
        cx = sum((l+r)/2*(r-l) for _, l, r in group)/area
        cy = sum(y*(r-l) for y, l, r in group)/area
        c = min(cols-1, int(cx / im.width * cols))
        r = min(rows-1, int(cy / im.height * rows))
        assigned[r, c].extend(group)
    cells, reports = {}, []
    for r in range(rows):
        for c in range(cols):
            if count is not None and r*cols+c >= count:
                continue
            group = assigned[r, c]
            if not group:
                raise ValueError(f'Missing {path} {r}/{c}')
            left = min(l for _, l, _ in group)
            right = max(rr for _, _, rr in group)
            top = min(y for y, _, _ in group)
            bottom = max(y for y, _, _ in group)+1
            if left <= 0 or top <= 0 or right >= im.width or bottom >= im.height:
                raise ValueError(f'Clipped outer image: {path.name} {r}/{c} {(left,top,right,bottom)}')
            out = np.zeros((bottom-top, right-left, 4), dtype=np.uint8)
            for y, l, rr in group:
                out[y-top, l-left:rr-left] = a[y, l:rr]
            cells[r, c] = Image.fromarray(out)
            reports.append(dict(row=r, column=c, sourceBounds=[left, top, right, bottom]))
    return cells, reports


def main():
 grids={name:split(R/'raw'/f'{name}.png',3,cols)[0]for name,cols in [('walk',7),('actions',5)]}
 mapping={}
 for d in range(3):
  for c in range(7):mapping[d*7+c]=('walk',d,c)
  for c in range(5):mapping[21+d*5+c]=('actions',d,c)
 native=Image.open(N/'paty.png').convert('RGBA');manifest=json.loads((N/'paty.json').read_text())
 def hair(im):
  a=np.asarray(im);c=a[:,:,:3].astype(float);m=(a[:,:,3]>127)&(c[:,:,0]>c[:,:,1]*1.25)&(c[:,:,2]>c[:,:,1]*1.1)
  m[int(im.height*.5):]=False;yy,xx=np.where(m)
  if not len(xx):raise ValueError('Missing pink hair')
  return xx.max()-xx.min()+1
 atlas=Image.new('RGBA',(3456,2160));frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for f in range(36):
  sheet,d,c=mapping[f];im=grids[sheet][d,c];neutral=grids['walk'][d,3];nf=d*7+3
  old= native.crop((nf%8*64,nf//8*64,nf%8*64+64,nf//8*64+64)).getbbox()
  bounds=native.crop((f%8*64,f//8*64,f%8*64+64,f//8*64+64)).getbbox()
  ratio=hair(neutral)/hair(im);sx=(old[2]-old[0])*6/neutral.width;sy=(old[3]-old[1])*6/neutral.height*(1.01 if d==0 else 1)
  w,h=round(im.width*sx*ratio),round(im.height*sy*ratio)
  fit=min(1,(bounds[3]*6+20)/h,400/w);w,h=round(w*fit),round(h*fit)
  im=im.resize((w,h),Image.Resampling.LANCZOS)
  # Source cels retain native bounce and ground anchor; same frame IDs drive all actions.
  x=round((bounds[0]+bounds[2])*3+24-w/2);y=round(bounds[3]*6+24-h)
  if min(x,y)<0 or x+w>432 or y+h>432:raise ValueError(f'Clipped pose{f}:{x,y,w,h}')
  frame=Image.new('RGBA',(432,432));frame.alpha_composite(im,(x,y));frame.save(R/'frames'/f'Patty_pose{f:03d}.png');frames[f]=frame
  atlas.alpha_composite(frame,(f%8*432,f//8*432));report.append(dict(frame=f,source=[sheet,d,c],bounds=frame.getbbox(),hairScale=ratio))
 O.mkdir(parents=True,exist_ok=True);atlas.save(O/'paty.png');atlas.save(R/'Patty-HD-complete.png')
 # 24px padding all around keeps fine forelock tips inside HD cells. PPU stays6x.
 manifest['pivotX']=(manifest['pivotX']*64*6+24)/432;manifest['pivotY']=(manifest['pivotY']*64*6+24)/432
 manifest['cellSize']=432;manifest['groundingPixels']*=6;manifest['pixelsPerUnitScale']=6
 # Preserve owner-approved per-cel size/foot calibration when repacking unchanged art.
 calibration=R.parent/'ScaleConsistency-v2/paty.json'
 if calibration.exists():
  calibrated=json.loads(calibration.read_text())
  if calibrated['cellSize']!=432 or calibrated['frameCount']!=36:raise ValueError('Patty calibration layout mismatch')
  for key in ['frameScales','framePivots']:manifest[key]=calibrated[key]
 (O/'paty.json').write_text(json.dumps(manifest,indent=2));(R/'Patty-HD-complete.json').write_text(json.dumps(manifest,indent=2));(R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [N/'paty.png',N/'paty.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 gif=[]
 for phase in range(8):
  out=Image.new('RGB',(640,192),(38,42,50))
  for d in range(4):
   f=manifest['clips'][1]['directions'][d]['frames'][phase];pic=frames[f].resize((160,160));pic=ImageOps.mirror(pic)if d==2 else pic;out.paste(pic,(d*160,16),pic)
  gif.append(out)
 gif[0].save(R/'Patty-walk.gif',save_all=True,append_images=gif[1:],duration=100,loop=0,disposal=2)
 print('Patty36poses/12nativeClips/4directions installed; original clips and ticks retained.')
if __name__=='__main__':
 main()
 from stabilize_patty_front_hair import R as hair_root,build as stabilize_hair
 if (hair_root/'registration.json').exists():stabilize_hair()
