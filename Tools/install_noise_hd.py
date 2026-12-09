"""Lossless-layout install of approved Noise art into the Reimagined overlay.

Keep the same384px cels as the approved full sheet, store each base pose only
once, and reference/mirror it from all eight direction sequences.
"""
import json
import math
from pathlib import Path
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT / 'ArtExperiments/NoiseHD/FullSheet-v1'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'


def main():
    metadata = json.loads((SOURCE / 'Noise-HD-full-8directions.json').read_text())
    atlas = Image.new('RGBA', (3072, 2688))
    rects = []
    anchor_x, anchor_y = 192, (304 + (59 - 54) * 6.0) * .75
    for pose in range(56):
        image = Image.open(SOURCE / 'frames' / f'Noise_pose{min(pose,54):03d}.png').convert('RGBA')
        image = image.resize((384, 384), Image.Resampling.LANCZOS)
        atlas.alpha_composite(image, (pose % 8 * 384, pose // 8 * 384))
        left, top, right, bottom = image.getchannel('A').getbbox()
        # Trim empty frame padding while retaining the common floor anchor.
        # Otherwise sprite bounds/depth/shadows would extend below the feet.
        left = max(0, min(left - 2, math.floor(anchor_x)))
        top = max(0, min(top - 2, math.floor(anchor_y)))
        right = min(384, max(right + 2, math.ceil(anchor_x)))
        bottom = min(384, max(bottom + 2, math.ceil(anchor_y)))
        rects.append({'x': pose % 8 * 384 + left, 'y': 2688 - (pose // 8 * 384 + bottom),
                      'width': right - left, 'height': bottom - top,
                      'pivotX': (anchor_x - left) / (right - left),
                      'pivotY': (bottom - anchor_y) / (bottom - top)})
    layout = {'cellSize': 384, 'columns': 8, 'rows': 7, 'ticksPerSecond': 60,
              'pixelsPerUnit': 288, 'pivotX': .5,
              # Source monster renderer uses64PPU, and the idle foot baseline
              # is native y59 rather than the raw bank's internal y54 anchor.
              'pivotY': 1 - (304 + (59 - 54) * 6.0) / 512,
              'flipX': [False, True, True, True, False, False, False, False],
              'frameRects': rects, 'actions': []}
    for name, action in metadata['actions'].items():
        directions = []
        for sequence in action['directions']:
            directions.append({'frames': [metadata['frames'][s['index']]['source_pose'] for s in sequence],
                               'ticks': [s['ticks'] for s in sequence]})
        layout['actions'].append({'name': name, 'directions': directions})
    # Native groups25/30/35 (eyes-closed flute: lower/hold/rise) are the sleep, as for Pulunpa;
    # the crouched pose the approved sheet labelled sleep is the recoil (2026-12-08).
    actions = {action['name']: action for action in layout['actions']}
    flute, crouch = actions['hit']['directions'], actions['sleep']['directions']
    actions['sleep']['directions'] = flute
    actions['hit']['directions'] = crouch
    actions['defeated']['directions'] = [dict(d) for d in crouch]
    # The magic/ability plays the flute: alternate the flute-at-mouth poses (owner, 2026-12-08).
    actions['magic']['directions'] = [{'frames': [d['frames'][0], d['frames'][-1]] * 2, 'ticks': [6, 6, 6, 6]} for d in flute]
    OUTPUT.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT / 'Noise.png')
    (OUTPUT / 'Noise.json').write_text(json.dumps(layout, indent=2), encoding='utf-8')
    print('Installed55unique384px + padding cels,7actions/8directions,288PPU')


if __name__ == '__main__':
    main()
