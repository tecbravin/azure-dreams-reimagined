"""Verify Selfi HD atlas, original clips/ticks, anchors, Editor evidence and delivery ZIP."""
from pathlib import Path
import hashlib,json,zipfile
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SelfiHD/FullSheet-v1';N=P/'Assets/AzureDreams/Resources/Town/Residents/Retail';O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'
n=json.loads((N/'selfy_equipped.json').read_text());h=json.loads((O/'selfy_equipped.json').read_text());from calm_heroine_idle import apply
apply('selfy_equipped',n)
assert n['clips']==h['clips']and n['source']==h['source']
assert h['frameCount']==48 and h['cellSize']==384 and h['pixelsPerUnitScale']==4 and h['groundingPixels']==n['groundingPixels']*4
for f,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(f).read_bytes()).hexdigest()==sha
atlas=Image.open(O/'selfy_equipped.png');assert atlas.size==(3072,2304)
for f in range(48):
 im=Image.open(R/'frames'/f'Selfi_pose{f:03d}.png');a=np.array(im)[:,:,3];b=Image.fromarray((a>=128).astype('uint8')*255).getbbox();assert b and min(b[:2])>0 and max(b[2:])<384,(f,b)
 assert np.array_equal(np.array(im),np.array(atlas.crop((f%8*384,f//8*384,f%8*384+384,f//8*384+384))))
r=json.loads((P/'Validation/SelfiHD/runtime-result.json').read_text());g=json.loads((P/'Validation/SelfiHD/gpu-result.json').read_text());s=json.loads((P/'Validation/SelfiHD/spawn-result.json').read_text())
assert r['weightedChecks']==64 and r['modeChecks']==4 and r['legacyBankGuards']==3 and abs(r['ppu']-106.66667)<.001
assert g['gpuRenders']==8 and g['maxBoundsError']<=2,g
assert s['hdOnActualBankRoute']and s['legacyBodyRemoved']and s['idempotent']
result=dict(poses=48,clips=2,directions=4,nonIdleNativeClipsTicks=True,calmIdle=True,alphaBounds=True,originalHashes=True,runtime=r,gpu=g,spawn=s)
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Selfi-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [*R.glob('*.png'),*R.glob('*.json'),*R.glob('*.gif'),*R.glob('*.md'),*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Selfi-HD-complete.zip')as z:assert z.testzip()is None
print(json.dumps(dict(poses=48,clips=2,directions=4,alphaBounds=True,originalHashes=True,weightedChecks=r['weightedChecks'],modeChecks=4,gpuRenders=8,maxBoundsError=g['maxBoundsError'],spawnRoute=True,ZIPCRC=True)))
