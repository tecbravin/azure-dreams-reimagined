from pathlib import Path
import csv,hashlib,collections,os
os.chdir(Path(__file__).resolve().parents[1])
def files():
    skip={'obj','bin','Library','Temp','Obj','Builds','Logs'}
    for root in ('Assets','Packages','../AzureDreams/AzureDreams.Core'):
        for folder,names,found in os.walk(root):
            names[:]=[n for n in names if n not in skip]
            for f in found: yield (Path(folder)/f).as_posix()
def inventory():
    result={}
    for name in files():
        p=Path(name)
        if p.suffix.lower() in {'.shader','.shadergraph','.hlsl','.cginc','.compute','.shadersubgraph'} or (p.parts[0] in ('Assets','..') and p.suffix.lower() in {'.cs','.jslib','.js','.html','.css'}):
            result[p.as_posix()]=hashlib.sha256(p.read_bytes().replace(b'\r\n',b'\n')).hexdigest()
    return result
ledger=Path('Documentation/PerformanceLedger.csv')
def check(current, ledger, column='sha256_lf'):

    with ledger.open(encoding='utf-8-sig') as f:
        rows=list(csv.DictReader(f))
    assert len(rows)==len({r['path'] for r in rows})
    counts=collections.Counter()
    for row in rows:
        path=row['path']
        actual=current.pop(path,None)
        state='missing' if not actual else 'changed' if actual!=row[column] else 'same'
        counts[state]+=1
        if state!='same': print(state,path,row['scope'])
    for name in sorted(current): print('new',name)
    print(dict(counts), 'new',len(current))
    return int(bool(current or counts['changed'] or counts['missing']))

if __name__=='__main__':
    status=check(inventory(),ledger)
    resources={p.as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
               for p in Path('Assets').rglob('*.json')
               if 'Resources' in p.parts and not set(p.parts).intersection({'Library','Temp','Obj','Builds','Logs'})}
    status |= check(resources,Path('Documentation/ResourceReview30.csv'),'sha256')
    community=Path('Assets/StreamingAssets/Monsters/Community')
    town=Path('Assets/AzureDreams/Resources/Town/Retail')
    inputs=[community/'manifest.json',*community.glob('*.png'),*town.glob('town_vram_variant_0*')]
    status |= check({p.as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
                     for p in inputs if p.is_file() and p.suffix!='.meta'},
                    Path('Documentation/CommunityReview30.csv'),'sha256')
    raise SystemExit(status)
