"""Technically pack imagegen Selfi poses into the original48-frame/timing layout."""
from pathlib import Path
from collections import defaultdict
import hashlib,json
import numpy as np
from PIL import Image,ImageOps
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SelfiHD/FullSheet-v1'
N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def split(path, rows, cols):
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
 grids={name:split(R/'raw'/f'{name}.png',3,cols)[0]for name,cols in [('idle',4),('walk',8)]}
 side=split(R/'raw/walk-side.png',2,4)[0]
 for c in range(8):grids['walk'][1,c]=side[c//4,c%4]
 mapping={}
 # Native four-facing order:left,front,left-mirrored,back; HD rows:front,left,back.
 for direction,d in enumerate([1,0,1,2]):
  for c in range(4):mapping[direction*4+c]=('idle',d,c)
  for c in range(8):mapping[16+direction*8+c]=('walk',d,c)
 native=Image.open(N/'selfy_equipped.png').convert('RGBA');manifest=json.loads((N/'selfy_equipped.json').read_text())
 def hair(im):
  a=np.asarray(im);c=a[:,:,:3].astype(float);m=(a[:,:,3]>127)&(c[:,:,0]>c[:,:,1]*1.3)&(c[:,:,2]>c[:,:,1]*1.3)&(c[:,:,2]>c[:,:,0]*.9)
  m[int(im.height*.45):]=False;yy,xx=np.where(m)
  if not len(xx):raise ValueError('Missing purple hat')
  return xx.max()-xx.min()+1
 atlas=Image.new('RGBA',(3072,2304));frames={};report=[];(R/'frames').mkdir(exist_ok=True)
 for f in range(48):
  sheet,d,c=mapping[f];im=grids[sheet][d,c];neutral=grids['idle'][d,0];nf=[4,0,12][d]
  old= native.crop((nf%8*96,nf//8*96,nf%8*96+96,nf//8*96+96)).getbbox()
  bounds=native.crop((f%8*96,f//8*96,f%8*96+96,f//8*96+96)).getbbox()
  ratio=hair(neutral)/hair(im);sx=(old[2]-old[0])*4/neutral.width;sy=(old[3]-old[1])*4/neutral.height
  w,h=round(im.width*sx*ratio),round(im.height*sy*ratio)
  fit=min(1,(bounds[3]*4-4)/h,360/w);w,h=round(w*fit),round(h*fit)
  im=im.resize((w,h),Image.Resampling.LANCZOS)
  # Source cels retain native bounce and ground anchor; same frame IDs drive all actions.
  x=round((bounds[0]+bounds[2])*2-w/2);y=round(bounds[3]*4-h)
  if min(x,y)<0 or x+w>384 or y+h>384:raise ValueError(f'Clipped pose{f}:{x,y,w,h}')
  frame=Image.new('RGBA',(384,384));frame.alpha_composite(im,(x,y));frame.save(R/'frames'/f'Selfi_pose{f:03d}.png');frames[f]=frame
  atlas.alpha_composite(frame,(f%8*384,f//8*384));report.append(dict(frame=f,source=[sheet,d,c],bounds=frame.getbbox(),hairScale=ratio))
 O.mkdir(parents=True,exist_ok=True);atlas.save(O/'selfy_equipped.png');atlas.save(R/'Selfi-HD-complete.png')
 manifest['cellSize']*=4;manifest['groundingPixels']*=4;manifest['pixelsPerUnitScale']=4
 from calm_heroine_idle import apply
 apply('selfy_equipped',manifest)
 (O/'selfy_equipped.json').write_text(json.dumps(manifest,indent=2));(R/'Selfi-HD-complete.json').write_text(json.dumps(manifest,indent=2));(R/'alignment.json').write_text(json.dumps(report,indent=2))
 hashes={str(f):hashlib.sha256(f.read_bytes()).hexdigest()for f in [N/'selfy_equipped.png',N/'selfy_equipped.json']};(R/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
 gif=[]
 for phase in range(8):
  out=Image.new('RGB',(640,192),(38,42,50))
  for d in range(4):
   f=manifest['clips'][1]['directions'][d]['frames'][phase];pic=frames[f].resize((160,160));pic=ImageOps.mirror(pic)if d==2 else pic;out.paste(pic,(d*160,16),pic)
  gif.append(out)
 gif[0].save(R/'Selfi-walk.gif',save_all=True,append_images=gif[1:],duration=100,loop=0,disposal=2)
 print('Selfi48frames/36uniquePoses/2nativeClips/4directions installed; original clips and ticks retained.')
if __name__=='__main__':main()
