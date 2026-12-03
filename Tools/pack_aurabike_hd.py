"""Slice and align the approved Aura Bike trike sheets, without painting artwork.

Five imagegen views x four wheel phases; three opposite views use the project's
usual mirror convention. Delivers a standalone eight-direction test atlas.
"""
import hashlib
import json
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'ArtExperiments/AuraBikeHD/SpriteSheet-v1'
CANONICAL = ['N', 'NW', 'W', 'SW', 'S']
DIRECTIONS = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW']
MIRROR = {'NE': 'NW', 'E': 'W', 'SE': 'SW'}
CELL = 512


def bounds(image):
    return image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()


def main():
    cells, reports = {}, []
    for direction in CANONICAL:
        path = ROOT / 'raw' / f'{direction}.png'
        sheet = Image.open(path).convert('RGBA')
        if sheet.getchannel('A').histogram()[0] < sheet.width * sheet.height * .1:
            raise ValueError(f'{direction}: insufficient clear alpha; regenerate background')
        cells[direction] = []
        for frame in range(4):
            row, col = divmod(frame, 2)
            image = sheet.crop((round(col * sheet.width / 2), round(row * sheet.height / 2),
                                round((col + 1) * sheet.width / 2), round((row + 1) * sheet.height / 2)))
            original = bounds(image)
            if not original or original[0] <= 0 or original[1] <= 0 or original[2] >= image.width or original[3] >= image.height:
                raise ValueError(f'{direction} phase{frame}: cropped source cell {original}')
            # Keep source proportions: a side-view sheet may have wider cells.
            # All supplied views use the same approximate physical pixel scale.
            cells[direction].append(image)
        reports.append({'direction': direction, 'source_size': sheet.size,
                        'source_sha256': hashlib.sha256(path.read_bytes()).hexdigest()})

    boxes = [bounds(cell) for row in cells.values() for cell in row]
    scale = min(1, 420 / max(b[2] - b[0] for b in boxes), 420 / max(b[3] - b[1] for b in boxes))
    packed = {}
    for report in reports:
        direction = report['direction']
        row = []
        sizes = []
        for cell in cells[direction]:
            if scale < 1:
                cell = cell.resize((round(cell.width * scale), round(cell.height * scale)), Image.Resampling.LANCZOS)
            box = bounds(cell)
            sizes.append((box[2] - box[0], box[3] - box[1]))
            offset = (round(256 - (box[0] + box[2]) / 2), 464 - box[3])
            canvas = Image.new('RGBA', (CELL, CELL))
            canvas.alpha_composite(cell, offset)
            final = bounds(canvas)
            if min(final[:2]) < 16 or final[2] > 496 or final[3] != 464:
                raise ValueError(f'{direction}: unsafe packed bounds {final}')
            row.append(canvas)
        spread = [max(s[i] for s in sizes) / min(s[i] for s in sizes) - 1 for i in range(2)]
        if max(spread) > .08:
            raise ValueError(f'{direction}: animated silhouette varies more than8percent: {spread}')
        report.update(silhouette_sizes=sizes, relative_spread=spread)
        packed[direction] = row

    atlas = Image.new('RGBA', (4 * CELL, 8 * CELL))
    frame_dir = ROOT / 'frames'
    frame_dir.mkdir(parents=True, exist_ok=True)
    metadata = {'cellSize': CELL, 'columns': 4, 'rows': 8, 'frameCount': 32,
                'directions': DIRECTIONS, 'sourceDirections': CANONICAL, 'mirroredDirections': list(MIRROR),
                'pivotX': .5, 'pivotY': 48 / CELL, 'ticksPerSecond': 60,
                'requestedWheelPhasesDegrees': [0, 18, 36, 54], 'runtimeInstalled': False,
                'clips': {'idle': [], 'moving': []}, 'frames': []}
    for row, direction in enumerate(DIRECTIONS):
        source = MIRROR.get(direction, direction)
        for phase, cell in enumerate(packed[source]):
            if direction in MIRROR:
                cell = cell.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            atlas.alpha_composite(cell, (phase * CELL, row * CELL))
            name = f'AuraBike_{direction}_frame{phase}.png'
            cell.save(frame_dir / name)
            box = cell.getchannel('A').getbbox()
            left = max(0, min(box[0] - 2, 256))
            right = min(CELL, max(box[2] + 2, 256))
            top = max(0, min(box[1] - 2, 464))
            bottom = min(CELL, max(box[3] + 2, 464))
            metadata['frames'].append({'index': row * 4 + phase, 'direction': direction,
                'source': source, 'mirrored': direction in MIRROR, 'phase': phase, 'name': name,
                'opaqueBounds': bounds(cell), 'sha256': hashlib.sha256((frame_dir / name).read_bytes()).hexdigest(),
                'rect': [phase * CELL + left, atlas.height - (row * CELL + bottom), right - left, bottom - top],
                'pivot': [(256 - left) / (right - left), (bottom - 464) / (bottom - top)]})
        metadata['clips']['idle'].append({'frames': [row * 4], 'ticks': [60]})
        metadata['clips']['moving'].append({'frames': [row * 4 + i for i in range(4)], 'ticks': [6] * 4})
    atlas.save(ROOT / 'AuraBike-HD-8directions.png')
    (ROOT / 'AuraBike-HD-8directions.json').write_text(json.dumps(metadata, indent=2), encoding='utf-8')
    previews = []
    for phase in range(4):
        contact = Image.new('RGB', (4 * 192, 2 * 216), '#424d59')
        draw = ImageDraw.Draw(contact)
        for d, direction in enumerate(DIRECTIONS):
            cell = Image.open(frame_dir / f'AuraBike_{direction}_frame{phase}.png').convert('RGBA')
            cell = cell.resize((192, 192), Image.Resampling.LANCZOS)
            x, y = d % 4 * 192, d // 4 * 216
            draw.text((x + 8, y + 6), direction, fill='white')
            contact.paste(cell, (x, y + 24), cell)
        previews.append(contact)
    previews[0].save(ROOT / 'AuraBike-HD-motion.gif', save_all=True, append_images=previews[1:],
                     duration=100, loop=0, disposal=2)
    previews[0].save(ROOT / 'AuraBike-HD-angles.jpg', quality=95)
    turn = []
    for direction in DIRECTIONS:
        image = Image.open(frame_dir / f'AuraBike_{direction}_frame0.png').convert('RGBA')
        image = image.resize((384, 384), Image.Resampling.LANCZOS)
        canvas = Image.new('RGB', image.size, '#424d59')
        canvas.paste(image, (0, 0), image)
        turn.append(canvas)
    turn[0].save(ROOT / 'AuraBike-HD-turnaround.gif', save_all=True, append_images=turn[1:],
                 duration=250, loop=0, disposal=2)
    (ROOT / 'validation.json').write_text(json.dumps({'source_views': reports, 'scale': scale,
        'atlas_size': atlas.size, 'cellSize': CELL, 'directions': 8, 'phases': 4, 'cells': 32,
        'baseline': 464, 'runtime_modified': False}, indent=2), encoding='utf-8')
    with zipfile.ZipFile(ROOT / 'AuraBike-HD-spritesheet.zip', 'w', zipfile.ZIP_DEFLATED) as archive:
        for path in [ROOT / 'AuraBike-HD-8directions.png', ROOT / 'AuraBike-HD-8directions.json',
                     ROOT / 'AuraBike-HD-motion.gif', ROOT / 'AuraBike-HD-turnaround.gif', ROOT / 'validation.json']:
            archive.write(path, path.name)
        for path in sorted(frame_dir.glob('*.png')):
            archive.write(path, 'frames/' + path.name)
        for name in ('README.md', 'PROMPTS.md', 'generation-manifest.json'):
            if (ROOT / name).exists():
                archive.write(ROOT / name, name)
    print('Packed32cels,2048x4096 RGBA atlas,8directions/4phases')


if __name__ == '__main__':
    main()
