"""Build an optional Oleem-blue HD palette for the Mandara."""
import hashlib
import json
import struct
import uuid
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
PALETTE_FILE = PROJECT / 'Assets/AzureDreams/Resources/Town/Retail/monster_palettes.json'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Mandara_Lut_oleem_blue.png'
# These three ranges correspond to the red body, gold trim and blue accessories
# in install_mandara_hd.py. This is an optional remake palette, not a native CLUT.
REGIONS = ((10, 11, 12, 13, 14), (2, 3, 4, 5, 6, 7, 8), (18, 19, 20, 21, 22, 23, 24))
BLUE_RAMPS = (
    ('#d8f6ff', '#91dcff', '#4ab6f5', '#247bd1', '#103f83'),
    ('#effcff', '#bdeeff', '#7dcff5', '#459dd8', '#2468a6', '#164678', '#0c2b4e'),
    ('#d7f1ff', '#a3dcff', '#70b9f5', '#4289d2', '#285ba6', '#183a73', '#0b2048'),
)


def rgb(value):
    return ((value >> 16) & 255, (value >> 8) & 255, value & 255)


def luminance(color):
    r, g, b = color
    return .2126 * r + .7152 * g + .0722 * b


def chunk(kind, payload):
    data = kind + payload
    return struct.pack('>I', len(payload)) + data + struct.pack('>I', zlib.crc32(data) & 0xffffffff)


def write_png(path, rows):
    raw = b''.join(b'\0' + bytes(row) for row in rows)
    path.write_bytes(b'\x89PNG\r\n\x1a\n' +
                     chunk(b'IHDR', struct.pack('>IIBBBBB', 256, 4, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def build_rows(enemy):
    rows = []
    for indices, colors in zip(REGIONS, BLUE_RAMPS):
        native = sorted((luminance(rgb(enemy[i])), rgb(enemy[i])) for i in indices)
        positions = [native[-1][0] - (native[-1][0] - native[0][0]) * i / (len(colors) - 1)
                     for i in range(len(colors))]
        stops = sorted(zip(positions, (tuple(int(h[i:i + 2], 16) for i in (1, 3, 5)) for h in colors)))
        row = []
        for level in range(256):
            upper = next((i for i, stop in enumerate(stops) if stop[0] >= level), len(stops) - 1)
            if upper == 0:
                color = stops[0][1]
            else:
                lo, a = stops[upper - 1]
                hi, b = stops[upper]
                t = 0 if hi == lo else (level - lo) / (hi - lo)
                color = tuple(round(a[c] + (b[c] - a[c]) * t) for c in range(3))
            row.extend(max(0, min(255, c)) for c in color)
        rows.append(row)
    rows.append([c for level in range(256) for c in (level, level, level)])
    return rows


def main():
    data = json.loads(PALETTE_FILE.read_text(encoding='utf-8-sig'))
    mandara = next(entry for entry in data['entries'] if entry['species'] == 39)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    write_png(OUTPUT, build_rows(mandara['enemy']))

    template_path = OUTPUT.parent / 'Mandara_Lut_enemy.png.meta'
    meta = Path(str(OUTPUT) + '.meta')
    template = template_path.read_text(encoding='utf-8')
    guid = uuid.uuid5(uuid.NAMESPACE_URL, OUTPUT.as_posix()).hex
    template = template.replace(template.split('guid: ', 1)[1].splitlines()[0], guid, 1)
    meta.write_text(template, encoding='utf-8')

    evidence = PROJECT / 'Validation/MandaraOleemPalette'
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / 'source.json').write_text(json.dumps({
        'species': 39, 'name': 'Mandara', 'variant': 'oleem_blue',
        'sourcePalette': 'Mandara enemy luminance ramps (monster_palettes.json)',
        'regions': [list(x) for x in REGIONS], 'colorsLightToDark': [list(x) for x in BLUE_RAMPS],
        'output': str(OUTPUT), 'sha256': hashlib.sha256(OUTPUT.read_bytes()).hexdigest(),
        'dimensions': [256, 4], 'format': 'RGB PNG',
        'note': 'Custom blue remake palette; Oleem is a colour theme requested by the owner, not a native Mandara CLUT.'
    }, indent=2), encoding='utf-8')
    print(f'Created {OUTPUT.name}: 256x4 RGB, 3 Mandara regions, deterministic output.')


if __name__ == '__main__':
    main()
