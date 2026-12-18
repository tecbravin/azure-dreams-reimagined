"""Keep Nico/Selfi HD resting poses stable, with a brief infrequent idle variation."""
from pathlib import Path
import json,shutil,hashlib
P=Path(__file__).resolve().parents[1]
R=P/'ArtExperiments/CalmHeroinesIdle'
O=P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail'

def apply(bank,manifest):
    # The replacement Selfi sheet has four authored idle phases per facing.
    if bank == 'niko' and manifest.get('frameCount', 0) >= 62:
        return manifest
    if bank == 'selfy_equipped' and manifest.get('frameCount', 0) >= 55:
        return manifest
    if bank not in ['niko','selfy_equipped']:return manifest
    # Authored HD pacing: long rest, short blink/breath, then settle. Not a native value.
    pairs=[(44,45),(42,43),(44,45),(46,46)] if bank=='niko' else [(0,2),(4,6),(8,10),(12,12)]
    rate=manifest['ticksPerSecond']
    idle=next(c for c in manifest['clips'] if c['key']=='idle')
    for d,(rest,variation) in enumerate(pairs):
        idle['directions'][d]['frames']=[rest,variation,rest]
        idle['directions'][d]['ticks']=[round(rate*3.4),round(rate*.1333333333),round(rate*.6)]
    return manifest

def main():
    (R/'backup').mkdir(parents=True,exist_ok=True)
    hashes={}
    for bank,name in [('niko','Nico'),('selfy_equipped','Selfi')]:
        path=O/f'{bank}.json';backup=R/'backup'/path.name
        if not backup.exists():shutil.copy2(path,backup)
        m=json.loads(path.read_text());apply(bank,m)
        text=json.dumps(m,indent=2);path.write_text(text)
        (P/f'ArtExperiments/{name}HD/FullSheet-v1/{name}-HD-complete.json').write_text(text)
        for f in [O/f'{bank}.png',P/f'Assets/AzureDreams/Resources/Town/Residents/Retail/{bank}.json',P/f'Assets/AzureDreams/Resources/Town/Residents/Retail/{bank}.png']:
            hashes[str(f.relative_to(P))]=hashlib.sha256(f.read_bytes()).hexdigest()
    (R/'preserved-hashes.json').write_text(json.dumps(hashes,indent=2))
    print('Nico/Selfi HD idle:4.13s cycle, brief variation; walk/actions/Classic unchanged.')

if __name__=='__main__':main()
