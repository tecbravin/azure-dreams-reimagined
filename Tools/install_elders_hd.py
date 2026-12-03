"""Prepare native Grandpa/Aunt references and pack generated HD banks."""
import argparse
import json
import numpy as np
from PIL import Image
import install_remaining_residents_hd as pack

CONFIG=[('Grandpa','gigi'),('Aunt','obasan')]

def media_stills(name):
    root=pack.P/'Assets/StreamingAssets/Media'
    dest=root/'Reimagined/Title/RainCast';dest.mkdir(parents=True,exist_ok=True)
    for direction,f in [('Front',2),('Side',9),('Back',16)]:
        original=Image.open(root/f'Title/RainCast/{name}{direction}.png').convert('RGBA')
        b=original.getbbox()
        art=Image.open(pack.P/f'ArtExperiments/{name}HD/FullSheet-v1/frames/{name}_pose{f:03d}.png').convert('RGBA')
        art=art.crop(art.getbbox()).resize(((b[2]-b[0])*6,(b[3]-b[1])*6),Image.Resampling.LANCZOS)
        image=Image.new('RGBA',(original.width*6,original.height*6))
        image.alpha_composite(art,(b[0]*6,b[1]*6))
        image.save(dest/f'{name}{direction}.png')

def prepare():
    for name,bank in CONFIG:
        out=pack.P/f'ArtExperiments/{name}HD/FullSheet-v1'
        out.mkdir(parents=True,exist_ok=True)
        data=json.loads((pack.N/f'{bank}.json').read_text())
        native=Image.open(pack.N/f'{bank}.png').convert('RGBA')
        grid=Image.new('RGBA',(1536,1024))
        s=data['cellSize'];cols=data['columns']
        for f in range(data['frameCount']):
            cel=native.crop((f%cols*s,f//cols*s,f%cols*s+s,f//cols*s+s)).resize((256,256),Image.Resampling.NEAREST)
            grid.alpha_composite(cel,(f%6*256,f//6*256))
        grid.save(out/f'{name}-original.png')
        print(name,data['frameCount'],data['source'])

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--prepare',action='store_true')
    parser.add_argument('--grandpa')
    parser.add_argument('--aunt')
    parser.add_argument('--grandpa-front')
    parser.add_argument('--grandpa-walk')
    args=parser.parse_args()
    if args.prepare:prepare()
    for (name,bank),source in zip(CONFIG,(args.grandpa,args.aunt)):
        if source:
            out=pack.P/f'ArtExperiments/{name}HD/FullSheet-v1'
            raw=Image.open(pack.G/source).convert('RGBA')
            a=np.array(raw)
            # The generated Aunt background has residual alpha below220 while the
            # painted subject is ~250. Technical alpha cleanup preserves white fabric.
            cutoff=220 if name=='Aunt' else 32
            a[a[:,:,3]<cutoff]=0
            raw=Image.fromarray(a)
            prepared=out/'prepared-source.png';raw.save(prepared)
            if name=='Grandpa' and (args.grandpa_front or args.grandpa_walk):
                # Keep native left-hand cane projection in side/back from the first
                # sheet, replacing its inconsistent front poses with a dedicated row.
                from install_patty_hd import split
                cells,_=split(prepared,4,6,21)
                front=split(pack.G/args.grandpa_front,1,7,7)[0] if args.grandpa_front else None
                walk=split(pack.G/args.grandpa_walk,1,4,4)[0] if args.grandpa_walk else None
                walk_indices={0:0,1:1,5:3,6:2}
                sheet=Image.new('RGBA',(1536,1024))
                for f in range(21):
                    cel=walk[0,walk_indices[f]] if walk is not None and f in walk_indices else front[0,f] if front is not None and f<7 else cells[f//6,f%6]
                    if walk is not None and f in (3,4):
                        cel=cells[0,2] # Retain one consistent native-left cane idle.
                    cel=cel.resize((round(cel.width*200/cel.height),200),Image.Resampling.LANCZOS)
                    sheet.alpha_composite(cel,(f%6*256+(256-cel.width)//2,f//6*256+24))
                sheet.save(prepared)
            pack.install(name,bank,4,str(prepared),6)
            if (pack.P/'ArtExperiments/EldersHD/ScaleConsistency-v2'/f'{bank}.json').exists():
                from calibrate_elders_hd import calibrate
                calibrate(name)
            media_stills(name)
