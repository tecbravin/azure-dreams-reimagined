"""Install only the confirmed south-city gate UV patch as a streamed HD atlas."""
from pathlib import Path
import gzip,hashlib,json,shutil
import numpy as np
from PIL import Image

P=Path(__file__).resolve().parents[1]
O=P/'ArtExperiments/TownExtraObjectsHD/Guided-v1'

def main():
 target=json.loads((O/'wooden-gate-target.json').read_text());native=P/target['native']
 assert hashlib.sha256(native.read_bytes()).hexdigest()==target['sourceSha256']
 atlas=Image.open(native).convert('RGBA').resize((1024,1024),Image.Resampling.NEAREST)
 patch=Image.open(O/'Generated/wooden-gate.png').convert('RGBA').resize((256,256),Image.Resampling.LANCZOS)
 atlas.paste(patch,(640,768));out=O/'wooden-gate-atlas-hd.png';atlas.save(out)
 # Reuse the current shared encoder, including its corrected Unity bottom-up contract.
 path=P/'Tools/build_streamed_hd_art.py';ns={'__file__':str(path),'__name__':'gate_hd_encoder'}
 exec(compile(path.read_text(encoding='utf-8').rsplit('\nmain()',1)[0],str(path),'exec'),ns)
 st=dict(mip=1,filter=1,wrap=1,srgb=1,bleed=1);arr=ns['load_source'](out,st)
 blob=gzip.compress(ns['encode_chain'](np.ascontiguousarray(np.flipud(arr)),True),6)
 dest=P/'Assets/StreamingAssets/HdArt'/(target['resource']+'.dxt5z');dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(blob)
 info=P/'Validation/HdMove/Info'/(target['resource']+'.dxt5z.info');info.parent.mkdir(parents=True,exist_ok=True);info.write_text('1024\t1024\t1\t1\t1\t0')
 manifest=P/'Assets/AzureDreams/Resources/Reimagined/hd_streamed.txt';backup=O/'Before/hd_streamed.txt';backup.parent.mkdir(exist_ok=True,parents=True)
 if not backup.exists():shutil.copy2(manifest,backup)
 line=target['resource']+'\t'+info.read_text();lines=manifest.read_text(encoding='utf-8').splitlines();lines=[x for x in lines if not x.startswith(target['resource']+'\t')];lines.append(line);manifest.write_text('\n'.join(sorted(lines))+'\n',encoding='utf-8')
 target.update(installed=True,atlas=str(out.relative_to(P)),blob=str(dest.relative_to(P)),blobSha256=hashlib.sha256(blob).hexdigest(),unityBottomUp=True,onlyNativeBoxChanged=[160,192,224,256])
 (O/'wooden-gate-installed.json').write_text(json.dumps(target,indent=2));print(json.dumps(target))

if __name__=='__main__':main()
