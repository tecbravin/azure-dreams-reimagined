"""Prepare a reduced, non-runtime Koh HD experiment from Claude's retail silhouette/part guides."""
from pathlib import Path
import json,hashlib
from PIL import Image
P=Path(__file__).resolve().parents[1];B=P/'ArtExperiments/KohHDBase';O=B/'ExperimentalReduced-v1';COLS=[0,1,3,5,7]
def main():
    O.mkdir(parents=True,exist_ok=True);refs=O/'References';refs.mkdir(exist_ok=True)
    previous=json.loads((O/'selection.json').read_text()) if (O/'selection.json').exists() else {}
    for row in range(3):
        for kind in ('smooth','outline','parts'):
            sheet=Image.new('RGBA',(512*len(COLS),512))
            for slot,col in enumerate(COLS):
                directory=B/'parts/frames' if kind=='parts' else B/'frames'
                frame=Image.open(directory/('r%02d_c%02d_%s.png'%(row,col,kind))).convert('RGBA');sheet.paste(frame,(slot*512,0))
            sheet.save(refs/('row%d-%s.png'%(row,kind)))
    source=P/'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-locomotion.png'
    runtime=previous.get('runtimeAssetsBefore') or {str(path.relative_to(P).as_posix()):hashlib.sha256(path.read_bytes()).hexdigest() for path in [P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png',P/'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.json']}
    (O/'selection.json').write_text(json.dumps(dict(rows=[0,1,2],nativeColumns=COLS,cell=512,source=source.relative_to(P).as_posix(),sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),views=['front','front-three-quarter','side'],purpose='experimental reduced HD, no integration',frames=15,runtimeAssetsBefore=runtime),indent=2))
    print(O)
if __name__=='__main__':main()
