"""Check source hashes, exact native alpha, and untouched prior HD atlas regions."""
from pathlib import Path
import json,hashlib
from PIL import Image
import numpy as np
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/RemainingTownPropsHD'
def actual(path):
    p=P/path
    return p if p.exists()else P/'Validation/HdMove/Originals'/p.relative_to(P/'Assets/AzureDreams/Resources/Reimagined')
def main():
    rows=json.loads((A/'interior-installed-manifest.json').read_text())['overlays']
    rows+=json.loads((A/'installed-manifest.json').read_text())['windmills']
    preserved=0
    for r in rows:
        native=P/r['source'];assert hashlib.sha256(native.read_bytes()).hexdigest()==r['nativeSha256']
        art=np.array(Image.open(actual(r['output'])).convert('RGBA'))
        alpha=np.array(Image.open(native).convert('RGBA').getchannel('A').resize((art.shape[1],art.shape[0]),Image.Resampling.NEAREST))
        assert np.array_equal(art[:,:,3],alpha),r['output']
        prior=A/'Before'/r['output']
        if prior.exists():
            before=np.array(Image.open(prior).convert('RGBA').resize((art.shape[1],art.shape[0]),Image.Resampling.NEAREST))
            mask=np.zeros(art.shape[:2],bool)
            for patch in r['patches']:
                x,y=patch['x']*4,patch['y']*4;mask[y:y+128,x:x+128]=True
            assert np.array_equal(art[~mask],before[~mask]),r['output']
            preserved+=1
    report=dict(atlases=len(rows),nativeHashesUnchanged=True,nativeAlphaExact=True,priorHdOutsidePatchesExact=preserved)
    (A/'check-result.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
if __name__=='__main__':main()
