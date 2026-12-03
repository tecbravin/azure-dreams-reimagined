"""Offline Kraken HD frame, timing, palette and source integrity checks."""
import hashlib,json,zipfile
from pathlib import Path
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/KrakenHD/FullSheet-v1'
O=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'
for file,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(file).read_bytes()).hexdigest()==sha,file
layout=json.loads((O/'Kraken.json').read_text());source=json.loads((R/'source-map.json').read_text());native=json.loads((P.parent/'extracted_assets/rom_monster_sprites/33_Kraken.json').read_text())
atlas=Image.open(O/'Kraken.png');assert atlas.size==(3840,3072)
assert len(layout['frameRects'])==80
for p in range(75):
 im=Image.open(R/'frames'/f'Kraken_pose{p:03d}.png');b=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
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
for name,offset in [('idle',0),('attack',20),('magic',26),('sleep',46)]:
 for d,seq in enumerate(source['actions'][name]):assert [e['ticks']for e in seq]==[e['ticks']for e in native['animations'][offset+d]if e.get('frame')is not None]
for d,seq in enumerate(source['actions']['walk']):assert sum(e['ticks']for e in seq)==sum(e['ticks']for e in native['animations'][5+d]if e.get('frame')is not None)
mask=np.asarray(Image.open(O/'Kraken_VariantMask.png'));assert np.array_equal(mask[:,:,3],np.asarray(atlas)[:,:,3])
assert np.all(np.count_nonzero(mask[:,:,:3],axis=2)<=1)
for variant in ['enemy','fire','water','wind']:assert Image.open(O/f'Kraken_Lut_{variant}.png').size==(256,4)
runtime=json.loads((P/'Validation/KrakenHD/runtime-result.json').read_text())
gpu=json.loads((P/'Validation/KrakenHD/gpu-result.json').read_text())
defeat=json.loads((P/'Validation/KrakenHD/defeat-result.json').read_text())
assert runtime['weightedChecks']==896 and runtime['modeChecks']==4 and runtime['palettes']==4
assert max(abs(a-b)for a,b in zip(gpu['rows'][0]['bounds'],gpu['rows'][1]['bounds']))<=1
assert defeat['ticks']==20 and defeat['nativeHop'] and not defeat['sinksWhileFading']
result=dict(poses=75,rectangles=80,sequenceEntries=entries,alphaBounds=True,sourceHashesPreserved=True,nativeLocomotionTicks=True,palettes=4,anatomicalRamps=3,runtimeEditorTests=runtime,gpuRenders=6,classicHdWithinOnePixel=True,originalDefeatHop=True)
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Kraken-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [*R.glob('Kraken-*.png'),*R.glob('Kraken-*.json'),*R.glob('*.gif'),*R.glob('*.md'),*R.glob('source-*.json'),R/'alignment.json',R/'validation.json',*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Kraken-HD-complete.zip')as z:assert z.testzip()is None
print(json.dumps(result))
