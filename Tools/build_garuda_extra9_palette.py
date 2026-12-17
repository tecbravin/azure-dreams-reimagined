"""Build the Garuda HD colour LUT from archived customPalettes.json Extra 9."""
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
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Garuda_Lut_extra9.png'
# These are the three Garuda mask regions installed by install_garuda_hd.py:
# plum body, tan wing/beak, and pink spindle tip.
RAMPS = ((2, 3, 4, 5, 6, 7), (12, 13, 14), (8, 9, 10, 11))


def rgb(value):
    return ((value >> 16) & 255, (value >> 8) & 255, value & 255)


def luminance(color):
    r, g, b = color
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def chunk(kind, payload):
    data = kind + payload
    return struct.pack('>I', len(payload)) + data + struct.pack('>I', zlib.crc32(data) & 0xffffffff)


def write_rgb_png(path, rows):
    raw = b''.join(b'\0' + bytes(row) for row in rows)
    png = (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 256, 4, 8, 2, 0, 0, 0)) +
           chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
    path.write_bytes(png)


def build_row(native, custom, ramp):
    knots = sorted((luminance(rgb(native[index])), rgb(int(custom[index][1:], 16))) for index in ramp)
    lo, hi = knots[0][0], knots[-1][0]
    row = []
    for level in range(256):
        upper = next((i for i, knot in enumerate(knots) if knot[0] >= level), len(knots) - 1)
        if upper == 0:
            color = knots[0][1]
        elif level > hi:
            base = knots[-1][1]
            t = (level - hi) / (255 - hi) if hi < 255 else 0
            color = tuple(base[c] + (255 - base[c]) * t for c in range(3))
        else:
            low_l, low_c = knots[upper - 1]
            high_l, high_c = knots[upper]
            t = 0 if high_l == low_l else (level - low_l) / (high_l - low_l)
            color = tuple(low_c[c] + (high_c[c] - low_c[c]) * t for c in range(3))
        if level < lo and lo > 0:
            color = tuple(channel * level / lo for channel in color)
        row.extend(max(0, min(255, int(round(value)))) for value in color)
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=DEFAULT_SOURCE)
    args = parser.parse_args()

    custom_json = json.loads(args.source.read_text(encoding='utf-8-sig'))
    colors = custom_json['monsters']['41']['9']
    if len(colors) != 16 or any(len(color) != 7 or not color.startswith('#') for color in colors):
        raise ValueError('Expected 16 #RRGGBB colours in monsters/41/9')
    palette_json = json.loads(PALETTE_FILE.read_text(encoding='utf-8-sig'))
    native = next(entry['enemy'] for entry in palette_json['entries'] if entry['species'] == 41)

    rows = [build_row(native, colors, ramp) for ramp in RAMPS]
    rows.append([channel for value in range(256) for channel in (value, value, value)])
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    write_rgb_png(OUTPUT, rows)

    template_path = Path(str(OUTPUT.parent / 'Garuda_Lut_enemy.png') + '.meta')
    template = template_path.read_text(encoding='utf-8')
    guid = uuid.uuid5(uuid.NAMESPACE_URL, OUTPUT.as_posix()).hex
    old_guid = template.split('guid: ', 1)[1].splitlines()[0]
    template = template.replace(old_guid, guid, 1)
    Path(str(OUTPUT) + '.meta').write_text(template, encoding='utf-8')

    evidence = PROJECT / 'Validation/GarudaExtra9Palette'
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / 'source.json').write_text(json.dumps({
        'source': str(args.source), 'sourceSha256': hashlib.sha256(args.source.read_bytes()).hexdigest(),
        'species': 41, 'extra': 9, 'colors': colors, 'maskRamps': [list(ramp) for ramp in RAMPS],
        'output': str(OUTPUT), 'outputSha256': hashlib.sha256(OUTPUT.read_bytes()).hexdigest(),
        'lutSize': [256, 4], 'format': 'RGB PNG', 'interpolation': 'native enemy luminance',
    }, indent=2), encoding='utf-8')
    print(f'Created {OUTPUT.name} (256x4 RGB) from Extra 9 with mask ramps {list(RAMPS)}.')


if __name__ == '__main__':
    main()
