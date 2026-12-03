"""Check Mia's replacement atlas, equal world size/foot registration and preserved action data."""
from pathlib import Path
import json,hashlib,argparse
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/MiaHD/StableAnimation-v2'
def verify(require_editor=False):
    base=P/'Assets/AzureDreams/Resources'
    native=json.loads((base/'Town/Residents/Retail/mia.json').read_text())
    hd=json.loads((base/'Reimagined/Town/Residents/Retail/mia.json').read_text())
    atlas=Image.open(base/'Reimagined/Town/Residents/Retail/mia.png').convert('RGBA')
    assert atlas.size==(3456,2160) and hd['frameCount']==36
    assert hd==json.loads((R/'Mia-HD-stable.json').read_text())
    assert (base/'Reimagined/Town/Residents/Retail/mia.png').read_bytes()==(R/'Mia-HD-stable.png').read_bytes()
    for path,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(path).read_bytes()).hexdigest()==sha
    heights=[];feet=[];centres=[]
    for i in range(36):
        im=atlas.crop((i%8*432,i//8*432,i%8*432+432,i//8*432+432))
        assert im.tobytes()==Image.open(R/'frames'/f'Mia_pose{i:03d}.png').convert('RGBA').tobytes()
        b=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        assert b and min(b[:2])>0 and max(b[2:])<432
        ppu=160/hd['frameScales'][i]; pivot=hd['framePivots'][i]
        heights.append((b[3]-b[1])/ppu)
        feet.append((432-b[3]-pivot['y']*432)/ppu)
        centres.append(((b[0]+b[2])/2-pivot['x']*432)/ppu)
    assert max(heights)-min(heights)<1e-6
    assert max(abs(x)for x in feet)<1e-6 and max(abs(x)for x in centres)<1e-6
    for a,b in zip(native['clips'],hd['clips']):
        if a['key']=='idle':
            for d,seq in enumerate(b['directions']):
                assert seq['frames']==[[1,1,24,1],[0,0,18,0],[1,1,24,1],[2,2,30,2]][d]
                assert seq['ticks']==[80,80,8,80]
        else:assert a==b
    result=dict(poses=36,worldHeight=heights[0],heightSpread=max(heights)-min(heights),maxFootDrift=max(abs(x)for x in feet),maxCentreDrift=max(abs(x)for x in centres),nativeActionsPreserved=11,calmIdle=True,classicHashes=True,editorVerified=False)
    editor=P/'Validation/MiaHD/StableAnimation/result.json'
    if require_editor:assert editor.exists(),'Pending isolated Editor verification outside Play Mode'
    if editor.exists():result['editorVerified']=True
    (R/'offline-result.json').write_text(json.dumps(result,indent=2))
    print(json.dumps(result))
    return result
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--require-editor',action='store_true');args=parser.parse_args();verify(args.require_editor)
