"""Pack imagegen's three wing cels per Kewne pose; preserve alpha, align and preview.

Only technical cropping/resampling/translation: wing artwork comes from imagegen.
The approved still frame0 is never overwritten. Generated cels become frames1..3.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'ArtExperiments/KewneWingAnimation'
RUNTIME = PROJECT / 'Assets/StreamingAssets/Media/Reimagined/Portraits/Dialogue'
ACCEPTED = PROJECT.parent / '_Redesigned assets/Portraits/Accepted'


def bounds(image):
    return image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()


def gold_center(image):
    pixels = np.asarray(image).astype(np.int16)
    r, g, b, a = (pixels[:, :, i] for i in range(4))
    yy, xx = np.where((a > 200) & (r > 160) & (g > 85) & (r > b * 1.5) & (g > b * 1.3))
    if len(xx) < 100:
        raise ValueError('Missing golden body landmark')
    return float(xx.mean()), float(yy.mean())


def cel_bounds(image):
    """Slice the main connected cel, excluding a neighbouring cel's wing-tip spill.

    This determines a rectangular crop only; it never paints/removes image pixels.
    """
    mask = image.getchannel('A').point(lambda a: 255 if a >= 128 else 0)
    cx, cy = gold_center(image)
    pixels = np.asarray(image).astype(np.int16)
    yy, xx = np.where((pixels[:, :, 3] > 200) & (pixels[:, :, 0] > 160) &
                     (pixels[:, :, 1] > 85) & (pixels[:, :, 0] > pixels[:, :, 2] * 1.5) &
                     (pixels[:, :, 1] > pixels[:, :, 2] * 1.3))
    nearest = np.argmin((xx - cx) ** 2 + (yy - cy) ** 2)
    ImageDraw.floodfill(mask, (int(xx[nearest]), int(yy[nearest])), 128)
    box = mask.point(lambda a: 255 if a == 128 else 0).getbbox()
    return (max(0, box[0] - 2), max(0, box[1] - 2),
            min(image.width, box[2] + 2), min(image.height, box[3] + 2))


def fit_height(variant):
    """Safe envelope about the body landmark, including the widest wing position."""
    sheet = Image.open(ROOT / 'raw' / f'variant{variant}-sheet.png').convert('RGBA')
    left, right = [], []
    for i in range(3):
        cell = sheet.crop((round(i * sheet.width / 3), 0,
                           round((i + 1) * sheet.width / 3), sheet.height))
        cell = cell.crop(cel_bounds(cell))
        cx, _ = gold_center(cell)
        left.append(-cx / cell.height)
        right.append((cell.width - cx) / cell.height)
    return min(1408, 960 / (max(right) - min(left)))


def prepare(variant, common_height):
    source = ROOT / 'raw' / f'variant{variant}-sheet.png'
    sheet = Image.open(source).convert('RGBA')
    if sheet.getchannel('A').histogram()[0] < sheet.width * sheet.height // 10:
        raise ValueError(f'{source}: opaque background; regenerate')
    cells = [sheet.crop((round(i * sheet.width / 3), 0,
                         round((i + 1) * sheet.width / 3), sheet.height)) for i in range(3)]
    boxes = [cel_bounds(c) for c in cells]
    if any(b is None for b in boxes):
        raise ValueError(f'{source}: missing cel')
    still = Image.open(PROJECT / 'ArtExperiments/KewnePortraitSetHD/prepared' /
                       f'Kewne_variant{variant}_frame0.png').convert('RGBA')
    original = bounds(still)
    # Fit the whole cycle as one envelope; wing extension must not change body scale.
    height = common_height
    reference_cx = gold_center(still)[0]
    target_cx = 512 + (reference_cx - 512) * height / (original[3] - original[1])
    results, frames = [], []
    for i, (cell, box) in enumerate(zip(cells, boxes), 1):
        crop = cell.crop(box)
        scale = height / crop.height
        crop = crop.resize((round(crop.width * scale), round(height)), Image.Resampling.LANCZOS)
        cx, _ = gold_center(crop)
        x = round(target_cx - cx)
        # A shared shift below keeps very asymmetric poses safely in the canvas.
        results.append({'frame': i, 'source_bounds': box, 'scale': scale, 'x': x,
                        'y': 1472 - crop.height})
        frames.append(crop)
    shift = max(0, 24 - min(row['x'] for row in results))
    shift += min(0, 1000 - max(row['x'] + im.width + shift for row, im in zip(results, frames)))
    prepared = ROOT / 'prepared'
    previews = ROOT / 'previews'
    prepared.mkdir(parents=True, exist_ok=True)
    previews.mkdir(parents=True, exist_ok=True)
    normalized = []
    for row, crop in zip(results, frames):
        row['x'] += shift
        image = Image.new('RGBA', (1024, 1536))
        image.alpha_composite(crop, (row['x'], row['y']))
        box = bounds(image)
        if box[0] < 16 or box[1] < 16 or box[2] > 1008 or box[3] > 1500:
            raise ValueError(f'Variant{variant} frame{row["frame"]}: clipped framing {box}')
        name = f'Kewne_variant{variant}_frame{row["frame"]}.png'
        image.save(prepared / name)
        row.update(name=name, bounds=box, gold_center=gold_center(image),
                   sha256=hashlib.sha256((prepared / name).read_bytes()).hexdigest())
        normalized.append(image)
    cycle = []
    for i in (0, 1, 2, 1):
        image = normalized[i].resize((256, 384), Image.Resampling.LANCZOS)
        canvas = Image.new('RGB', image.size, '#424d59')
        canvas.paste(image, (0, 0), image)
        cycle.append(canvas)
    cycle[0].save(previews / f'Kewne_variant{variant}.gif', save_all=True,
                  append_images=cycle[1:], duration=140, loop=0, disposal=2)
    contact = Image.new('RGB', (768, 384), '#424d59')
    for i, frame in enumerate(normalized):
        thumbnail = frame.resize((256, 384), Image.Resampling.LANCZOS)
        contact.paste(thumbnail, (i * 256, 0), thumbnail)
    contact.save(previews / f'Kewne_variant{variant}-frames.jpg', quality=95)
    return {'variant': variant, 'source_size': sheet.size, 'body_height': height,
            'source_sha256': hashlib.sha256(source.read_bytes()).hexdigest(), 'frames': results}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--variants', type=int, nargs='+', default=list(range(13)))
    parser.add_argument('--install', action='store_true')
    args = parser.parse_args()
    common_height = min(fit_height(v) for v in args.variants)
    rows = [prepare(v, common_height) for v in args.variants]
    (ROOT / 'validation.json').write_text(json.dumps(rows, indent=2), encoding='utf-8')
    contacts = []
    for frame in (1, 2, 3, 2):
        contact = Image.new('RGB', (5 * 192, 3 * 312), '#424d59')
        draw = ImageDraw.Draw(contact)
        for row in rows:
            v = row['variant']
            image = Image.open(ROOT / 'prepared' / f'Kewne_variant{v}_frame{frame}.png').convert('RGBA')
            image = image.resize((192, 288), Image.Resampling.LANCZOS)
            x, y = v % 5 * 192, v // 5 * 312
            draw.text((x + 8, y + 4), f'Kewne {v}', fill='white')
            contact.paste(image, (x, y + 24), image)
        contacts.append(contact)
    contacts[0].save(ROOT / 'Kewne-all-13-wingbeat.gif', save_all=True,
                     append_images=contacts[1:], duration=140, loop=0, disposal=2)
    contacts[0].save(ROOT / 'Kewne-all-13-wings-up.jpg', quality=95)
    if args.install:
        for row in rows:
            for frame in row['frames']:
                for target in (RUNTIME, ACCEPTED):
                    target.mkdir(parents=True, exist_ok=True)
                    destination = target / frame['name']
                    if destination.exists():
                        backup = ROOT / 'before-install' / target.parent.name / frame['name']
                        backup.parent.mkdir(parents=True, exist_ok=True)
                        if not backup.exists():
                            shutil.copy2(destination, backup)
                    shutil.copy2(ROOT / 'prepared' / frame['name'], destination)
    print(json.dumps({'variants': len(rows), 'frames': len(rows) * 3, 'installed': args.install}))


if __name__ == '__main__':
    main()
