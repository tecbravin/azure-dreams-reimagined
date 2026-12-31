"""Verify Vivian HD atlas, original clips/ticks, anchors, Editor evidence and delivery ZIP."""
from pathlib import Path
import hashlib,json,zipfile
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/VivianHD/FullSheet-v1';N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail';O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
blob = N.parents[2] / 'BaseGameData/Town/Residents/Retail/vivian.bytes'
if blob.exists():
    import gzip
    native = json.loads((N/'vivian.json').read_text())
    hd = json.loads((O/'vivian.json').read_text())
    assert hd['clips'][:12] == native['clips'] and hd['ticksPerSecond'] == native['ticksPerSecond']
    assert [c['key'] for c in hd['clips'][12:]] == ['pose_hands_behind', 'pose_cheeks', 'pose_dance']
    assert {i for c in hd['clips'] for s in c['directions'] for i in s['frames']} == set(range(43))
    assert (hd['frameCount'], hd['columns'], hd['cellSize']) == (43, 8, 324)
    import pack_resident_atlases
    pack_resident_atlases.require_grid('Retail/vivian')
    atlas = Image.frombytes('RGBA', (2592,1944), gzip.decompress(blob.read_bytes()), 'bcn', 3).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    unique = set()
    for i in range(43):
        x, y = i%8*324, i//8*324
        cel = atlas.crop((x,y,x+324,y+324))
        unique.add(hashlib.sha256(cel.tobytes()).digest())
        l,t,r,b = cel.getchannel('A').point(lambda v: 255 if v>16 else 0).getbbox()
        assert min(l,t)>0 and max(r,b)<324 and 324-t == hd['frameOpaqueTopPixels'][i]
        clearance = 324*(1-hd['framePivots'][i]['y'])-b
        assert clearance >= .49 and (i in (21,22,26,27,31,32) or clearance < .51)
    assert len(unique) == 43
    print('Vivian HD: 43 unique frames, native clips and ticks, dialogue poses and ground clearance OK')
    raise SystemExit(0)
if (P/'ArtExperiments/VivianHD/WalkGrounded-v3/alignment.json').exists():
 from install_vivian_grounded_walk import verify
 verify()
 from install_vivian_foot_tap import verify as verify_idle
 verify_idle(require_editor=True)
 raise SystemExit(0)
if (P/'ArtExperiments/VivianHD/FootTap-v2/Vivian-foot-tap.json').exists():
 from install_vivian_foot_tap import verify
 verify(require_editor=True)
 raise SystemExit(0)
n=json.loads((N/'vivian.json').read_text());h=json.loads((O/'vivian.json').read_text());assert n['clips']==h['clips']and n['source']==h['source']
assert h['frameCount']==36 and h['cellSize']==432 and h['pixelsPerUnitScale']==6 and h['groundingPixels']==n['groundingPixels']*6
for f,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(f).read_bytes()).hexdigest()==sha
atlas=Image.open(O/'vivian.png');assert atlas.size==(3456,2160)
for f in range(36):
 im=Image.open(R/'frames'/f'Vivian_pose{f:03d}.png');a=np.array(im)[:,:,3];b=Image.fromarray((a>=128).astype('uint8')*255).getbbox();assert b and min(b[:2])>0 and max(b[2:])<432,(f,b)
 assert np.array_equal(np.array(im),np.array(atlas.crop((f%8*432,f//8*432,f%8*432+432,f//8*432+432))))
r=json.loads((P/'Validation/VivianHD/runtime-result.json').read_text());g=json.loads((P/'Validation/VivianHD/gpu-result.json').read_text());s=json.loads((P/'Validation/VivianHD/spawn-result.json').read_text())
assert r['weightedChecks']==384 and r['modeChecks']==4 and r['legacyBankGuards']==2 and r['ppu']==160
assert g['gpuRenders']==8 and g['maxBoundsError']<=2,g
assert s['hdOnActualBankRoute']and s['legacyBodyRemoved']and s['idempotent']
result=dict(poses=36,clips=12,directions=4,nativeClipsTicks=True,alphaBounds=True,originalHashes=True,runtime=r,gpu=g,spawn=s)
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Vivian-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [*R.glob('*.png'),*R.glob('*.json'),*R.glob('*.gif'),*R.glob('*.md'),*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Vivian-HD-complete.zip')as z:assert z.testzip()is None
print(json.dumps(dict(poses=36,clips=12,directions=4,alphaBounds=True,originalHashes=True,weightedChecks=r['weightedChecks'],modeChecks=4,gpuRenders=8,maxBoundsError=g['maxBoundsError'],spawnRoute=True,ZIPCRC=True)))
