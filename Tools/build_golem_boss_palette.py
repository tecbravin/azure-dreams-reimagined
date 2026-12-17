"""Build a Golem Boss HD colour LUT from archived customPalettes.json Extra 7.

This adds an optional palette only. It does not edit the atlas, mask, native
palettes, or the existing enemy/fire/water/wind LUTs. Uses Python stdlib only.
"""
import argparse
import hashlib
import json
import struct
import uuid
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
DEFAULT_SOURCE = PROJECT.parent / 'Old Files/Reimagined unused AzureDreams-misc 2026-12-03/Assets/' \
    'AzureDreams/Sprites/Monsters/Community/customPalettes.json'
PALETTE_FILE = PROJECT / 'Assets/AzureDreams/Resources/Town/Retail/monster_palettes.json'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Golem_Lut_boss.png'
RAMP = (1, 2, 3, 4, 5, 6, 12)  # Golem's bronze body indices, from install_golem_hd.py.


def rgb(value):
    return ((value >> 16) & 255, (value >> 8) & 255, value & 255)


def luminance(value):
    r, g, b = rgb(value)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def write_rgb_png(path, width, height, rows):
    def chunk(kind, payload):
        data = kind + payload
        return struct.pack('>I', len(payload)) + data + struct.pack('>I', zlib.crc32(data) & 0xffffffff)

    raw = b''.join(b'\0' + bytes(row) for row in rows)
    png = (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)) +
           chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
    path.write_bytes(png)


def build_lut(native, custom):
    # The HD shader maps sprite luminance to the corresponding native CLUT
    # colour. Interpolate in ascending luminance, matching build_monster_hd_variants.py.
    knots = sorted((luminance(native[i]), rgb(int(custom[i].lstrip('#'), 16))) for i in RAMP)
    lo, hi = knots[0][0], knots[-1][0]
    row = []
    for level in range(256):
        upper = next((i for i, knot in enumerate(knots) if knot[0] >= level), len(knots) - 1)
        if upper == 0:
            color = knots[0][1]
        elif level > hi:
            base = knots[-1][1]
            color = tuple(base[c] + (255 - base[c]) * (level - hi) / (255 - hi) for c in range(3))
        else:
            low_l, low_c = knots[upper - 1]
            high_l, high_c = knots[upper]
            t = 0 if high_l == low_l else (level - low_l) / (high_l - low_l)
            color = tuple(low_c[c] + (high_c[c] - low_c[c]) * t for c in range(3))
        if level < lo and lo > 0:
            color = tuple(channel * level / lo for channel in color)
        row.extend(max(0, min(255, int(round(v)))) for v in color)

    rows = [row]
    # Unused rows are identity LUTs, consistent with the four-row shader contract.
    for _ in range(3):
        rows.append([channel for value in range(256) for channel in (value, value, value)])
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=DEFAULT_SOURCE)
    args = parser.parse_args()

    custom_json = json.loads(args.source.read_text(encoding='utf-8-sig'))
    colors = custom_json['monsters']['44']['7']
    if len(colors) != 16 or any(len(c) != 7 or not c.startswith('#') for c in colors):
        raise ValueError('Expected 16 #RRGGBB colours in monsters/44/7')
    native_json = json.loads(PALETTE_FILE.read_text(encoding='utf-8-sig'))
    native = next(e['enemy'] for e in native_json['entries'] if e['species'] == 44)
    rows = build_lut(native, colors)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    write_rgb_png(OUTPUT, 256, 4, rows)

    meta_path = Path(str(OUTPUT) + '.meta')
    template = Path(str(OUTPUT.parent / 'Golem_Lut_enemy.png') + '.meta').read_text(encoding='utf-8')
    guid = uuid.uuid5(uuid.NAMESPACE_URL, OUTPUT.as_posix()).hex
    if f'guid: {guid}' not in template:
        template = template.replace(template.split('guid: ', 1)[1].splitlines()[0], guid, 1)
    meta_path.write_text(template, encoding='utf-8')

    evidence = PROJECT / 'Validation/GolemBossPalette'
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / 'source.json').write_text(json.dumps({
        'source': str(args.source), 'sourceSha256': hashlib.sha256(args.source.read_bytes()).hexdigest(),
        'species': 44, 'extra': 7, 'colors': colors, 'bodyIndices': list(RAMP),
        'output': str(OUTPUT), 'outputSha256': hashlib.sha256(OUTPUT.read_bytes()).hexdigest(),
        'lutSize': [256, 4], 'format': 'RGB PNG', 'interpolation': 'native enemy luminance',
    }, indent=2), encoding='utf-8')
    print(f'Created {OUTPUT.name} (256x4 RGB), mapped indices {list(RAMP)} from Extra 7.')


if __name__ == '__main__':
    main()
