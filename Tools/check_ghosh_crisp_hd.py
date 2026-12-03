"""Verify crisp Ghosh atlas, native cadence, registration and optional fresh Editor evidence."""
import hashlib,json
from PIL import Image
from install_ghosh_crisp_hd import P,R,N,O

def verify(require_editor=False):
    hd=json.loads((O/'gosh.json').read_text());native=json.loads((N/'gosh.json').read_text())
    assert hd['clips']==native['clips'] and hd['source']==native['source']
    for path,digest in json.loads((R/'source-hashes.json').read_text()).items():
        assert hashlib.sha256(__import__('pathlib').Path(path).read_bytes()).hexdigest()==digest
    atlas=Image.open(O/'gosh.png');assert atlas.size==(3456,2592)
    for i in range(45):
        cel=Image.open(R/'frames'/f'Ghosh_pose{i:03d}.png')
        assert cel.tobytes()==atlas.crop((i%8*432,i//8*432,i%8*432+432,i//8*432+432)).tobytes()
        b=cel.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();s=hd['frameScales'][i];pivot=hd['framePivots'][i]
        assert b and min(b[:2])>0 and max(b[2:])<432
        assert abs((b[3]-b[1])*s-278)<1e-6
        assert abs(((b[0]+b[2])/2-pivot['x']*432)*s)<1e-6
        assert abs((432-b[3]-pivot['y']*432)*s-8)<1e-6
    result=dict(poses=45,nativeClips=True,sourceHashes=True,bodyHeight=278/160,footOffset=8/160,aligned=True,editorChecked=False)
    if require_editor:
        evidence=json.loads((P/'Validation/GhoshSharpness/prefab-result.json').read_text())
        assert evidence['legacyBodyDisabled'] and evidence['oneVisibleBodyRenderer'] and not evidence['playMode']
        runtime=json.loads((P/'Validation/GhoshHD/runtime-result.json').read_text())
        assert runtime['weightedChecks']==768
        gpu=json.loads((P/'Validation/GhoshHD/gpu-result.json').read_text())
        assert gpu['gpuRenders']==16 and gpu['noPlay']
        for path in [P/'Validation/GhoshSharpness/prefab-result.json',P/'Validation/GhoshHD/runtime-result.json',P/'Validation/GhoshHD/gpu-result.json']:
            assert path.stat().st_mtime>(O/'gosh.png').stat().st_mtime,'Stale Editor evidence'
        result['editorChecked']=True
    (R/'validation.json').write_text(json.dumps(result,indent=2))
    print(result)
    return result

if __name__=='__main__':verify()
