"""Pack the approved Pulunpa HD style into all seven project gameplay actions.

Artwork comes from imagegen; this script only slices, resamples, places and
mirrors cels, retaining original pose IDs, anchor and animation tick sequences.
"""
import hashlib
import json
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'ArtExperiments/PulunpaHD/FullSheet-v1'
CELL = 512
SOURCE_SCALE = 6.75
ANCHOR = (256, 304)
SHEET_CELL = 384
DIRECTIONS = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW']
SOURCE_ROWS = [4, 3, 2, 1, 0, 1, 2, 3]
MIRRORED = [False, True, True, True, False, False, False, False]


def box(image):
    return image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()


def slice_grid(path):
    image = Image.open(path).convert('RGBA')
    if image.getchannel('A').histogram()[0] < image.width * image.height // 10:
        raise ValueError(f'Background is not transparent: {path}')
    return [image.crop((round(c * image.width / 3), round(r * image.height / 3),
                        round((c + 1) * image.width / 3), round((r + 1) * image.height / 3)))
            for r in range(3) for c in range(3)]


def choose_frame(sequence, phase):
    ticks = phase * sum(s['ticks'] for s in sequence)
    for entry in sequence:
        ticks -= entry['ticks']
        if ticks < 0:
            return entry['frame']
    return sequence[-1]['frame']


