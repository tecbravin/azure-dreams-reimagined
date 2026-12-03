"""Measure experimental 8x8 Koh sheet alignment and export an animation preview."""
import argparse
import json
from pathlib import Path
from PIL import Image, ImageChops


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('image', type=Path)
    args = parser.parse_args()
    sheet = Image.open(args.image).convert('RGBA')
    width, height = sheet.size
    rows = []
    frames = []
    for row in range(8):
        measurements = []
        tiles = []
        for col in range(8):
            tile = sheet.crop((col*width//8, row*height//8,
                               (col+1)*width//8, (row+1)*height//8))
            mask = tile.getchannel('A').point(lambda a: 255 if a >= 128 else 0)
            box = mask.getbbox()
            tiles.append(tile)
            measurements.append({'column': col, 'bounds': box,
                                 'height': box[3]-box[1] if box else 0,
                                 'center_x': (box[0]+box[2])/2 if box else None,
                                 'bottom': box[3] if box else None})
        valid = [m for m in measurements if m['bounds']]
        rows.append({'row': row, 'frames': measurements,
                     'height_range': [min(m['height'] for m in valid), max(m['height'] for m in valid)] if valid else [],
                     'bottom_range': [min(m['bottom'] for m in valid), max(m['bottom'] for m in valid)] if valid else [],
                     'exact_duplicate_neighbors': [c for c in range(8) if ImageChops.difference(tiles[c], tiles[(c+1)%8]).getbbox() is None]})
    # All directions animate simultaneously; preserve the source pixels and grid.
    for col in range(8):
        preview = Image.new('RGBA', (width//8*4, height//8*2), '#293641')
        for row in range(8):
            tile = sheet.crop((col*width//8, row*height//8, (col+1)*width//8, (row+1)*height//8))
            preview.alpha_composite(tile, ((row%4)*(width//8), (row//4)*(height//8)))
        frames.append(preview.convert('RGB'))
    frames[0].save(args.image.with_name('walk-preview.gif'), save_all=True,
                   append_images=frames[1:], duration=120, loop=0)
    report = {'size': sheet.size, 'grid': [8, 8],
              'transparent_pixels': sheet.getchannel('A').histogram()[0],
              'notes': 'Silhouette bounds include hair and swinging limbs; metrics do not prove anatomical or animation consistency.',
              'rows': rows}
    args.image.with_name('consistency-report.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps({'size': sheet.size, 'rows': [{k:v for k,v in r.items() if k != 'frames'} for r in rows]}))


if __name__ == '__main__':
    main()
