"""Assemble a localized imagegen boot tap on a fixed Vivian idle body."""
from pathlib import Path
import json,hashlib,sys
import numpy as np
from PIL import Image,ImageOps
from install_patty_hd import split
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/VivianHD/FootTap-v2'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def rect(f):return (f%8*432,f//8*432,f%8*432+432,f//8*432+432)

def install():
    atlas=Image.open(R/'backup/vivian.png').convert('RGBA')
    manifest=json.loads((R/'backup/vivian.json').read_text())
    source,_=split(R/'FootTap-generated.png',1,3)
    reports=[]
    for view,base_id,region in [(0,18,(222,296,255,333)),(1,23,(188,305,237,333)),(2,28,(195,306,224,333))]:
        base=atlas.crop(rect(base_id));b=base.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox()
        im=source[0,view].resize((b[2]-b[0],b[3]-b[1]),Image.Resampling.LANCZOS)
        registered=Image.new('RGBA',(432,432));registered.alpha_composite(im,(b[0],b[1]))
        cel=base.copy();patch=registered.crop(region)
        # Technical layer assembly: replace this boot, including transparent toe space.
        # The rest of the body and the supporting boot remain the exact same pixels.
        w,h=patch.size;mask=np.full((h,w),255,dtype=np.uint8)
        mask[:3]=np.arange(3,dtype=np.uint8)[:,None]*85
        cel.paste(patch,region[:2],Image.fromarray(mask))
        f=36+view;atlas.paste(cel,(f%8*432,f//8*432));cel.save(R/f'Vivian_idle{f}.png')
        reports.append(dict(frame=f,base=base_id,bootRegion=region))
    manifest['frameCount']=39
    idle=next(c for c in manifest['clips'] if c['key']=='idle')
    for d,seq in enumerate(idle['directions']):
        rest,tap=[(23,37),(18,36),(23,37),(28,38)][d]
        seq['frames']=[rest,tap,rest,tap,rest];seq['ticks']=[72,9,15,9,45]
    atlas.save(O/'vivian.png');atlas.save(R/'Vivian-foot-tap.png')
    text=json.dumps(manifest,indent=2);(O/'vivian.json').write_text(text);(R/'Vivian-foot-tap.json').write_text(text)
    (R/'layers.json').write_text(json.dumps(reports,indent=2))
    native=P/'Assets/AzureDreams/Resources/Town/Residents/Retail'
    (R/'classic-hashes.json').write_text(json.dumps({str((native/f'vivian.{ext}').relative_to(P)):hashlib.sha256((native/f'vivian.{ext}').read_bytes()).hexdigest() for ext in ['png','json']},indent=2))
    pictures=[]
    for phase in range(5):
        out=Image.new('RGB',(864,216),(35,42,52))
        for d,seq in enumerate(idle['directions']):
            im=atlas.crop(rect(seq['frames'][phase])).resize((216,216))
            if d==2:im=ImageOps.mirror(im)
            out.paste(im,(d*216,0),im)
        pictures.append(out)
    pictures[0].save(R/'Vivian-idle.gif',save_all=True,append_images=pictures[1:],duration=[t*1000//60 for t in idle['directions'][0]['ticks']],loop=0,disposal=2)
    verify()

def verify(require_editor=False):
    old=Image.open(R/'backup/vivian.png').convert('RGBA');atlas=Image.open(O/'vivian.png').convert('RGBA')
    m=json.loads((O/'vivian.json').read_text());before=json.loads((R/'backup/vivian.json').read_text())
    assert m['frameCount']==39 and atlas.size==old.size
    assert [c for c in m['clips'] if c['key']!='idle']==[c for c in before['clips'] if c['key']!='idle']
    walking=(P/'ArtExperiments/VivianHD/WalkGrounded-v3/alignment.json').exists()
    for f in range(36):
        if walking and 3<=f<=17:continue
        assert old.crop(rect(f)).tobytes()==atlas.crop(rect(f)).tobytes()
    changes=[]
    for item in json.loads((R/'layers.json').read_text()):
        f=item['frame'];base=item['base'];x,y,xx,yy=item['bootRegion']
        diff=np.any(np.asarray(atlas.crop(rect(f)))!=np.asarray(old.crop(rect(base))),axis=2)
        count=int(diff.sum());assert count>0;diff[y:yy,x:xx]=False;assert not diff.any()
        changes.append(dict(frame=f,changedPixels=count,outsideBootChanges=0))
    for path,digest in json.loads((R/'classic-hashes.json').read_text()).items():assert hashlib.sha256((P/path).read_bytes()).hexdigest()==digest
    if require_editor:
        runtime=json.loads((P/'Validation/VivianHD/runtime-result.json').read_text());assert runtime['poses']==39 and runtime['weightedChecks']==384 and runtime['footTapIdle']
    (R/'validation.json').write_text(json.dumps(dict(poses=39,originalPosesPreserved=21 if walking else 36,nonIdlePreserved=not walking,walkingUpdated=walking,changes=changes,editorChecked=require_editor),indent=2))
    print('Vivian idle:3boot taps preserved; zero body movement outsideboot; Classic unchanged.')

if __name__=='__main__':
    verify() if '--check' in sys.argv else install()
    if '--check' not in sys.argv:
        from install_vivian_grounded_walk import R as walk_root,install as install_walk
        if (walk_root/'alignment.json').exists():install_walk()
