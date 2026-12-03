"""Correct Grandpa front and Aunt side HD scale without changing atlas pixels, clips or foot anchors."""
from pathlib import Path
import json,hashlib
from PIL import Image
P=Path(__file__).resolve().parents[1];R=P/'ArtExperiments/EldersHD/ScaleConsistency-v2'
CONFIG={'Grandpa':('gigi',range(7),(9,16)),'Aunt':('obasan',range(7,14),(2,16))}
def calibrate(name):
    bank,affected,reference=CONFIG[name];base=P/'Assets/AzureDreams/Resources'
    path=base/f'Reimagined/Town/Residents/Retail/{bank}.json'
    data=json.loads(path.read_text());atlas=Image.open(path.with_suffix('.png')).convert('RGBA');s=data['cellSize'];cols=data['columns']
    bounds=[]
    for i in range(data['frameCount']):
        im=atlas.crop((i%cols*s,i//cols*s,i%cols*s+s,i//cols*s+s))
        bounds.append(im.getchannel('A').point(lambda a:255 if a>=128 else 0).getbbox())
    target=sum(bounds[i][3]-bounds[i][1] for i in reference)/len(reference)
    old_y=data['pivotY']-data['groundingPixels']/s
    scales=[];pivots=[];report=[]
    for i,b in enumerate(bounds):
        h=b[3]-b[1];scale=target/h if i in affected else 1.0
        foot=(s-b[3])/s
        pivot=foot-(foot-old_y)/scale
        scales.append(scale);pivots.append(dict(x=data['pivotX'],y=pivot))
        report.append(dict(frame=i,affected=i in affected,height=h,effectiveHeight=h*scale,footOffsetBefore=(foot-old_y)*s/160,footOffsetAfter=(foot-pivot)*s*scale/160))
    data['frameScales']=scales;data['framePivots']=pivots
    text=json.dumps(data,indent=2);path.write_text(text)
    (R/f'{bank}.json').write_text(text)
    (P/f'ArtExperiments/{name}HD/FullSheet-v1/{name}-HD-complete.json').write_text(text)
    native=base/f'Town/Residents/Retail/{bank}'
    result=dict(name=name,bank=bank,targetHeight=target,reference=list(reference),frames=report,atlasSha256=hashlib.sha256(path.with_suffix('.png').read_bytes()).hexdigest(),classicSha256={ext:hashlib.sha256(native.with_suffix('.'+ext).read_bytes()).hexdigest()for ext in ['png','json']})
    (R/f'{name}-calibration.json').write_text(json.dumps(result,indent=2))
    assert all(abs(row['effectiveHeight']-target)<1e-6 for row in report if row['affected'])
    assert all(abs(row['footOffsetBefore']-row['footOffsetAfter'])<1e-6 for row in report)
    print(name, 'target',target,'affected',len(affected),'foot anchors preserved')
    return result
if __name__=='__main__':
    R.mkdir(parents=True,exist_ok=True)
    for name in CONFIG:calibrate(name)
