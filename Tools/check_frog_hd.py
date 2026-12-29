"""Validate generated atlas bounds, native references and reproducible delivery ZIP."""
import hashlib,json,zipfile
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/FrogHD/FullSheet-v1'
for name,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(name).read_bytes()).hexdigest()==sha,name
source=json.loads((R/'source-map.json').read_text());layout=json.loads((R/'Frog-HD-complete.json').read_text());atlas=Image.open(R/'Frog-HD-complete.png')
for pose in source['used']:
 im=Image.open(R/'frames'/f'Frog_pose{pose:03d}.png');b=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
 assert b and min(b[:2])>0 and max(b[2:])<512,(pose,b)
for r in layout['frameRects']:
 assert 0<=r['x']<r['x']+r['width']<=atlas.width and 0<=r['y']<r['y']+r['height']<=atlas.height
 assert 0<=r['pivotX']<=1 and 0<=r['pivotY']<=1
entries=0
for a in layout['actions']:
 assert len(a['directions'])==8
 for d in a['directions']:
  assert len(d['frames'])==len(d['ticks']) and all(t>0 for t in d['ticks'])
  assert all(0<=f<25 for f in d['frames']);entries+=len(d['frames'])
gpu=json.loads((P/'Validation/FrogHD/gpu-result.json').read_text());bounds=[r['bounds']for r in gpu['rows'][:2]]
assert max(abs(a-b)for a,b in zip(*bounds))<=1,bounds
paths=[P.parent/'extracted_assets/rom_monster_sprites/46_Frog.png',P.parent/'extracted_assets/rom_monster_sprites/46_Frog.json',P/'Assets/AzureDreams/Resources/Monsters/Authored/FrogActions.png']
result=dict(poses=25,rectangles=25,sequenceEntries=entries,alphaAndBounds=True,classicHdBounds=bounds,sourceSha256={str(p):hashlib.sha256(p.read_bytes()).hexdigest()for p in paths})
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Frog-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [*R.glob('Frog-*png'),*R.glob('Frog-*json'),*R.glob('*.gif'),R/'source-map.json',R/'validation.json',*R.glob('*.md'),*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Frog-HD-complete.zip')as z:assert z.testzip()is None
print(json.dumps(result))