def main():
    source_map = json.loads((ROOT / 'source-map.json').read_text())
    native_path = PROJECT.parent / 'extracted_assets/rom_monster_sprites/21_Pulunpa.png'
    native = Image.open(native_path).convert('RGBA')
    if hashlib.sha256(native_path.read_bytes()).hexdigest() != source_map['source_sha256']:
        raise ValueError('Original sprite atlas changed')
    generated = dict(enumerate(slice_grid(ROOT.parent / 'pulunpa-hd-test-v1-raw.png')))
    for batch in source_map['batches']:
        cells = slice_grid(ROOT / 'raw' / f'batch{batch["batch"]}.png')
        generated.update(zip(batch['frames'], cells))
    if sorted(generated) != list(range(60)):
        raise ValueError('Missing one of the60source poses')

    frames_dir = ROOT / 'frames'
    frames_dir.mkdir(exist_ok=True)
    frames, report = {}, []
    for pose in range(60):
        original = native.crop((pose % 16 * 96, pose // 16 * 96,
                                (pose % 16 + 1) * 96, (pose // 16 + 1) * 96))
        original_box = box(original)
        cell = generated[pose]
        bounds = box(cell)
        if not bounds or bounds[0] <= 0 or bounds[1] <= 0 or bounds[2] >= cell.width or bounds[3] >= cell.height:
            raise ValueError(f'Pose{pose} touches its source cell border: {bounds}')
        # The original anchor is (44,56). Fit the generated cel at its original
        # relative height/position so jumps, squash and cast extension survive.
        target_height = (original_box[3] - original_box[1]) * SOURCE_SCALE
        scale = target_height / (bounds[3] - bounds[1])
        crop = cell.crop(bounds)
        crop = crop.resize((round(crop.width * scale), round(crop.height * scale)), Image.Resampling.LANCZOS)
        center = ANCHOR[0] + ((original_box[0] + original_box[2]) / 2 - 44) * SOURCE_SCALE
        offset = (round(center - crop.width / 2), round(ANCHOR[1] + (original_box[1] - 56) * SOURCE_SCALE))
        canvas = Image.new('RGBA', (CELL, CELL))
        canvas.alpha_composite(crop, offset)
        final = box(canvas)
        if final[0] < 12 or final[1] < 12 or final[2] > CELL - 12 or final[3] > CELL - 12:
            raise ValueError(f'Pose{pose} needs more framing margin: {final}')
        name = f'Pulunpa_pose{pose:03d}.png'
        canvas.save(frames_dir / name)
        frames[pose] = canvas
        report.append({'pose': pose, 'source_bounds': original_box, 'generated_bounds': bounds,
                       'packed_bounds': final, 'offset': offset, 'scale': scale,
                       'sha256': hashlib.sha256((frames_dir / name).read_bytes()).hexdigest()})

    # Pack all runtime states. Repeated original poses stay repeated references,
    # rather than inventing different art for attack/sleep fallback cels.
    actions, column_count = {}, 0
    for action, directions in source_map['actions'].items():
        unique = [list(dict.fromkeys(s['frame'] for s in sequence)) for sequence in directions]
        count = len(unique[0])
        if any(len(row) != count for row in unique):
            raise ValueError(f'Unequal direction frame counts for {action}')
        actions[action] = {'start_column': column_count, 'count': count, 'source_poses': unique,
                           'source_sequences': directions}
        column_count += count
    atlas = Image.new('RGBA', (column_count * SHEET_CELL, 8 * SHEET_CELL))
    entries = []
    for direction, (source_row, mirror) in enumerate(zip(SOURCE_ROWS, MIRRORED)):
        for action, details in actions.items():
            for index, pose in enumerate(details['source_poses'][source_row]):
                cell = frames[pose]
                if mirror:
                    cell = cell.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                cell = cell.resize((SHEET_CELL, SHEET_CELL), Image.Resampling.LANCZOS)
                col = details['start_column'] + index
                atlas.alpha_composite(cell, (col * SHEET_CELL, direction * SHEET_CELL))
                entries.append({'direction': DIRECTIONS[direction], 'source_direction': source_row,
                                'mirrored': mirror, 'action': action, 'source_pose': pose,
                                'column': col, 'row': direction, 'index': direction * column_count + col})
            details.setdefault('directions', []).append([
                {'index': direction * column_count + details['start_column'] +
                          details['source_poses'][source_row].index(s['frame']), 'ticks': s['ticks']}
                for s in details['source_sequences'][source_row]])
    atlas.save(ROOT / 'Pulunpa-HD-full-8directions.png')
    metadata = {'cellSize': SHEET_CELL, 'columns': column_count, 'rows': 8, 'directions': DIRECTIONS,
                'frameCount': len(entries), 'unique_source_poses': 60,
                'pivotX': ANCHOR[0] / CELL, 'pivotY': 1 - ANCHOR[1] / CELL,
                'pixelsPerUnit': 48 * SOURCE_SCALE * SHEET_CELL / CELL, 'ticksPerSecond': 60,
                'nativeOrigin': [44, 56], 'mirroredDirections': ['NE', 'E', 'SE'],
                'runtimeInstalled': False, 'actions': actions, 'frames': entries}
    (ROOT / 'Pulunpa-HD-full-8directions.json').write_text(json.dumps(metadata, indent=2), encoding='utf-8')

    actions_dir = ROOT / 'actions'
    actions_dir.mkdir(exist_ok=True)
    for action, details in actions.items():
        strip = Image.new('RGBA', (details['count'] * CELL, 5 * CELL))
        for d, poses in enumerate(details['source_poses']):
            for i, pose in enumerate(poses):
                strip.alpha_composite(frames[pose], (i * CELL, d * CELL))
        strip.save(actions_dir / f'Pulunpa-{action}-5directions.png')

    # Compact animated matrix: all seven actions in all eight directions.
    previews = []
    for step in range(16):
        contact = Image.new('RGB', (len(actions) * 112 + 32, 8 * 112 + 24), '#424d59')
        draw = ImageDraw.Draw(contact)
        for column, (action, details) in enumerate(actions.items()):
            draw.text((column * 112 + 36, 6), action, fill='white')
            for d, source_row in enumerate(SOURCE_ROWS):
                pose = choose_frame(details['source_sequences'][source_row], step / 16)
                image = frames[pose]
                if MIRRORED[d]:
                    image = image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                image = image.resize((112, 112), Image.Resampling.LANCZOS)
                contact.paste(image, (column * 112 + 32, d * 112 + 24), image)
                draw.text((2, d * 112 + 60), DIRECTIONS[d], fill='white')
        previews.append(contact)
    previews[0].save(ROOT / 'Pulunpa-all-actions-preview.gif', save_all=True, append_images=previews[1:],
                     duration=80, loop=0, disposal=2)
    previews[0].save(ROOT / 'Pulunpa-all-actions-preview.jpg', quality=95)
    walk_preview = []
    for step in range(16):
        contact = Image.new('RGB', (4 * 192, 2 * 216), '#424d59')
        draw = ImageDraw.Draw(contact)
        for d, source_row in enumerate(SOURCE_ROWS):
            pose = choose_frame(actions['walk']['source_sequences'][source_row], step / 16)
            image = frames[pose]
            if MIRRORED[d]:
                image = image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            # Fixed camera crop for the walk preview only, not the delivered cels.
            image = image.crop((64, 16, 448, 400)).resize((192, 192), Image.Resampling.LANCZOS)
            x, y = d % 4 * 192, d // 4 * 216
            draw.text((x + 8, y + 6), DIRECTIONS[d], fill='white')
            contact.paste(image, (x, y + 24), image)
        walk_preview.append(contact)
    walk_preview[0].save(ROOT / 'Pulunpa-walk-8directions.gif', save_all=True,
                          append_images=walk_preview[1:], duration=80, loop=0, disposal=2)
    (ROOT / 'validation.json').write_text(json.dumps({'poses': report, 'cell_size': CELL,
        'atlas_size': atlas.size, 'action_cells': len(entries), 'source_hash_preserved': True,
        'original_first9_art_reused': True, 'all_seven_actions': list(actions)}, indent=2), encoding='utf-8')
    with zipfile.ZipFile(ROOT / 'Pulunpa-HD-complete.zip', 'w', zipfile.ZIP_DEFLATED) as archive:
        for path in [ROOT / 'Pulunpa-HD-full-8directions.png', ROOT / 'Pulunpa-HD-full-8directions.json']:
            archive.write(path, path.name)
        for folder in (frames_dir, actions_dir):
            for path in sorted(folder.glob('*.png')):
                archive.write(path, path.relative_to(ROOT))
        archive.write(ROOT / 'Pulunpa-all-actions-preview.gif', 'preview.gif')
        archive.write(ROOT / 'Pulunpa-walk-8directions.gif', 'walk-preview.gif')
    print(json.dumps({'uniquePoses': len(frames), 'actions': len(actions), 'directions': 8,
                      'cells': len(entries), 'size': atlas.size}))


if __name__ == '__main__':
    main()
