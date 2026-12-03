"""Verify installed civic HD patches, original hashes and scoped streamed payloads."""
from pathlib import Path
import gzip, hashlib, json
import numpy as np
from PIL import Image

P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/CivicMinigameHD'
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
    data=json.loads((A/'installed-manifest.json').read_text()); patches=0
    for row in data['atlases']:
        source=P/row['source']; assert sha(source)==row['nativeSha256'], source
        target=P/row['output']
        if not target.exists(): target=P/'Validation/HdMove/Originals'/(row['resource']+'.png')
        image=Image.open(target).convert('RGBA'); arr=np.array(image)
        assert image.size==(1024,1024)
        native=Image.open(source).convert('RGBA').resize(image.size,Image.Resampling.NEAREST)
        assert np.array_equal(arr[:,:,3],np.array(native)[:,:,3]), target
        mask=np.zeros((1024,1024),bool)
        for patch in row['patches']:
            x,y=patch['x']*4,patch['y']*4; mask[y:y+128,x:x+128]=True; patches+=1
        before=A/'Before'/row['output']
        prior=Image.open(before).convert('RGBA').resize(image.size,Image.Resampling.NEAREST) if before.exists() else native
        assert np.array_equal(arr[~mask],np.array(prior)[~mask]), target
    for row in data['props']:
        image=Image.open(P/row['output']); assert image.size==(512,512)
        if 'source' in row: assert sha(P/row['source'])==row['nativeSha256']
    blobs=json.loads((A/'streamed-installed-manifest.json').read_text())['blobs']
    for row in blobs:
        path=P/'Assets/StreamingAssets/HdArt'/(row['resource']+'.dxt5z')
        assert sha(path)==row['sha256'] and row['unityBottomUp']
        source=P/'Validation/HdMove/Originals'/(row['resource']+'.png')
        assert sha(source)==row['sourceSha256']
        payload=gzip.decompress(path.read_bytes()); expected=0; size=1024
        while True:
            expected+=max(1,(size+3)//4)**2*16
            if size==1: break
            size=max(1,size//2)
        assert len(payload)==expected, path
    result=dict(atlases=len(data['atlases']),patches=patches,props=len(data['props']),blobs=len(blobs),nativeHashesPreserved=True,alphaPreserved=True,outsidePatchesPreserved=True,streamedBottomUp=True)
    out=P/'Validation/CivicMinigameHD/offline-result.json';out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(result,indent=2)); print(json.dumps(result))
if __name__=='__main__': main()
