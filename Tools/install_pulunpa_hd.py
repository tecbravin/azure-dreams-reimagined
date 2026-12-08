"""Lossless-layout install of approved Pulunpa art into the Reimagined overlay.

Keep the same384px cels as the approved full sheet, store each base pose only
once, and reference/mirror it from all eight direction sequences.
"""
import json
import math
from pathlib import Path
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT / 'ArtExperiments/PulunpaHD/FullSheet-v1'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'


def main():
    metadata = json.loads((SOURCE / 'Pulunpa-HD-full-8directions.json').read_text())
    atlas = Image.new('RGBA', (3840, 2304))
    rects = []
    anchor_x, anchor_y = 192, (304 + (63 - 56) * 6.75) * .75
    for pose in range(60):
        image = Image.open(SOURCE / 'frames' / f'Pulunpa_pose{pose:03d}.png').convert('RGBA')
        image = image.resize((384, 384), Image.Resampling.LANCZOS)
        atlas.alpha_composite(image, (pose % 10 * 384, pose // 10 * 384))
        left, top, right, bottom = image.getchannel('A').getbbox()
        # Trim empty frame padding while retaining the common floor anchor.
        # Otherwise sprite bounds/depth/shadows would extend below the feet.
        left = max(0, min(left - 2, math.floor(anchor_x)))
        top = max(0, min(top - 2, math.floor(anchor_y)))
        right = min(384, max(right + 2, math.ceil(anchor_x)))
        bottom = min(384, max(bottom + 2, math.ceil(anchor_y)))
        rects.append({'x': pose % 10 * 384 + left, 'y': 2304 - (pose // 10 * 384 + bottom),
                      'width': right - left, 'height': bottom - top,
                      'pivotX': (anchor_x - left) / (right - left),
                      'pivotY': (bottom - anchor_y) / (bottom - top)})
    layout = {'cellSize': 384, 'columns': 10, 'rows': 6, 'ticksPerSecond': 60,
              'pixelsPerUnit': 324, 'pivotX': .5,
              # Source monster renderer uses64PPU, and the idle foot baseline
              # is native y63 rather than the raw bank's internal y56 anchor.
              'pivotY': 1 - (304 + (63 - 56) * 6.75) / 512,
              'flipX': [False, True, True, True, False, False, False, False],
              'frameRects': rects, 'actions': []}
    for name, action in metadata['actions'].items():
        directions = []
        for sequence in action['directions']:
            directions.append({'frames': [metadata['frames'][s['index']]['source_pose'] for s in sequence],
                               'ticks': [s['ticks'] for s in sequence]})
        layout['actions'].append({'name': name, 'directions': directions})
    # The generic group20 is upright for Pulunpa, not sleep. Reuse the
    # already-installed fall cels40..59, then hold the final lying pose.
    actions = {action['name']: action for action in layout['actions']}
    actions['sleep']['directions'] = json.loads(json.dumps(actions['hit']['directions']))
    OUTPUT.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT / 'Pulunpa.png')
    (OUTPUT / 'Pulunpa.json').write_text(json.dumps(layout, indent=2), encoding='utf-8')
    print('Installed60unique384px cels,7actions/8directions,324PPU')


if __name__ == '__main__':
    main()
