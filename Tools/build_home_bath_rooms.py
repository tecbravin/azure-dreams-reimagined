#!/usr/bin/env python3
"""Export the three retail bath rooms of Koh's house for TowerGameController.HomeBath.

Sources (original data only):
  TOWN.BIN                    VRAM banks + grid patches' type tables
  town_layout_bank.bytes      grid patch of each geometry type
  TownGeometry/*.bytes        face lists, vertices and normals (types 37/35/33)

Rules follow town/map/shaded_tile_rendering_g00594.c and
town/map/build_map_variant_entry_list.c. Output per house level N=0..2:
  Resources/Town/Retail/Bath/bath_room_N.json    grid, tile face chains, atlas UVs
  Resources/Town/Retail/Bath/bath_atlas_N.bytes  PNG, premultiplied alpha:
        opaque (c,1)  transparent (0,0)  additive (c,0)  average (c/2,1/2)
The face chains are exported whole; the culling walk runs at runtime.

Usage: python3 Tools/build_home_bath_rooms.py   (from the Unity project folder)
"""
import importlib.util
import io
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image

UNITY = Path(__file__).resolve().parents[1]
ROOT = UNITY.parent
RETAIL = UNITY / 'Assets/AzureDreams/Resources/Town/Retail'
GEOMETRY = ROOT / 'extracted_assets/reimagined_pipeline/TownGeometry'
OUT = RETAIL / 'Bath'
TOWN_BASE = 0x8007D760

# level -> geometry type of retail rooms 63/57/56 (room table 0x800D2FB4)
LEVELS = (37, 35, 33)
# type -> per-type VRAM bank (D_800D1A0C pair): file offset, sectors
TYPE_BANK = {37: (0x6FC000, 3), 35: (0x701800, 7), 33: (0x718800, 3)}
# banks loaded for every town map, in load order (build_map_variant_entry_list.c)
COMMON_BANKS = ((0x234000, 10), (0x87C000, 57), (0x898800, 22))

BACKGROUND_PAGE, BACKGROUND_CLUT = 0x2D, 0x75C1  # empty-cell quads


