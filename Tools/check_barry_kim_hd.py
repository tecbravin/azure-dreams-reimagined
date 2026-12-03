"""Verify source preservation, all HD frames, native clips and isolated Editor evidence."""
from pathlib import Path
import hashlib,json,zipfile
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1]
for name,bank in [('Barry','bary'),('KimBig','kimani'),('KimLittle','kimotouto')]:
 r=P/f'ArtExperiments/{name}HD/FullSheet-v1';v=P/f'Validation/{name}HD';n=P/f'Assets/AzureDreams/Resources/Town/Residents/Retail/{bank}';o=P/f'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/{bank}'
 native=json.loads(n.with_suffix('.json').read_text());hd=json.loads(o.with_suffix('.json').read_text());scale=4 if bank=='gy' else 6;count=native['frameCount'];directions=len(native['clips'][0]['directions'])
 assert native['clips']==hd['clips'] and native['source']==hd['source']
 assert hd['cellSize']==432 and hd['pixelsPerUnitScale']==scale and hd['groundingPixels']==native['groundingPixels']*scale
 for path,sha in json.loads((r/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(path).read_bytes()).hexdigest()==sha
 atlas=Image.open(o.with_suffix('.png'));assert atlas.size==(3456,((count+7)//8)*432)
 for f in range(count):
  im=Image.open(r/'frames'/f'{name}_pose{f:03d}.png');a=np.asarray(im);b=Image.fromarray((a[:,:,3]>=128).astype('uint8')*255).getbbox();assert b and min(b[:2])>0 and max(b[2:])<432,(name,f,b)
  assert np.array_equal(a,np.asarray(atlas.crop((f%8*432,f//8*432,f%8*432+432,f//8*432+432))))
 runtime=json.loads((v/'runtime-result.json').read_text());gpu=json.loads((v/'gpu-result.json').read_text());spawn=json.loads((v/'spawn-result.json').read_text())
 assert runtime['weightedChecks']==12*directions*8 and runtime['modeChecks']==4 and runtime['legacyBankGuards']==2 and abs(runtime['ppu']-26.6666667*scale)<.001
 assert gpu['maxBoundsError']<=2,(name,gpu)
 assert spawn['hdOnActualBankRoute']and spawn['legacyBodyRemoved']and spawn['idempotent']
 result=dict(character=name,poses=count,directions=directions,nativeClips=True,alphaBounds=True,sourceHashes=True,runtime=runtime,gpu=gpu,spawn=spawn)
 (r/'validation.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
 with zipfile.ZipFile(r/f'{name}-HD-complete.zip','w',zipfile.ZIP_DEFLATED)as z:
  for f in [*r.glob('*.png'),*r.glob('*.json'),*r.glob('*.gif'),*r.glob('*.md'),*sorted((r/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(r)))
 with zipfile.ZipFile(r/f'{name}-HD-complete.zip')as z:assert z.testzip()is None
 print(name,count,'poses; native clips, hashes, alpha, runtime, GPU, spawn, ZIP passed')

for name,bank in [('KimBig','kimani'),('KimLittle','kimotouto')]:
 n=P/'Assets/AzureDreams/Resources/Town/Residents';o=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents';v=P/f'Validation/{name}HD'
 for ext in ['png','json']:assert (n/f'{name}.{ext}').read_bytes()==(n/f'Kim.{ext}').read_bytes()
 d=json.loads((o/f'{name}.json').read_text());native=json.loads((n/'Kim.json').read_text());assert d['clips']==native['clips'] and d['frameCount']==21
 assert (o/f'{name}.png').read_bytes()==(o/f'Retail/{bank}.png').read_bytes()
 a=json.loads((v/'gym-runtime-result.json').read_text());g=json.loads((v/'gym-gpu-result.json').read_text());assert a['weightedChecks']==96 and a['modeChecks']==4 and g['maxBoundsError']<=2,(name,a,g)
 print(name,'gym aliases, native clips,96 weighted,4 modes,8 GPU passed')
assert json.loads((P/'Validation/BarryHD/gym-route-result.json').read_text())['actualGymRoutes']==4
