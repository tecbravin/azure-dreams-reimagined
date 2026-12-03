"""Merge registered civic/casino HD motifs, preserving native alpha and prior HD outside patches."""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import palette_transfer
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/CivicMinigameHD';R=P/'Assets/AzureDreams/Resources/Reimagined'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def backup(p):
    out=A/'Before'/p.relative_to(P)
    if p.exists()and not out.exists():out.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,out)
def base(target,native):
    rel=target.relative_to(R);archive=P/'Validation/HdMove/Originals'/rel
    previous=target if target.exists()else archive
    if previous.exists():
        out=A/'Before'/target.relative_to(P)
        if not out.exists():out.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(previous,out)
    meta=P/'Validation/HdMove/Metas'/(rel.as_posix()+'.meta')
    target.parent.mkdir(parents=True,exist_ok=True)
    if meta.exists()and not Path(str(target)+'.meta').exists():shutil.copy2(meta,Path(str(target)+'.meta'))
    return Image.open(previous).convert('RGBA').resize((1024,1024),Image.Resampling.NEAREST)if previous.exists()else native.resize((1024,1024),Image.Resampling.NEAREST)
def main():
    refs=json.loads((A/'references.json').read_text());paint={}
    for batch in json.loads((A/'batches.json').read_text()):
        sheet=Image.open(A/(batch['name']+'-generated.png')).convert('RGB')
        for i,index in enumerate(batch['ids']):paint[index]=sheet.crop((round(i%4*sheet.width/4),round(i//4*sheet.height/4),round((i%4+1)*sheet.width/4),round((i//4+1)*sheet.height/4))).resize((128,128),Image.Resampling.LANCZOS)
    groups={};aliases={}
    for ref in refs:
        for use in ref['uses']:
            source=P/use['source'];digest=sha(source);kind=use['kind']
            resource='Town/Minigames/'+source.stem if kind=='minigame'else 'Town/InteriorObjects/'+use['room']+'/'+source.stem if kind=='slots'else 'Town/BuildingExteriors/'+digest
            if kind=='town':aliases[use['source']]=dict(native=use['source'],nativeSha256=digest,resource=resource)
            item=groups.setdefault(resource,dict(source=use['source'],resource=resource,kind=kind,nativeSha256=digest,patches={}))
            item['patches'][tuple(use['box'])]=ref
    report=[]
    for resource,item in groups.items():
        source=P/item['source'];native=Image.open(source).convert('RGBA');target=R/(resource+'.png');canvas=base(target,native);before=np.array(canvas);mask=np.zeros((1024,1024),bool);patches=[]
        for box,ref in item['patches'].items():
            reference=Image.open(P/ref['source']).convert('RGBA').crop(ref['box']);tile=native.crop(box);art=palette_transfer(paint[ref['id']],reference,tile).convert('RGBA');art.putalpha(tile.getchannel('A').resize((128,128),Image.Resampling.NEAREST));x,y=box[:2];canvas.paste(art,(x*4,y*4));mask[y*4:y*4+128,x*4:x*4+128]=True;patches.append(dict(x=x,y=y,reference=ref['id']))
        assert np.array_equal(np.array(canvas)[~mask],before[~mask]);assert np.array_equal(np.array(canvas)[:,:,3],np.array(native.getchannel('A').resize((1024,1024),Image.Resampling.NEAREST)))
        canvas.save(target);report.append(dict(source=item['source'],resource=resource,kind=item['kind'],nativeSha256=item['nativeSha256'],output=target.relative_to(P).as_posix(),size=list(canvas.size),patches=patches))
    manifest=P/'ArtExperiments/BuildingExteriorsHD/installed-manifest.json';backup(manifest);data=json.loads(manifest.read_text());mapped={r['native']:r for r in data['sources']}
    # Preserve existing identity aliases; include matching construction/capture identities of patched atlases.
    digests={v['nativeSha256']:v['resource']for v in aliases.values()}
    for record in data['sources']:
        if record['nativeSha256']in digests:aliases[record['native']]=dict(record,resource=digests[record['nativeSha256']])
    for source in(P/'Assets/AzureDreams/Resources/Town/Retail/Construction/Textures').glob('*.png'):
        digest=sha(source)
        if digest in digests:aliases[source.relative_to(P).as_posix()]=dict(native=source.relative_to(P).as_posix(),nativeSha256=digest,resource=digests[digest])
    mapped.update(aliases);data['sources']=list(mapped.values());overlays={r['nativeSha256']:r for r in data['overlays']}
    for r in report:
        if r['kind']!='town':continue
        prior=overlays.get(r['nativeSha256'],{});patches={(p['x'],p['y']):p for p in prior.get('patches',[])};patches.update({(p['x'],p['y']):dict(p,reference='civic-'+str(p['reference']))for p in r['patches']});overlays[r['nativeSha256']]=dict(r,patches=list(patches.values()))
    data['overlays']=list(overlays.values());manifest.write_text(json.dumps(data,indent=2));props=[]
    coins=Image.open(A/'coins-generated.png').convert('RGBA')
    for i in range(3):
        tile=coins.crop((round(i*coins.width/3),0,round((i+1)*coins.width/3),coins.height));bounds=Image.fromarray((np.array(tile.getchannel('A'))>16).astype('uint8')*255).getbbox();native=P/'Assets/AzureDreams/Resources/Town/Minigames'/('Coin%d.png'%i);source=Image.open(native).convert('RGBA');box=tuple(int(v*32)for v in source.getbbox());canvas=Image.new('RGBA',(512,512));canvas.paste(tile.crop(bounds).resize((box[2]-box[0],box[3]-box[1]),Image.Resampling.LANCZOS),box[:2]);target=R/'Town/Minigames'/native.name;backup(target);target.parent.mkdir(parents=True,exist_ok=True);canvas.save(target);props.append(dict(source=native.relative_to(P).as_posix(),nativeSha256=sha(native),resource='Town/Minigames/'+native.stem,output=target.relative_to(P).as_posix(),size=[512,512]))
    body=np.array(Image.open(A/'bowling-body-generated.png').convert('RGB').resize((512,512),Image.Resampling.LANCZOS)).astype('float32');body*=np.array([59,107,77])/body.mean((0,1));target=R/'Town/Minigames/BowlingBallBody.png';backup(target);Image.fromarray(np.clip(body,0,255).astype('uint8')).save(target);props.append(dict(resource='Town/Minigames/BowlingBallBody',output=target.relative_to(P).as_posix(),size=[512,512]))
    (A/'installed-manifest.json').write_text(json.dumps(dict(atlases=report,props=props,townAliases=list(aliases.values())),indent=2));print(json.dumps(dict(atlases=len(report),streamed=sum(r['kind']!='minigame'for r in report),townAliases=len(aliases),props=len(props))))
if __name__=='__main__':main()
