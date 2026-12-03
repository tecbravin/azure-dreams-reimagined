"""Technically slice imagegen HD sheets and preserve native resource contracts."""
from pathlib import Path
import hashlib, json, re, shutil, uuid
from PIL import Image
from build_status_portraits_hd import meta as base_meta

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / 'ArtExperiments/HandoffRemainingHD/Guided-v1'
RES = ROOT / 'Assets/AzureDreams/Resources'
HD = RES / 'Reimagined'

def save(im, relative):
    path = HD / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    im.save(path)
    target = Path(str(path) + '.meta')
    if relative == 'Town/Prologue/BirthBlanket.png':
        if not target.exists():
            text = Path(str(RES / relative) + '.meta').read_text()
            text = re.sub(r'guid: [0-9a-f]+', 'guid: ' + uuid.uuid4().hex, text, count=1)
        else:
            text = target.read_text()
        text = re.sub(r'spritePixelsToUnits: [\d.]+', 'spritePixelsToUnits: 768', text)
        text = re.sub(r'filterMode: \d+', 'filterMode: 1', text)
        text = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 4096', text)
        target.write_text(text, encoding='utf-8')
    else:
        base_meta(path)
        text = target.read_text()
        text = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 4096', text)
        if relative.endswith('/Portal.png'):
            text = re.sub(r'wrap([UVW]): \d+', r'wrap\1: 0', text)
        target.write_text(text, encoding='utf-8')

def main():
    report = []
    for group in json.loads((ART / 'groups.json').read_text()):
        source = ART / 'Generated' / (group['name'] + '.png')
        im = Image.open(source).convert('RGBA')
        for i, relative in enumerate(group['paths']):
            c, r = i % group['cols'], i // group['cols']
            rect = (round(c*im.width/group['cols']), round(r*im.height/group['rows']),
                    round((c+1)*im.width/group['cols']), round((r+1)*im.height/group['rows']))
            tile = im.crop(rect).resize((512, 512), Image.Resampling.LANCZOS)
            if relative.startswith('Tower/Retail/backdrop_'):
                # Redesigned draws a procedural backdrop. Only the portal needs this motif.
                if relative == 'Tower/Retail/backdrop_02.png':
                    save(tile.resize((1024, 1024), Image.Resampling.LANCZOS), 'Tower/Entrance/Portal.png')
                    report.append({'path':'Tower/Entrance/Portal.png', 'source':'HD backdrop_02, shared native motif'})
                continue
            save(tile, relative)
            report.append({'path': relative, 'source': str(source.relative_to(ROOT)), 'rect': rect})
    extras = [('title', 'Tower/Entrance/FloorTitle.png', (2112,864)),
              ('glow', 'Tower/Entrance/IconGlow.png', (1024,1024)),
              ('symbol', 'Tower/Retail/Beldo/Symbol.png', (768,768)),
              ('blanket', 'Town/Prologue/BirthBlanket.png', (352,256))]
    for name, relative, size in extras:
        im = Image.open(ART/'Generated'/f'{name}.png').convert('RGBA')
        save(im.resize(size, Image.Resampling.LANCZOS), relative)
        report.append({'path': relative, 'source': name, 'size': size})
    for entry in json.loads((ART/'manifest.json').read_text()):
        assert hashlib.sha256((RES/entry['path']).read_bytes()).hexdigest() == entry['hash'], entry['path']
    assert len(report) == 23
    (ART/'installation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print('Installed 23 HD overlays; all 49 native hashes unchanged.')

if __name__ == '__main__':
    main()
