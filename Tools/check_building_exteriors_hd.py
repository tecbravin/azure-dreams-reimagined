"""Verify exterior atlas registration, source hashes, masks and unmodified regions."""
from pathlib import Path
import hashlib
import json
import numpy as np
from PIL import Image, ImageDraw

P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/BuildingExteriorsHD'

def main():
    manifest=json.loads((A/'installed-manifest.json').read_text(encoding='utf-8'))
    for row in manifest['sources']:
        assert hashlib.sha256((P/row['native']).read_bytes()).hexdigest()==row['nativeSha256'],row['native']
    patches=0
    for row in manifest['overlays']:
        native=Image.open(P/row['source']).convert('RGBA')
        hd=Image.open(P/row['output']).convert('RGBA')
        assert list(hd.size)==row['size']
        old=np.asarray(native.resize(hd.size,Image.Resampling.NEAREST))
        new=np.asarray(hd)
        assert np.array_equal(new[:,:,3],old[:,:,3]),row['output']
        if 'patches' in row:
            mask=np.zeros(new.shape[:2],bool)
            for patch in row['patches']:
                x,y=patch['x']*4,patch['y']*4
                mask[y:y+128,x:x+128]=True
                assert np.any(new[y:y+128,x:x+128,:3]!=old[y:y+128,x:x+128,:3]),patch
            assert np.array_equal(new[~mask],old[~mask]),row['output']
            patches+=len(row['patches'])
    # Compact reference/generated overview for reviewing every painted cell without huge previews.
    gallery=Image.new('RGB',(6*256,4*280),(24,25,28))
    draw=ImageDraw.Draw(gallery)
    for i in range(12):
        x=(i%3)*512;y=(i//3)*280
        draw.text((x+4,y+3),f'{i:02} original / HD',fill=(255,255,255))
        for col,kind in enumerate(('reference','generated')):
            im=Image.open(A/f'exteriors-{i:02}-{kind}.png').convert('RGB').resize((256,256),Image.Resampling.LANCZOS)
            gallery.paste(im,(x+col*256,y+24))
    gallery.save(A/'art-comparison.png')
    report=dict(sources=len(manifest['sources']),overlays=len(manifest['overlays']),patches=patches,doors=sum('door'in r for r in manifest['overlays']),nativeHashesUnchanged=True,alphaExact=True,untouchedRegionsExact=True)
    (A/'offline-result.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))

if __name__=='__main__':main()
