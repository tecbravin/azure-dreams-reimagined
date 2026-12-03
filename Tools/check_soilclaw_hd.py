"""Check Soilclaw HD alpha, native frame registration/timings, immutable originals and ZIP."""
import hashlib,json,zipfile
from pathlib import Path
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/SoilclawHD';S=P/'Assets/AzureDreams/Resources/Town/Minigames/SoilclawOriginal';O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Minigames/SoilclawOriginal'
for name,sha in json.loads((R/'source-hashes.json').read_text()).items():assert hashlib.sha256(Path(name).read_bytes()).hexdigest()==sha,name
old=json.loads((S/'Animations.json').read_text());new=json.loads((O/'Animations.json').read_text());assert old['clips']==new['clips'] and new['ticksPerSecond']==old['ticksPerSecond']
atlas=Image.open(O/'Sprites.png');assert atlas.size==(1536,2048)
reports=[]
for i in range(10):
 im=Image.open(R/'frames'/f'frame_{i:02d}.png');b=im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox();native=Image.open(S/f'frame_{i:02d}.png').getchannel('A').getbbox()
 assert b and min(b[:2])>0 and max(b[2:])<512
 assert max(abs(v-n*8)for v,n in zip(b,native))<=2,(i,b,native)
 assert im.tobytes()==atlas.crop((i%3*512,i//3*512,(i%3+1)*512,(i//3+1)*512)).tobytes()
 reports.append(dict(frame=i,bounds=b,nativeBounds=native))
result=dict(frames=10,alpha=True,nativeRegistrationWithinQuarterPixel=True,nativeTiming=True,originalHashesUnchanged=True,editorRuntimeValidated=(P/'Validation/SoilclawHD/runtime-result.json').exists(),poses=reports)
(R/'validation.json').write_text(json.dumps(result,indent=2))
with zipfile.ZipFile(R/'Soilclaw-HD.zip','w',zipfile.ZIP_DEFLATED)as z:
 for f in [R/'Soilclaw-HD.png',R/'Animations.json',R/'source-hashes.json',R/'validation.json',*R.glob('*.md'),*R.glob('*.gif'),*sorted((R/'frames').glob('*.png'))]:z.write(f,str(f.relative_to(R)))
with zipfile.ZipFile(R/'Soilclaw-HD.zip')as z:assert z.testzip()is None
print(json.dumps(result))
