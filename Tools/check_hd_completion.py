"""Verify corrected Kewne/Troll sources are exactly the art installed in Reimagined."""
from pathlib import Path
from PIL import Image
import hashlib,json
P=Path(__file__).resolve().parents[1];H=P/'Assets/AzureDreams/Resources/Reimagined/Monsters/HD';B=P/'ArtExperiments/HDCompletion/backup'
R=P/'ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned';poses=json.loads((R/'source-map.json').read_text())['used'];atlas=Image.open(H/'Kewne.png').convert('RGBA');layout=json.loads((H/'Kewne.json').read_text());old=json.loads((B/'Kewne.json').read_text());assert layout['actions']==old['actions'] and len(poses)==100
for i,pose in enumerate(poses):
 cel=Image.open(R/'frames'/f'Kewne_pose{pose:03d}.png').convert('RGBA').resize((384,384),Image.Resampling.LANCZOS);expected=Image.new("RGBA",(384,384));expected.alpha_composite(cel);assert expected.tobytes()==atlas.crop((i%10*384,i//10*384,i%10*384+384,i//10*384+384)).tobytes()
assert (H/'Kewne.png').read_bytes()!=(B/'Kewne.png').read_bytes()
R=P/'ArtExperiments/TrollHD/FullSheet-v2-integrated'
for weapon,asset in [('unarmed','TrollUnarmed'),('sword','TrollSword'),('hammer','TrollHammer'),('bow','TrollBow')]:
 atlas=Image.open(H/f'{asset}.png').convert('RGBA');layout=json.loads((H/f'{asset}.json').read_text());old=json.loads((B/f'{asset}.json').read_text());assert layout['actions']==old['actions']
 for d in range(5):
  for f in range(10):
   cel=Image.open(R/'frames'/f'Troll-{weapon}-view{d}-pose{f:02d}.png').convert('RGBA').resize((384,384),Image.Resampling.LANCZOS);expected=Image.new("RGBA",(384,384));expected.alpha_composite(cel);assert expected.tobytes()==atlas.crop((f*384,d*384,f*384+384,d*384+384)).tobytes()
 if weapon in ['sword','bow']:assert (H/f'{asset}.png').read_bytes()!=(B/f'{asset}.png').read_bytes()
for source,dest in [('Corrections-v3/TrollSword-actions-HD-v3.png','sword-actions.png'),('Corrections-v2/TrollCrossbow-actions-HD-v2.png','bow-actions.png'),('Corrections-v2/TrollCrossbow-walk-HD-v2.png','bow-walk.png')]:assert (R.parent/source).read_bytes()==(R/'raw'/dest).read_bytes()
result=dict(kewneCorrectedPoses=100,trollPackedPoses=200,correctedSourcesInstalled=True,actionsTicksPreserved=True,editorKewne=json.loads((P/'Validation/KewneHD/runtime-result.json').read_text()),editorTroll=json.loads((P/'Validation/TrollHD/runtime-result.json').read_text()))
(P/'Validation/HDCompletion/corrected-art-result.json').write_text(json.dumps(result,indent=2));print('100Kewne/200Troll pixels match corrected sources; original actions/ticks retained; sword/crossbow replacements confirmed.')