def load_lz():
    path = ROOT / 'extracted_assets/verified_decode/verify_container_reports.py'
    spec = importlib.util.spec_from_file_location('container_reports', path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.decode_lz


def build_vram(town, geometry_type, decode_lz):
    vram = np.zeros((512, 1024), np.uint16)

    def upload(x, y, w, h, data):
        if x < 0 or y < 0 or x + w > 1024 or y + h > 512 or len(data) < w * h * 2:
            raise ValueError('VRAM upload out of range %r' % ((x, y, w, h, len(data)),))
        vram[y:y + h, x:x + w] = np.frombuffer(bytes(data[:w * h * 2]), '<u2').reshape(h, w)

    for offset, sectors in COMMON_BANKS + (TYPE_BANK[geometry_type],):
        raw = town[offset:offset + sectors * 2048]
        pos = 0
        while True:
            cmd, size, data_offset, x, y, w, h = struct.unpack_from('<HHI4h', raw, pos)
            if cmd < 1 or cmd > 9:
                break
            data = raw[data_offset:]
            if cmd in (1, 5):
                if cmd == 1:
                    data, _ = decode_lz(data)
                upload(x, y, w, h, data)
            elif cmd in (2, 6, 7, 8):
                flags = w
                if cmd in (7, 8):  # set the semi-transparency bit while uploading
                    data = bytearray(data)
                    for i in range(1, y * 16):
                        if cmd == 7 or i % 16:
                            colour = struct.unpack_from('<H', data, i * 2)[0]
                            struct.pack_into('<H', data, i * 2, colour | 0x8000)
                if cmd in (6, 8):
                    flags |= 2
                if cmd == 7:
                    flags |= 4
                if not flags & 1:
                    slot = (x - 0x7000) >> 6
                    upload(((slot & 0x40) << 1) + ((x & 63) << 4), (slot & 63) + 0x1C0, y * 16, 1, data)
            if size == 0:
                break
            pos += size
    return vram


def decode_texels(vram, page, clut, semi, u0, v0, u1, v1):
    """Premultiplied RGBA of the page rectangle [u0,u1] x [v0,v1] (inclusive)."""
    depth = (page >> 7) & 3
    page_x = (page & 15) * 64
    page_y = ((page >> 4) & 1) * 256
    blend = (page >> 5) & 3
    u, v = np.meshgrid(np.arange(u0, u1 + 1), np.arange(v0, v1 + 1))
    if depth == 0:
        index = (vram[page_y + v, page_x + u // 4] >> ((u & 3) * 4)) & 15
    elif depth == 1:
        index = (vram[page_y + v, (page_x + u // 2) & 1023] >> ((u & 1) * 8)) & 255
    else:
        raise ValueError('direct-colour page %#x is not used by these rooms' % page)
    colour = vram[clut >> 6, (clut & 63) * 16 + index]
    rgba = np.zeros(colour.shape + (4,), np.uint8)
    rgb = np.stack([colour & 31, (colour >> 5) & 31, (colour >> 10) & 31], -1).astype(np.int32) * 8
    rgba[..., :3] = rgb
    rgba[..., 3] = 255
    if semi:
        stp = (colour & 0x8000) != 0
        if blend == 1:      # B + F
            rgba[..., 3][stp] = 0
        elif blend == 0:    # (B + F) / 2
            rgba[..., :3][stp] = rgb[stp] // 2
            rgba[..., 3][stp] = 128
        else:
            raise ValueError('blend mode %d is not used by these rooms' % blend)
    rgba[colour == 0] = 0
    return rgba


def face_light(normal):
    """Area 12 NCCS result relative to the neutral texture colour 0x80."""
    i0 = (-0x800 * normal[0] + 0x800 * normal[1] - 0x800 * normal[2]) / 4096
    c = 0xA00 + (0x200 * max(0, i0) - 0x100 * max(0, -i0)) / 4096
    return min(255, 128 * c / 4096) / 128


def grid_patch(town, layout, geometry_type):
    pointer = struct.unpack_from('<I', town, 0x800D1868 + geometry_type * 4 - TOWN_BASE)[0]
    offset = pointer - 0x8011AC98
    width, height, origin_x, origin_y = struct.unpack_from('<4H', layout, offset)
    cells = struct.unpack_from('<%dH' % (width * height), layout, offset + 8)
    return width, height, origin_x, origin_y, cells


def read_chain(data, start, face_table, normals):
    """Record count covering every position the culling walk can reach in one tile list."""
    reachable, pending = set(), [0]
    while pending:
        index = pending.pop()
        position = start + index * 24
        if index in reachable or position + 24 > face_table:
            continue
        if index > 400:
            raise ValueError('unterminated face chain at %#x' % start)
        reachable.add(index)
        uv1 = struct.unpack_from('<I', data, position + 12)[0]
        normal_index = struct.unpack_from('<H', data, position + 16)[0]
        attribute = struct.unpack_from('<I', data, position + 20)[0]
        control, negative = (attribute >> 16) & 255, (attribute >> 31) != 0
        if not uv1:
            if control != 1 or not negative:
                pending.append(index + 1)
            continue
        # front facing
        if control & 15 == 1:
            if not negative:
                pending.append(index + (control >> 4) + 1)
        else:
            pending.append(index + 1)
        # back facing (the walk also reads the sign of the normal's z)
        if normals[normal_index][2] < 0:
            if control != 1 or not negative:
                pending.append(index + 1)
        elif ((control & 0xF0) or not negative) and control & 15:
            pending.append(index + (control & 15))
    return max(reachable) + 1 if reachable else 0


def export(level, geometry_type, town, layout, decode_lz):
    metadata = json.loads((GEOMETRY / ('town_geometry_type_%d_metadata.json' % geometry_type)).read_text())
    data = (GEOMETRY / ('town_geometry_type_%d.bytes' % geometry_type)).read_bytes()
    regions = metadata['region_offsets']
    starts = struct.unpack_from('<%dI' % metadata['list_count'], data, regions['face_list_pointers'])
    vertices = [struct.unpack_from('<3h', data, regions['vertices'] + n * 8)
                for n in range(metadata['vertex_records'])]
    normals = [struct.unpack_from('<3h', data, regions['normals'] + n * 8)
               for n in range(metadata['normal_record_capacity'])
               if regions['normals'] + n * 8 + 6 <= len(data)]
    width, height, origin_x, origin_y, cells = grid_patch(town, layout, geometry_type)
    vram = build_vram(town, geometry_type, decode_lz)

    slots, tiles, records = {}, [], []
    cell_slots = []
    for cell in cells:
        tile = cell & 0x3FFF
        if not tile:
            cell_slots.append(-1)
            continue
        if tile not in slots:
            start = starts[tile]
            count = read_chain(data, start, regions['face_list_pointers'], normals)
            slots[tile] = len(tiles)
            tiles.append((len(records), count))
            for i in range(count):
                p = start + i * 24
                ids = struct.unpack_from('<4H', data, p)
                uv0, uv1, nw, attribute = struct.unpack_from('<4I', data, p + 8)
                record = {'has': 1 if uv1 else 0, 'ctl': (attribute >> 16) & 255,
                          'flags': attribute >> 24, 'nz': 0, 'light': 0, 'key': None,
                          'v': [0] * 12, 'uv': [0] * 8}
                if uv1:
                    normal = normals[nw & 0xFFFF]
                    record['v'] = [c for v in ids for c in vertices[v]]
                    record['uv'] = [uv0 & 255, (uv0 >> 8) & 255, uv1 & 255, (uv1 >> 8) & 255,
                                    (nw >> 16) & 255, nw >> 24, attribute & 255, (attribute >> 8) & 255]
                    record['nz'] = normal[2]
                    record['light'] = round(face_light(normal) * 4096)
                    record['key'] = (uv1 >> 16, uv0 >> 16, (attribute >> 24) & 1)
                elif nw & 0xFFFF < len(normals):
                    record['nz'] = normals[nw & 0xFFFF][2]
                records.append(record)
        cell_slots.append(slots[tile])

    # one crop per (page, CLUT, semi) covering the UVs that use it
    boxes = {}
    for record in records:
        if record['key'] is None:
            continue
        us, vs = record['uv'][0::2], record['uv'][1::2]
        box = boxes.get(record['key'], (255, 255, 0, 0))
        boxes[record['key']] = (min(box[0], *us), min(box[1], *vs), max(box[2], *us), max(box[3], *vs))

    crops = {key: decode_texels(vram, key[0], key[1], key[2], *box) for key, box in boxes.items()}
    background = decode_texels(vram, BACKGROUND_PAGE, BACKGROUND_CLUT, 1, 0, 0, 63, 63)
    crops['background'] = np.tile(background, (2, 2, 1))  # 64x64 texture window, repeated
    crops['black'] = np.array([[[0, 0, 0, 255]] * 4] * 4, np.uint8)

    atlas_width = 1024
    placed, x, y, shelf = {}, 0, 0, 0
    for key in sorted(crops, key=lambda k: (-crops[k].shape[0], -crops[k].shape[1], str(k))):
        h, w = crops[key].shape[:2]
        if x + w + 2 > atlas_width:
            x, y, shelf = 0, y + shelf, 0
        placed[key] = (x + 1, y + 1)
        x += w + 2
        shelf = max(shelf, h + 2)
    atlas_height = 1
    while atlas_height < y + shelf:
        atlas_height *= 2
    atlas = np.zeros((atlas_height, atlas_width, 4), np.uint8)
    for key, (px, py) in placed.items():
        padded = np.pad(crops[key], ((1, 1), (1, 1), (0, 0)), mode='edge')
        atlas[py - 1:py - 1 + padded.shape[0], px - 1:px - 1 + padded.shape[1]] = padded

    faces = []
    for record in records:
        uv = [0] * 8
        if record['key'] is not None:
            px, py = placed[record['key']]
            u0, v0 = boxes[record['key']][:2]
            for i in range(4):
                uv[i * 2] = px + record['uv'][i * 2] - u0
                uv[i * 2 + 1] = py + record['uv'][i * 2 + 1] - v0
        faces += record['v'] + uv + [record['nz'], record['light'], record['has'], record['ctl'], record['flags']]

    document = {
        'geometryType': geometry_type, 'width': width, 'height': height,
        'originX': origin_x, 'originY': origin_y,
        'cells': cell_slots,
        'tileFirst': [t[0] for t in tiles], 'tileCount': [t[1] for t in tiles],
        'faceStride': 25, 'faces': faces,
        'atlasWidth': atlas_width, 'atlasHeight': atlas_height,
        'backgroundX': placed['background'][0], 'backgroundY': placed['background'][1],
        'blackX': placed['black'][0] + 1, 'blackY': placed['black'][1] + 1,
        'backgroundLight': round(face_light((0, 0, -4096)) / 2 * 4096),
    }
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / ('bath_room_%d.json' % level)).write_text(json.dumps(document, separators=(',', ':')) + '\n')
    png = io.BytesIO()
    Image.fromarray(atlas, 'RGBA').save(png, 'PNG', optimize=True)
    (OUT / ('bath_atlas_%d.bytes' % level)).write_bytes(png.getvalue())
    print('level', level + 1, 'type', geometry_type, 'grid', width, height, 'tiles', len(tiles),
          'records', len(records), 'atlas', atlas_width, atlas_height, len(png.getvalue()))


def main():
    town = (ROOT / 'TOWN/TOWN.BIN').read_bytes()
    layout = (RETAIL / 'town_layout_bank.bytes').read_bytes()
    decode_lz = load_lz()
    for level, geometry_type in enumerate(LEVELS):
        export(level, geometry_type, town, layout, decode_lz)


if __name__ == '__main__':
    main()
