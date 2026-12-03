"""Assemble imagegen eyebrow variants on one fixed Jorda body per facing."""
from pathlib import Path
import json,hashlib
import numpy as np
from PIL import Image
from install_patty_hd import split
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/JordaHD/BrowIdle-v2'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def install():
    atlas=Image.open(R/'backup/yoda.png').convert('RGBA')
    manifest=json.loads((R/'backup/yoda.json').read_text())
    grids,_=split(R/'Brow-variants-generated.png',2,2)
    report=[]
    for row,base_id,region in [(0,2,(173,150,267,182)),(1,7,(142,152,184,186))]:
        base=atlas.crop((base_id%8*432,base_id//8*432,base_id%8*432+432,base_id//8*432+432))
        b=base.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        for column in range(2):
            # Technical layer registration: only the generated eyebrow source region
            # is used. All other pixels come from the identical fixed body cel.
            source=grids[row,column].resize((b[2]-b[0],b[3]-b[1]),Image.Resampling.LANCZOS)
            registered=Image.new('RGBA',(432,432));registered.alpha_composite(source,(b[0],b[1]))
            patch=registered.crop(region);w,h=patch.size
            # Matte edge prevents a visible rectangular boundary on the existing art.
            yy,xx=np.mgrid[:h,:w]
            edge=np.minimum.reduce([xx,yy,w-1-xx,h-1-yy])
            matte=Image.fromarray((np.minimum(edge/5,1)*200).astype('uint8'))
            cel=base.copy();cel.paste(patch,region[:2],matte)
            f=33+row*2+column;atlas.paste(cel,(f%8*432,f//8*432))
            cel.save(R/f'Jorda_idle{f}.png')
            changed=np.any(np.asarray(cel)!=np.asarray(base),axis=2)
            outside=changed.copy();outside[region[1]:region[3],region[0]:region[2]]=False
            assert not outside.any() and changed.any()
            report.append(dict(frame=f,base=base_id,eyebrowRegion=region,changedPixels=int(changed.sum()),outsideRegionChanges=0))
    manifest['frameCount']=37
    idle=next(c for c in manifest['clips'] if c['key']=='idle')
    for d,seq in enumerate(idle['directions']):
        seq['frames']=[[7,36,35,35,36,7],[2,34,33,33,34,2],[7,36,35,35,36,7],[12]*6][d]
        seq['ticks']=[120,5,7,10,7,5]
    atlas.save(O/'yoda.png');atlas.save(R/'Jorda-brow-idle.png')
    text=json.dumps(manifest,indent=2);(O/'yoda.json').write_text(text);(R/'Jorda-brow-idle.json').write_text(text)
    (R/'validation.json').write_text(json.dumps(dict(frames=report,originalFramesPreserved=33,nonIdleClipsPreserved=True),indent=2))
    native=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
    (R/'classic-hashes.json').write_text(json.dumps({str((native/f'yoda.{ext}').relative_to(P)):hashlib.sha256((native/f'yoda.{ext}').read_bytes()).hexdigest() for ext in ['png','json']},indent=2))
    print('Jorda:4 eyebrow-only cels,33 original HD poses unchanged; feet/staff/body pixel-identical throughout idle.')

def verify(require_editor=False):
    old=Image.open(R/'backup/yoda.png').convert('RGBA');atlas=Image.open(O/'yoda.png').convert('RGBA')
    m=json.loads((O/'yoda.json').read_text());before=json.loads((R/'backup/yoda.json').read_text())
    assert m['frameCount']==37
    assert [c for c in m['clips'] if c['key']!='idle']==[c for c in before['clips'] if c['key']!='idle']
    for f in range(33):
        rect=(f%8*432,f//8*432,f%8*432+432,f//8*432+432)
        assert old.crop(rect).tobytes()==atlas.crop(rect).tobytes()
    for item in json.loads((R/'validation.json').read_text())['frames']:
        f=item['frame'];base=item['base'];x,y,xx,yy=item['eyebrowRegion']
        cel=np.asarray(atlas.crop((f%8*432,f//8*432,f%8*432+432,f//8*432+432)))
        still=np.asarray(old.crop((base%8*432,base//8*432,base%8*432+432,base//8*432+432)))
        diff=np.any(cel!=still,axis=2);assert diff.any();diff[y:yy,x:xx]=False;assert not diff.any()
    for path,digest in json.loads((R/'classic-hashes.json').read_text()).items():
        assert hashlib.sha256((P/path).read_bytes()).hexdigest()==digest
    if require_editor:
        result=json.loads((P/'Validation/JordaHD/runtime-result.json').read_text())
        assert result['poses']==37 and result['weightedChecks']==384 and result['browOnlyIdle']
    print('Jorda:37poses/4brow variants; fixed body/staff/feet; Classic and33previousposes unchanged.')

if __name__=='__main__':
    import sys
    verify() if '--check' in sys.argv else install()
