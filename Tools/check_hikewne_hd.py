"""Offline Hikewne HD frame, timing, palette and source integrity checks."""
import hashlib,json,zipfile
from pathlib import Path
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/HikewneHD/FullSheet-v1'
O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
for file,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(file).read_bytes()).hexdigest()==sha,file
layout=json.loads((O/'Hikewne.json').read_text());source=json.loads((R/'source-map.json').read_text());native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/01_Hikewne.json').read_text())
atlas=Image.open(O/'Hikewne.png');assert atlas.size==(3840,3072)
assert len(layout['frameRects'])==80
for p in range(75):
 im=Image.open(R/'frames'/f'Hikewne_pose{p:03d}.png');b=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
 assert b and min(b[:2])>0 and max(b[2:])<512,(p,b)
for r in layout['frameRects']:
 assert 0<=r['x']<r['x']+r['width']<=3840 and 0<=r['y']<r['y']+r['height']<=3072
 assert 0<=r['pivotX']<=1 and 0<=r['pivotY']<=1
entries=0
for a in layout['actions']:
 assert len(a['directions'])==8
 for d in a['directions']:
  assert len(d['frames'])==len(d['ticks']) and all(t>0 for t in d['ticks'])
  assert all(0<=f<75 for f in d['frames']);entries+=len(d['frames'])
for name,offset in [('idle',0),('walk',5),('sleep',10)]:
 for d,seq in enumerate(source['actions'][name]):assert [e['ticks']for e in seq]==[e['ticks']for e in native['animations'][offset+d]if e.get('frame')is not None]
runtime=json.loads((P/'Validation/HikewneHD/runtime-result.json').read_text())
gpu=json.loads((P/'Validation/HikewneHD/gpu-result.json').read_text())
defeat=json.loads((P/'Validation/HikewneHD/defeat-result.json').read_text())
assert runtime['weightedChecks']==896 and runtime['modeChecks']==4
assert all(row['mean']==gpu['rows'][1]['mean']for row in gpu['rows'][2:5]),'RGB boss must not gain elemental recolours'
assert max(abs(a-b)for a,b in zip(gpu['rows'][0]['bounds'],gpu['rows'][1]['bounds']))<=1
assert defeat['ticks']==16 and defeat['originalFade']
result=dict(poses=75,rectangles=80,sequenceEntries=entries,alphaBounds=True,sourceHashesPreserved=True,nativeLocomotionTicks=True,nativeRGB=True,runtimeEditorTests=runtime,gpuRenders=6,classicHdWithinOnePixel=True,originalDefeatFade=True)
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Hikewne-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [*R.glob('Hikewne-*.png'),*R.glob('Hikewne-*.json'),*R.glob('*.gif'),*R.glob('*.md'),*R.glob('source-*.json'),R/'alignment.json',R/'validation.json',*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Hikewne-HD-complete.zip')as z:assert z.testzip()is None
print(json.dumps(result))
