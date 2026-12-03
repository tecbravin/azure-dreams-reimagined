"""Pack Koh's generated 9x8 idle/walk and 8x8 run pages into a 17x8 atlas."""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image


def read_page(path, columns):
    image = Image.open(path).convert('RGBA')
    alpha = image.getchannel('A')
    bands, start = [], None
    for y in range(image.height):
        active = sum(alpha.crop((0, y, image.width, y+1)).histogram()[128:]) > columns*4
        if active and start is None:
            start = y
        if not active and start is not None:
            if y-start > 12:
                bands.append((start, y))
            start = None
    if start is not None:
        bands.append((start, image.height))
    if len(bands) != 8:
        raise ValueError(f'{path}: expected 8 visible row bands, found {bands}')
    cuts = [0] + [(bands[r-1][1]+bands[r][0])//2 for r in range(1, 8)] + [image.height]
    rows = []
    for row in range(8):
        row_alpha = alpha.crop((0, cuts[row], image.width, cuts[row+1]))
        xbands, begin = [], None
        for x in range(image.width):
            active = sum(row_alpha.crop((x, 0, x+1, row_alpha.height)).histogram()[128:]) > 3
            if active and begin is None:
                begin = x
            if not active and begin is not None:
                if x-begin > 10:
                    xbands.append((begin, x))
                begin = None
        if begin is not None:
            xbands.append((begin, image.width))
        if len(xbands) != columns:
            raise ValueError(f'{path}: row {row} expected {columns} character bands, found {xbands}')
        xcuts = [0] + [(xbands[c-1][1]+xbands[c][0])//2 for c in range(1, columns)] + [image.width]
        tiles = []
        for col in range(columns):
            def local_cut(cut):
                if cut in (0, image.height):
                    return cut
                candidates = range(max(1, cut-6), min(image.height, cut+7))
                return min(candidates, key=lambda y: (
                    sum(alpha.crop((xcuts[col], y, xcuts[col+1], y+1)).histogram()[128:]), abs(y-cut)))
            rect = (xcuts[col], local_cut(cuts[row]), xcuts[col+1], local_cut(cuts[row+1]))
            tile = image.crop(rect)
            mask = tile.getchannel('A').point(lambda a: 255 if a >= 128 else 0)
            bounds = mask.getbbox()
            if not bounds:
                raise ValueError(f'Empty cell {path}:{row},{col}')
            head = mask.crop((0, bounds[1], tile.width, bounds[1]+max(12, (bounds[3]-bounds[1])//4))).getbbox()
            tiles.append((tile, bounds, (head[0]+head[2])/2, rect))
        rows.append(tiles)
    return rows, {'size': image.size, 'row_boundaries': cuts, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path)
    args = parser.parse_args()
    walk, walk_info = read_page(args.folder/'walk-source.png', 9)
    run, run_info = read_page(args.folder/'run-source.png', 8)
    cell, baseline = 192, 176
    atlas = Image.new('RGBA', (17*cell, 8*cell))
    records, packed_rows, warnings = [], [], []
    directions = ['south', 'southwest', 'west', 'northwest', 'north', 'northeast', 'east', 'southeast']
    for row in range(8):
        tiles = walk[row]+run[row]
        # One baseline per source row keeps the authored vertical gait/airborne motion.
        bottoms = [max(t[1][3]+t[3][1] for t in walk[row])]*9 + [max(t[1][3]+t[3][1] for t in run[row])]*8
        packed = []
        for col, ((tile, bounds, head_x, rect), bottom) in enumerate(zip(tiles, bottoms)):
            offset = (round(cell/2-head_x), baseline-(bottom-rect[1]))
            target = Image.new('RGBA', (cell, cell))
            target.alpha_composite(tile, offset)
            target_bounds = target.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
            source = walk_info if col < 9 else run_info
            source_image = source['size']
            # A toe ending just before an empty separator is complete, even when
            # its bounding box ends at the crop. Only flag the outer image edge.
            if ((bounds[0] == 0 and rect[0] == 0) or
                (bounds[1] == 0 and rect[1] == 0) or
                (bounds[2] == tile.width and rect[2] == source_image[0]) or
                (bounds[3] == tile.height and rect[3] == source_image[1])):
                warnings.append({'row': row, 'column': col, 'reason': 'Source opaque silhouette touches crop boundary; inspect original image for clipped detail.'})
            if not target_bounds or target_bounds[0] == 0 or target_bounds[1] == 0 or target_bounds[2] == cell or target_bounds[3] == cell:
                raise ValueError(f'Packing clipped cell {row},{col}')
            atlas.alpha_composite(target, (col*cell, row*cell))
            packed.append(target)
            records.append({'direction': directions[row], 'row': row, 'column': col,
                            'action': 'idle' if col == 0 else 'walk' if col < 9 else 'run',
                            'frame': 0 if col == 0 else col-1 if col < 9 else col-9,
                            'source_rect_top_left': rect, 'offset_in_cell': offset,
                            'rect_top_left': [col*cell, row*cell, cell, cell], 'alpha_bounds': target_bounds})
        packed_rows.append(packed)
    atlas.save(args.folder/'Koh-v12-full-8directions.png')
    for action, start, duration in [('walk', 1, 150), ('run', 9, 100)]:
        frames = []
        for phase in range(8):
            preview = Image.new('RGBA', (cell*4, cell*2), '#293641')
            for row in range(8):
                preview.alpha_composite(packed_rows[row][start+phase], ((row%4)*cell, (row//4)*cell))
            frames.append(preview.convert('RGB'))
        frames[0].save(args.folder/(action+'-preview.gif'), save_all=True, append_images=frames[1:], duration=duration, loop=0)
    report = {'size': atlas.size, 'grid': [17, 8], 'cellSize': cell, 'pixelsPerUnit': 160,
              'pivot': [0.5, (cell-baseline)/cell], 'directions': directions,
              'occupied_cells': len(records), 'transparent_pixels': atlas.getchannel('A').histogram()[0],
              'sources': {'walk': walk_info, 'run': run_info}, 'warnings': warnings, 'frames': records,
              'notes': 'No resizing/redrawing; per-frame head-X anchors and shared per-direction/action baselines. Playback gait/anatomy still needs visual review. Eight-direction atlas is not the current five-row runtime format.'}
    (args.folder/'atlas-and-validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps({k: v for k, v in report.items() if k not in ('frames', 'sources')}))


if __name__ == '__main__':
    main()
