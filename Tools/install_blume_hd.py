"""Lossless-layout install of approved Blume art into the Reimagined overlay.

Keep the same384px cels as the approved full sheet, store each base pose only
once, and reference/mirror it from all eight direction sequences.
"""
import json
import math
from pathlib import Path
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT / 'ArtExperiments/BlumeHD/FullSheet-v1'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'


def main():
    metadata = json.loads((SOURCE / 'Blume-HD-full-8directions.json').read_text())
    atlas = Image.new('RGBA', (3840, 3072))
    rects = []
    anchor_x, anchor_y = 192, (320 + (71 - 66) * 5.0) * .75
    for pose in range(80):
        image = Image.open(SOURCE / 'frames' / f'Blume_pose{pose:03d}.png').convert('RGBA')
        image = image.resize((384, 384), Image.Resampling.LANCZOS)
        atlas.alpha_composite(image, (pose % 10 * 384, pose // 10 * 384))
        left, top, right, bottom = image.getchannel('A').getbbox()
        # Trim empty frame padding while retaining the common floor anchor.
        # Otherwise sprite bounds/depth/shadows would extend below the feet.
        left = max(0, min(left - 2, math.floor(anchor_x)))
        top = max(0, min(top - 2, math.floor(anchor_y)))
        right = min(384, max(right + 2, math.ceil(anchor_x)))
        bottom = min(384, max(bottom + 2, math.ceil(anchor_y)))
        rects.append({'x': pose % 10 * 384 + left, 'y': 3072 - (pose // 10 * 384 + bottom),
                      'width': right - left, 'height': bottom - top,
                      'pivotX': (anchor_x - left) / (right - left),
                      'pivotY': (bottom - anchor_y) / (bottom - top)})
    layout = {'cellSize': 384, 'columns': 10, 'rows': 8, 'ticksPerSecond': 60,
              'pixelsPerUnit': 240, 'pivotX': .5,
              # Source monster renderer uses64PPU, and the idle foot baseline
              # is native y71 rather than the raw bank's internal y66 anchor.
              'pivotY': 1 - (320 + (71 - 66) * 5.0) / 512,
              'flipX': [False, True, True, True, False, False, False, False],
              'frameRects': rects, 'actions': []}
    for name, action in metadata['actions'].items():
        directions = []
        for sequence in action['directions']:
            directions.append({'frames': [metadata['frames'][s['index']]['source_pose'] for s in sequence],
                               'ticks': [s['ticks'] for s in sequence]})
        layout['actions'].append({'name': name, 'directions': directions})
    OUTPUT.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT / 'Blume.png')
    (OUTPUT / 'Blume.json').write_text(json.dumps(layout, indent=2), encoding='utf-8')
    print('Installed80unique384px cels,7actions/8directions,240PPU')


if __name__ == '__main__':
    main()
