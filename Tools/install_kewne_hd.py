"""Install approved Kewne gameplay art, preserving native scale and Classic assets."""
import json
import math
from pathlib import Path
from PIL import Image
import numpy as np
from normalize_kewne_hd import head_bounds

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT / 'ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned'
OLD = PROJECT / 'ArtExperiments/KewneSpriteHD/FullSheet-v1'
OUTPUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD'


def main():
    metadata = json.loads((SOURCE / 'Kewne-HD-full-8directions.json').read_text())
    poses = json.loads((SOURCE / 'source-map.json').read_text())['used']
    indices = {pose: index for index, pose in enumerate(poses)}
    native = Image.open(PROJECT.parent / 'extracted_assets/rom_monster_sprites/02_Kewne.png').convert('RGBA')
    classic = Image.open(PROJECT / 'Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png').convert('RGBA')
    anchors = []
    for d in range(5):
        p = d * 8
        bounds = native.crop((p % 16 * 96, p // 16 * 96, (p % 16 + 1) * 96, (p // 16 + 1) * 96)).getchannel('A').getbbox()
        old = classic.crop((0, d * 64, 64, (d + 1) * 64)).getchannel('A').getbbox()
        # Source bank anchor27,41; art enlargement6x and runtime reduction.75x.
        # Register each view at the old 64px cel's body centre and y56 feet.
        anchors.append(((256 + ((bounds[0] + bounds[2]) / 2 - 27 - ((old[0] + old[2]) / 2 - 32)) * 6) * .75,
                        (288 + (bounds[3] - 41) * 6) * .75))
    # v2 cels share headX256/feetY440; preserve each native view's old world anchor.
    for d in range(5):
        old = Image.open(OLD/'frames'/f'Kewne_pose{d*8:03d}.png').convert('RGBA')
        head = head_bounds(old);a=np.asarray(old);rgb=a[:,:,:3].astype(float)
        feet=(a[:,:,3]>127)&(rgb[:,:,0]>rgb[:,:,1]*1.12)&(rgb[:,:,1]>rgb[:,:,2]*1.4)
        yy,xx=np.where(feet);old_foot=int(yy.max())+1
        ax,ay=anchors[d]
        anchors[d]=(ax+(256-(head[0]+head[2])/2)*.75,ay+(440-old_foot)*.75)
    atlas = Image.new('RGBA', (3840, 3840))
    rects = []
    for index, pose in enumerate(poses):
        d = pose // 8 if pose < 40 else (pose - 40) // 5 if pose < 65 else (pose - 65) // 5 if pose < 207 else (pose - 207) // 2 if pose < 217 else (pose - 217) // 4
        anchor_x, anchor_y = anchors[min(d, 4)]
        image = Image.open(SOURCE / 'frames' / f'Kewne_pose{pose:03d}.png').convert('RGBA').resize((384, 384), Image.Resampling.LANCZOS)
        atlas.alpha_composite(image, (index % 10 * 384, index // 10 * 384))
        left, top, right, bottom = image.getchannel('A').getbbox()
        left = max(0, min(left - 2, math.floor(anchor_x)))
        top = max(0, min(top - 2, math.floor(anchor_y)))
        right = min(384, max(right + 2, math.ceil(anchor_x)))
        bottom = min(384, max(bottom + 2, math.ceil(anchor_y)))
        rects.append(dict(x=index % 10 * 384 + left, y=3840 - (index // 10 * 384 + bottom),
                          width=right-left, height=bottom-top, pivotX=(anchor_x-left)/(right-left), pivotY=(bottom-anchor_y)/(bottom-top)))
    layout = dict(cellSize=384, columns=10, rows=10, ticksPerSecond=60, pixelsPerUnit=54*6*.75,
                  flipX=[False, True, True, True, False, False, False, False], frameRects=rects, actions=[])
    for name, action in metadata['actions'].items():
        layout['actions'].append(dict(name=name, directions=[dict(
            frames=[indices[metadata['frames'][entry['index']]['source_pose']] for entry in sequence],
            ticks=[entry['ticks'] for entry in sequence]) for sequence in action['directions']]))
    OUTPUT.mkdir(parents=True, exist_ok=True)
    atlas.save(OUTPUT / 'Kewne.png')
    (OUTPUT / 'Kewne.json').write_text(json.dumps(layout, indent=2), encoding='utf-8')
    # Kewne's four source CLUTs are identical; applying a generated LUT would
    # unnecessarily alter the approved art. Assert this source fact on reinstall.
    catalog = json.loads((PROJECT / 'Assets/AzureDreams/Resources/Town/Retail/monster_palettes.json').read_text())
    palette = next(e for e in catalog['entries'] if e['species'] == 2)
    assert all(palette[v] == palette['enemy'] for v in ['fire', 'water', 'wind'])
    print('Installed100poses/7actions/8directions,243PPU; four native palettes identical.')


if __name__ == '__main__':
    main()
