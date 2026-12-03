"""Check the localized fountain atlas merge against its native and prior-HD baselines."""
from pathlib import Path
import hashlib,json
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/FountainPlazaHD'

def main():
 manifest=json.loads((A/'installed-manifest.json').read_text(encoding='utf-8'))
 for r in manifest['sources']:assert hashlib.sha256((P/r['native']).read_bytes()).hexdigest()==r['nativeSha256']
 patches=0
 for r in manifest['overlays']:
  source=Image.open(P/r['source']).convert('RGBA');current=np.asarray(Image.open(P/r['output']).convert('RGBA'))
  alpha=np.asarray(source.getchannel('A').resize((1024,1024),Image.Resampling.NEAREST));assert np.array_equal(current[:,:,3],alpha)
  backup=A/'Before'/(r['nativeSha256']+'.png')
  before=np.asarray(Image.open(backup).convert('RGBA')if backup.exists()else source.resize((1024,1024),Image.Resampling.NEAREST))
  mask=np.zeros((1024,1024),bool)
  for patch in r['patches']:
   x,y=patch['x']*4,patch['y']*4;mask[y:y+128,x:x+128]=True
  assert np.array_equal(current[~mask],before[~mask]),r['output']
  patches+=len(r['patches'])
 report=dict(sources=len(manifest['sources']),overlays=len(manifest['overlays']),patches=patches,nativeHashesUnchanged=True,alphaExact=True,priorHdOutsidePatchesExact=True,excludedPureGrassMotifs=manifest['excludedPureGrassMotifs'])
 (A/'offline-result.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))

if __name__=='__main__':main()
