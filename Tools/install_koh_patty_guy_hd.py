"""Pack imagegen Koh repaint into the existing 136-frame redesigned layout."""
import hashlib
import json
import shutil
import statistics
from pathlib import Path
from PIL import Image
from pack_koh_directional_atlas import main as pack_main

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'ArtExperiments/KohWalkHD/FullSheet-PattyGuy-v1'
RUNTIME = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png'

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def install():
    import sys
    OUT.mkdir(parents=True, exist_ok=True)
    backup = OUT / 'backup'
    backup.mkdir(exist_ok=True)
    for path in (RUNTIME, RUNTIME.with_suffix('.json')):
        saved = backup / path.name
        if not saved.exists():
            shutil.copy2(path, saved)
    for action in ('walk', 'run'):
        raw = OUT / f'{action}-raw.png'
        image = Image.open(raw).convert('RGBA')
        # Technical alpha cleanup only: no repaint, preserve generated colors.
        pixels = image.load()
        for y in range(image.height):
            for x in range(image.width):
                if pixels[x, y][3] < 32:
                    pixels[x, y] = (0, 0, 0, 0)
        image.save(OUT / f'{action}-source.png')
    sys.argv = [sys.argv[0], str(OUT)]
    pack_main()
    atlas = OUT / 'Koh-v12-full-8directions.png'
    report = json.loads((OUT / 'atlas-and-validation.json').read_text())
    assert report['occupied_cells'] == 136
    correction = OUT / 'run-southeast-fixed.png'
    if correction.exists():
        sheet = Image.open(correction).convert('RGBA')
        mask = sheet.getchannel('A').point(lambda a: 255 if a >= 128 else 0)
        bands, start = [], None
        for x in range(sheet.width + 1):
            active = x < sheet.width and mask.crop((x, 0, x+1, sheet.height)).getbbox() is not None
            if active and start is None:
                start = x
            elif not active and start is not None:
                if x-start > 10:
                    bands.append((start, x))
                start = None
        assert len(bands) == 8, bands
        tiles = [sheet.crop((x0, 0, x1, sheet.height)) for x0, x1 in bands]
        bounds = [t.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox() for t in tiles]
        scale = 111 / statistics.median(b[3]-b[1] for b in bounds)
        packed = Image.open(atlas).convert('RGBA')
        for phase, (tile, b) in enumerate(zip(tiles, bounds)):
            assert b[1] > 0 and b[3] < tile.height, 'Correction clipped vertically'
            tile = tile.crop(b)
            tile = tile.resize((round(tile.width*scale), round(tile.height*scale)), Image.Resampling.LANCZOS)
            head = tile.getchannel('A').point(lambda a: 255 if a >= 128 else 0).crop((0, 0, tile.width, max(12, tile.height//4))).getbbox()
            old = report['frames'][7*17+9+phase]['alpha_bounds']
            target = Image.new('RGBA', (192, 192))
            target.alpha_composite(tile, (round(96-(head[0]+head[2])/2), old[3]-tile.height))
            packed.paste(target, ((9+phase)*192, 7*192))
            report['frames'][7*17+9+phase]['alpha_bounds'] = target.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
        packed.save(atlas)
        report['warnings'] = [w for w in report['warnings'] if w['row'] != 7 or w['column'] < 9]
        report['southeast_run_repair'] = sha(correction)
        (OUT / 'atlas-and-validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert not report['warnings'], report['warnings']
    packed = Image.open(atlas).convert('RGBA')
    for action, start, duration in [('walk', 1, 125), ('run', 9, 100)]:
        previews = []
        for phase in range(8):
            preview = Image.new('RGBA', (768, 384), '#293641')
            for row in range(8):
                tile = packed.crop(((start+phase)*192, row*192, (start+phase+1)*192, (row+1)*192))
                b = tile.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
                assert b and min(b[:2]) > 0 and max(b[2:]) < 192, (row, phase, b)
                preview.alpha_composite(tile, ((row%4)*192, (row//4)*192))
            previews.append(preview.convert('RGB'))
        previews[0].save(OUT / (action+'-preview.gif'), save_all=True, append_images=previews[1:], duration=duration, loop=0)
    shutil.copy2(atlas, RUNTIME)
    data = {'art': 'imagegen repaint; Patty and Guy style references',
            'frames': 136, 'runtime_sha256': sha(RUNTIME),
            'previous_hd_sha256': sha(backup / RUNTIME.name),
            'layout_preserved': RUNTIME.with_suffix('.json').read_bytes() == (backup / 'KohLocomotion.json').read_bytes(),
            'raw_sources': {a: sha(OUT / f'{a}-raw.png') for a in ('walk', 'run')}}
    assert data['layout_preserved']
    (OUT / 'validation.json').write_text(json.dumps(data, indent=2), encoding='utf-8')
    print(json.dumps(data))

if __name__ == '__main__':
    install()
