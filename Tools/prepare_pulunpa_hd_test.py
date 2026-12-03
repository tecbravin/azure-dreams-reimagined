"""Slice/align the imagegen Pulunpa nine-cel study and build preview GIFs.

Technical packing only; no new artwork or background removal is performed here.
"""
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'ArtExperiments/PulunpaHD'


def opaque_bounds(image):
    return image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()


def main():
    source = ROOT / 'pulunpa-hd-test-v1-raw.png'
    sheet = Image.open(source).convert('RGBA')
    if sheet.getchannel('A').histogram()[0] < sheet.width * sheet.height // 10:
        raise ValueError('Opaque background; regenerate with imagegen')
    cells, report = [], []
    for row in range(3):
        for column in range(3):
            cell = sheet.crop((round(column * sheet.width / 3), round(row * sheet.height / 3),
                               round((column + 1) * sheet.width / 3), round((row + 1) * sheet.height / 3)))
            box = opaque_bounds(cell)
            if not box or box[0] <= 0 or box[1] <= 0 or box[2] >= cell.width or box[3] >= cell.height:
                raise ValueError(f'Cel {row},{column} missing or touching boundary: {box}')
            cells.append(cell)
            report.append({'row': row, 'column': column, 'source_bounds': box})
    # One scale for the entire sheet; retain each cel's relative proportions/squash.
    # Fit the actual silhouettes instead of shrinking by the source's empty padding.
    scale = min(420 / max(r['source_bounds'][2] - r['source_bounds'][0] for r in report),
                420 / max(r['source_bounds'][3] - r['source_bounds'][1] for r in report))
    atlas = Image.new('RGBA', (1536, 1536))
    frames = ROOT / 'frames'
    frames.mkdir(exist_ok=True)
    normalized = []
    for cell, entry in zip(cells, report):
        cell = cell.resize((round(cell.width * scale), round(cell.height * scale)), Image.Resampling.LANCZOS)
        box = opaque_bounds(cell)
        alpha = np.asarray(cell.getchannel('A'))
        # Anchor the round body/feet, not the swaying tail's changing silhouette.
        yy, xx = np.where((alpha >= 128) &
                          (np.arange(cell.height)[:, None] >= box[3] - (box[3] - box[1]) * .38))
        center = float(xx.mean())
        offset = (round(256 - center), 464 - box[3])
        canvas = Image.new('RGBA', (512, 512))
        canvas.alpha_composite(cell, offset)
        final = opaque_bounds(canvas)
        if final[0] < 16 or final[1] < 16 or final[2] > 496 or final[3] > 496:
            raise ValueError(f'Packed cel does not fit: {final}')
        name = f'Pulunpa_row{entry["row"]}_frame{entry["column"]}.png'
        canvas.save(frames / name)
        atlas.alpha_composite(canvas, (entry['column'] * 512, entry['row'] * 512))
        entry.update(name=name, final_bounds=final, scale=scale, offset=offset)
        normalized.append(canvas)
    atlas.save(ROOT / 'pulunpa-hd-test-v1.png')
    previews = []
    for phase in (0, 1, 2, 1):
        contact = Image.new('RGB', (768, 280), '#424d59')
        draw = ImageDraw.Draw(contact)
        for row in range(3):
            image = normalized[row * 3 + phase].resize((256, 256), Image.Resampling.LANCZOS)
            contact.paste(image, (row * 256, 24), image)
            draw.text((row * 256 + 8, 6), f'View {row + 1}', fill='white')
        previews.append(contact)
    previews[0].save(ROOT / 'pulunpa-hd-test-v1-preview.gif', save_all=True,
                     append_images=previews[1:], duration=[160, 120, 160, 120], loop=0, disposal=2)
    contact = Image.new('RGB', atlas.size, '#424d59')
    contact.paste(atlas, (0, 0), atlas)
    contact.resize((768, 768), Image.Resampling.LANCZOS).save(ROOT / 'pulunpa-hd-test-v1-preview.jpg', quality=95)
    (ROOT / 'validation.json').write_text(json.dumps({
        'source_size': sheet.size, 'size': atlas.size, 'cell_size': 512, 'rows': 3, 'columns': 3,
        'transparent_background': True, 'artwork': 'built-in imagegen', 'runtime_modified': False,
        'source_sha256': hashlib.sha256(source.read_bytes()).hexdigest(), 'frames': report,
    }, indent=2), encoding='utf-8')
    print('Prepared nine cels, 1536x1536 atlas and animated preview')


if __name__ == '__main__':
    main()
