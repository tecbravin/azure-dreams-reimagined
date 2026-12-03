"""Rebuild only RemainingTownPropsHD blobs with the shared encoder, preserving its loader.

Unity raw texture data has a bottom-left origin: flip the input rows before encoding.
The shared Claude tool is read as a module without executing its CLI entry point.
PNG/meta sources remain paired in Validation/HdMove after successful conversion.
"""
from pathlib import Path
import argparse, concurrent.futures, gzip, hashlib, json, shutil
import numpy as np

P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/RemainingTownPropsHD'
R=P/'Assets/AzureDreams/Resources/Reimagined'

def encoder():
    path=P/'Tools/build_streamed_hd_art.py'
    ns={'__file__':str(path),'__name__':'shared_hd_encoder'}
    text=path.read_text(encoding='utf-8')
    exec(compile(text.rsplit('\nmain()',1)[0],str(path),'exec'),ns)
    return ns

def convert(record):
    ns=encoder();rel=record['resource'];png=R/(rel+'.png')
    original=P/'Validation/HdMove/Originals'/(rel+'.png')
    source=png if png.exists()else original
    meta=Path(str(source)+'.meta') if png.exists()else P/'Validation/HdMove/Metas'/(rel+'.png.meta')
    if not source.exists()or not meta.exists():raise FileNotFoundError(str(source))
    # meta_settings expects the metadata beside its PNG; archived metas are separate.
    if png.exists():st=ns['meta_settings'](png)
    else:
        import re
        text=meta.read_text(encoding='utf-8')
        def g(key,default):
            m=re.search(r'\n\s*'+key+r': (-?\d+)',text)
            return int(m.group(1))if m else default
        st=dict(mip=g('enableMipMap',0),filter=g('filterMode',1),wrap=g('wrapU',1),srgb=g('sRGBTexture',1),bleed=g('alphaIsTransparency',0))
    arr=ns['load_source'](source,st)
    data=gzip.compress(ns['encode_chain'](np.ascontiguousarray(np.flipud(arr)),st['mip']),6)
    dest=P/'Assets/StreamingAssets/HdArt'/(rel+'.dxt5z')
    backup=A/'BeforeBlobs'/(rel+'.dxt5z')
    if dest.exists()and not backup.exists():backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(dest,backup)
    dest.parent.mkdir(parents=True,exist_ok=True);tmp=dest.with_suffix('.remaining.tmp');tmp.write_bytes(data);tmp.replace(dest)
    info=P/'Validation/HdMove/Info'/(rel+'.dxt5z.info');info.parent.mkdir(parents=True,exist_ok=True)
    info.write_text('%d\t%d\t%d\t%d\t%d\t%d'%(arr.shape[1],arr.shape[0],st['mip'],st['filter'],st['wrap'],0 if st['srgb']else 1))
    return dict(resource=rel,sha256=hashlib.sha256(data).hexdigest(),sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),bytes=len(data),unityBottomUp=True)

def records():
    rows=json.loads((A/'interior-installed-manifest.json').read_text())['overlays']
    rows+=json.loads((A/'installed-manifest.json').read_text())['windmills']
    return [dict(resource=Path(r['output']).relative_to(R.relative_to(P)).with_suffix('').as_posix())for r in rows]

def archive(rows):
    for row in rows:
        rel=row['resource'];png=R/(rel+'.png');meta=Path(str(png)+'.meta')
        if not png.exists():continue
        for source,folder,suffix in ((png,'Originals','.png'),(meta,'Metas','.png.meta')):
            if not source.exists():raise FileNotFoundError(str(source))
            dest=P/'Validation/HdMove'/folder/(rel+suffix)
            backup=A/'BeforeArchivedSources'/folder/(rel+suffix)
            if dest.exists()and not backup.exists():backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(dest,backup)
            dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,dest);source.unlink()

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--workers',type=int,default=4);parser.add_argument('--archive',action='store_true');args=parser.parse_args()
    rows=records()
    if args.archive:
        completed=json.loads((A/'streamed-installed-manifest.json').read_text())['blobs']
        assert {r['resource']for r in completed}=={r['resource']for r in rows}
        archive(rows);encoder()['write_manifest']();print('archived',len(rows));return
    out=[]
    with concurrent.futures.ProcessPoolExecutor(max_workers=args.workers)as pool:
        for result in pool.map(convert,rows):
            out.append(result)
            if len(out)%50==0:print('converted',len(out),'/',len(rows),flush=True)
    (A/'streamed-installed-manifest.json').write_text(json.dumps(dict(blobs=out),indent=2))
    encoder()['write_manifest']();print('complete',len(out),flush=True)

if __name__=='__main__':main()
