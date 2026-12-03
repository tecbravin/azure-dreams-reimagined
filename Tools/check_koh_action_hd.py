"""Validate generated Koh action sheet coverage, alpha, aliases, layouts and unchanged source hashes."""
from pathlib import Path
import hashlib,json,zipfile
import numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[1];O=P/'ArtExperiments/KohActionsHD/Guided-v1'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
 m=json.loads((O/'manifest.json').read_text());v=json.loads((O/'validation.json').read_text());assert v['readyUnique']==m['uniqueFrames']==150 and not v['missingJobs']
 checked=0;empty=0;files=[];alpha=[]
 for bank in m['banks']:
  assert sha(P/bank['source'])==bank['sha256'],bank['source']
  path=O/'Sheets'/f"koh-{bank['name']}-hd.png";sheet=Image.open(path).convert('RGBA');size=bank['cell']*8
  assert sheet.size==(bank['columns']*size,bank['rows']*size)
  compact=Image.open(O/'Sheets'/f"koh-{bank['name']}-hd-3x.png");assert compact.size==(bank['columns']*bank['cell']*3,bank['rows']*bank['cell']*3) and max(compact.size)<=4096
  expected={(e['row'],e['col']):e for e in bank['entries']}
  for r in range(bank['rows']):
   for c in range(bank['columns']):
    frame=sheet.crop((c*size,r*size,(c+1)*size,(r+1)*size));e=expected.get((r,c))
    if not e or e['canonical']is None:assert frame.getchannel('A').getextrema()[1]==0;empty+=1;continue
    canonical=Image.open(O/'Frames'/f"{e['canonical']}.png").convert('RGBA');assert frame.tobytes()==canonical.tobytes();checked+=1
  files.append(dict(bank=bank['name'],dimensions=list(sheet.size),sha256=sha(path)))
 for ident in {e['canonical']for b in m['banks']for e in b['entries']if e['canonical']}:
  a=np.array(Image.open(O/'Frames'/f'{ident}.png').convert('RGBA'))[:,:,3].astype(float)
  ratio=float(a[(a>1)&(a<64)].sum())/max(1,float(a[a>=128].sum()))
  if ratio>.025:alpha.append(dict(id=ident,lowAlphaMassRatio=round(ratio,4)))
 assert not alpha,alpha
 # The task generates art only. Do not silently replace the accepted locomotion.
 runtime=P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png'
 assert sha(runtime)=='7481e798e940558cfe2757e3e952e009f5ee972ff3631ef569c3eba57245735b'
 assert sha(P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.json')=='c3bb24e1c772f9fc8af2d3743024c217cc15baf50fd2893f47bf5404198c1894'
 gifs=[]
 for gif in sorted((O/'Previews').glob('*.gif')):
  with Image.open(gif)as im:
   total=0
   for i in range(im.n_frames):im.seek(i);total+=im.info.get('duration',0)
   assert total>0;gifs.append(dict(name=gif.name,frames=im.n_frames,durationMs=total))
 assert len(gifs)==11,len(gifs)
 summary=dict(passed=True,uniqueDrawings=150,sourcePositions=checked,emptyPadding=empty,hdSheets=6,compactSheets=6,previews=gifs,sourcesUnchanged=True,installedLocomotionUnchanged=True,integratedIntoRuntime=False,alphaHazeFlags=alpha,silhouetteTarget=.80,silhouetteTargetPassed=150-len(v['failed']),silhouetteMin=min(x['iou']for x in v['cells']),silhouetteMean=round(float(np.mean([x['iou']for x in v['cells']])),3),silhouetteBelowTarget=v['failed'],files=files)
 (O/'final-validation.json').write_text(json.dumps(summary,indent=2))
 archive=O/'Koh-HD-Actions.zip'
 with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED)as z:
  for folder in ['Sheets','Prompts']:
   for f in sorted((O/folder).glob('*')):
    if f.is_file():z.write(f,f.relative_to(O))
  for f in sorted((O/'Previews').glob('*.gif')):z.write(f,f.relative_to(O))
  z.write(O/'Previews/final-review-complete.png','Previews/final-review-complete.png')
  for name in ['README.md','manifest.json','layout.json','validation.json','final-validation.json','editor-check.json']:z.write(O/name,name)
 with zipfile.ZipFile(archive)as z:assert z.testzip()is None
 print(json.dumps({k:val for k,val in summary.items()if k not in ['previews','files','silhouetteBelowTarget']}));print('ZIP',archive.stat().st_size,'bytes')
if __name__=='__main__':main()
