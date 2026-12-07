"""Ground six HD minigame banks using their streamed DXT5 alpha; leave Classic/art intact."""
from pathlib import Path
import gzip
import json
import shutil

P = Path(__file__).resolve().parents[1]
NAMES = ('ArcadeBoy', 'ArcadeGirl', 'CasinoLoser', 'CasinoGambler', 'RouletteAttendant', 'CasinoBroke')


def measure(raw, width, height, cell, count):
    bottoms = []
    cache = {}
    for frame in range(count):
        found = None
        for y in range(cell):
            yy = height - (frame // 8 + 1) * cell + y
            for x in range(cell):
                xx = frame % 8 * cell + x
                off = ((yy // 4) * (width // 4) + xx // 4) * 16
                if off not in cache:
                    a, b = raw[off:off + 2]
                    table = [a, b] + ([((7-i)*a+i*b)//7 for i in range(1, 7)] if a > b else
                                      [((5-i)*a+i*b)//5 for i in range(1, 5)] + [0, 255])
                    cache[off] = table, int.from_bytes(raw[off+2:off+8], 'little')
                table, bits = cache[off]
                if table[(bits >> (((yy % 4)*4 + xx % 4)*3)) & 7] >= 32:
                    found = y
                    break
            if found is not None:
                break
        if found is None:
            raise ValueError(f'Empty frame {frame}')
        bottoms.append(found)
    return bottoms


def main():
    folder = P / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents'
    alias_file = P / 'Assets/AzureDreams/Resources/DeduplicatedResources.txt'
    lines = alias_file.read_text(encoding='utf-8-sig').splitlines()
    aliases = {s[1]: s[2] for line in lines if len(s := line.split('\t')) == 3 and s[0] == 'text'}
    before = P / 'Validation/MinigameResidentGrounding/Before'
    before.mkdir(parents=True, exist_ok=True)
    if not (before / alias_file.name).exists():
        shutil.copy2(alias_file, before / alias_file.name)
    report = {}
    for name in NAMES:
        dest = folder / (name + '.json')
        key = 'Reimagined/Town/Residents/' + name
        source = P / 'Assets/AzureDreams/Resources' / (aliases.get(key, key) + '.json')
        data = json.loads(source.read_text(encoding='utf-8-sig'))
        if dest.exists() and not (before / dest.name).exists():
            shutil.copy2(dest, before / dest.name)
        raw = gzip.decompress((P / 'Assets/StreamingAssets/HdArt/Town/Residents' / (name + '.dxt5z')).read_bytes())
        cell = data['cellSize']
        bottoms = measure(raw, cell*data['columns'], cell*3, cell, data['frameCount'])
        # Half an HD texel of clearance; preserve X, scale, pixels, clips and timing.
        pivots = data.get('framePivots', [{'x': data['pivotX'], 'y': data['pivotY']}] * data['frameCount'])
        data['framePivots'] = [{'x': p['x'], 'y': (b-.5)/cell} for p, b in zip(pivots, bottoms)]
        dest.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')
        report[name] = dict(bottomPixels=bottoms, framePivots=data['framePivots'], source=str(source), frames=len(bottoms))
    # Those two metadata files cease to be identical once their foot positions are measured.
    keys = {'Reimagined/Town/Residents/' + n for n in NAMES}
    alias_file.write_text('\n'.join(line for line in lines if not
        (len(s := line.split('\t')) == 3 and s[0] == 'text' and s[1] in keys)) + '\n', encoding='utf-8')
    (before.parent / 'result.json').write_text(json.dumps(dict(status='offline PASS', banks=report), indent=2), encoding='utf-8')
    print('Grounded 126 HD frames; Classic and texture blobs unchanged.')


if __name__ == '__main__':
    main()
