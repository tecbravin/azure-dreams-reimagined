"""Extract what the original shows in Koh's house for the general-store goods.

Sources (nothing here is drawn by hand):
  AzureDreams_3D_models/ad_model_building_0{1,2,3}_koh_house_*.3dm  RAM + VRAM captures of the three houses
  Azure Dreams.bin                                                 wallpaper texture sets (absolute disc sectors)
  azure-dreams-decomp-master                                       town_map_mod_yorozu_item, draw_lit_mesh,
                                                                   scene_load_variant_texture_set

Outputs (Assets/AzureDreams/Resources/Town/Home):
  Goods/koh_goods.json         texts, interaction boxes, sprite clips, meshes, replaced cells, wallpapers
  Goods/goods_NN_Name.png      animation frame strips (one cell per distinct frame)
  Goods/home_meshes_hN*.png    texture atlas of the 3D goods of house N (_wpK: with wallpaper K)
  Wallpaper/hN_wpK/page_P_clut_C.png   wall textures with the palettes of wallpaper K

Run from anywhere: python Tools/extract_koh_home_goods.py
"""
import json
import struct
import unicodedata
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT.parent
CAPTURES = ['01_koh_house_1', '02_koh_house_2', '03_koh_house_3']
HOME = PROJECT / 'Assets/AzureDreams/Resources/Town/Home'
GOODS = HOME / 'Goods'
WALLPAPER = HOME / 'Wallpaper'

# Wallpaper / house texture sets: scene_variant_texture_resource_N (RAM 0x80080BD4 + 8N), absolute disc LBA.
# Index 0 = no wallpaper, 1..3 = goods types 11..13. The original code never changes house 2's walls.
HOUSE_TEXTURE_SETS = {0: [8047, 8053, 8059, 8065], 2: [8077, 8083, 8089, 8095]}

PORTUGUESE = {
    1: 'Uma cama.\nGarante bons sonhos.',
    2: 'Uma cama com dossel.\nLinda e muito confortável.',
    3: 'Uma mesa de jantar baixa.',
    4: 'Bonsai. Deve dar muito trabalho.',
    5: 'Uma planta de folhagem.',
    6: 'Um belo tapete.\nTecido com magia.',
    7: 'Um tapete fofo.\nWeedy vai gostar deste.',
    8: 'Um tapete deslumbrante.\nCoisa deslumbrante combina com o meu gosto.',
    9: 'Uma pele de tigre.',
    10: 'Um veado empalhado.\nImportado da região de Chelbo.',
    11: 'Papel de parede cafona.\nTotalmente pop.',
    12: 'Papel de parede da moda.\nDe grife.',
    13: 'Papel de parede tranquilo.\nMinha mãe vai ficar feliz com ele.',
    14: 'Um quadro estranho. Pintado por\nToir, um gênio da arte mágica.',
    15: 'Uma pintura em pergaminho.',
    16: 'Ai, meu...',
    17: 'Uma escultura de uma Vênus.',
    18: 'Uma forma de vida mágica que\nprecisa de um quarto grande.',
    19: 'Uma televisão. Isto é uma TV?\nParece uma bola de cristal.',
    20: 'Uma geladeira.\nQue me refresque no verão também.',
    21: 'Máquina de lavar.',
    22: 'Um fogão de aura.',
    23: 'Uma luminária chique.\nAgora me sinto seguro à noite.',
    24: 'Um bom colete. Igualzinho\naos que eu estou usando.',
    25: 'Uma boa jaqueta. Mesmo modelo\nda que eu estou usando.',
    26: 'Uma boa calça. Igualzinha\nàs que eu estou usando.',
    27: 'Bons sapatos.\nChamam-se Air alguma coisa.\nComo se parecem com os meus.',
    28: 'Uma moto de aura.\nUm dia eu vou ter uma.',
    29: 'Um propulsor. Opcional para reforçar\na potência de uma moto de aura.',
    30: 'Um telefone.',
    31: 'Um troféu.',
}

# Animation record pointers: D_800D216C (table, plant, range, TV, fridge), town_item_layout_coordinates
# (light, washer) and D_800D21B4 (static goods). Order: idle (A0), on examine (A4), afterwards (A8).
SPRITES = {
    3: ('Table', [0x800fa72c, 0x800fa73c]),
    4: ('Bonsai', [0x800fa71c]),
    5: ('Plant', [0x800fa6c4, 0x800fa6d4]),
    9: ('Tiger_Fur', [0x800f8954]),
    10: ('Stuffed_D', [0x800f885c]),
    17: ('Sculpture', [0x800f8934]),
    18: ('Something', None),
    19: ('TV', [0x800fa5f4, 0x800fa604]),
    20: ('Fridge', [0x800f87e4, 0x800f87f4]),
    21: ('W_Machine', [0x800f880c, 0x800f881c, 0x800f8844]),
    22: ('Range', [0x800fa65c, 0x800fa66c]),
    23: ('Light', [0x800fb2e8, 0x800fb2f8, 0x800fb390]),
    30: ('Telephone', [0x800f8944]),
    31: ('Trophy', [0x800f8964]),
}
TRANSLUCENT = {19, 23}  # display flags |= 0xC in town_map_mod_yorozu_item


class Capture:
    def __init__(self, name):
        data = (ROOT / 'AzureDreams_3D_models' / f'ad_model_building_{name}.3dm').read_bytes()
        assert len(data) == 3 * 1024 * 1024
        self.ram = data[:2 * 1024 * 1024]
        self.vram = np.frombuffer(data[2 * 1024 * 1024:], dtype='<u2').reshape(512, 1024)

    def unpack(self, fmt, address):
        return struct.unpack_from(fmt, self.ram, address & 0x1fffff)

    def u32(self, address):
        return self.unpack('<I', address)[0]


def texels(vram, tpage, clut, u, v, w, h):
    depth = (tpage >> 7) & 3
    yy, xx = np.mgrid[v:v + h, u:u + w]
    yy &= 255
    xx &= 255
    words = vram[(((tpage >> 4) & 1) * 256 + yy) & 511, ((tpage & 15) * 64 + (xx >> (2 - depth))) & 1023]
    if depth < 2:
        index = (words >> ((xx & 3) * 4)) & 15 if depth == 0 else (words >> ((xx & 1) * 8)) & 255
        words = vram[(clut >> 6) & 511, ((clut & 63) * 16 + index) & 1023]
    return words


def rgba(words, translucent=False):
    image = np.zeros(words.shape + (4,), np.uint8)
    for channel, shift in enumerate((0, 5, 10)):
        colour = (words >> shift) & 31
        image[:, :, channel] = (colour << 3) | (colour >> 2)
    image[:, :, 3] = np.where(words == 0, 0, 255)
    if translucent:  # PS1 mode 0 (half back + half front) on texels with the STP bit
        image[:, :, 3] = np.where((words != 0) & (words & 0x8000 != 0), 128, image[:, :, 3])
    return image


# ---------------------------------------------------------------- sprites
def sequence(capture, address):
    """Animation records: u16 ticks (60 Hz), u16 kind (2 frame, 0 hold, 1 loop), u32 part chain."""
    frames, loop = [], False
    q = address
    for i in range(96):
        ticks, kind, pointer = capture.unpack('<HHI', q)
        if i == 0 or kind == 2:
            frames.append((ticks, pointer))
        if kind != 2 and i > 0:
            loop = kind == 1
            break
        if i == 0 and capture.unpack('<H', q + 10)[0] != 2:
            loop = capture.unpack('<H', q + 10)[0] == 1
            break
        q += 8
    return frames, loop


def parts(capture, pointer):
    """12-byte parts: flags (1 flip x, 2 flip y, 0x80 last), 0x2C, s8 x, s8 y, tpage, clut, u, v, w, h."""
    result = []
    q = pointer
    for _ in range(64):
        flags, code, x, y, tpage, clut, u, v, w, h = capture.unpack('<BBbbHHBBBB', q)
        assert code in (0x2c, 0x2e), (hex(pointer), hex(code))
        w, h = w or 256, h or 256
        left = -x - w if flags & 1 else x
        top = -y - h if flags & 2 else y
        result.append((flags, left, top, tpage, clut, u, v, w, h))
        if flags & 0x80:
            return result
        q += 12
    raise ValueError('Unterminated part chain ' + hex(pointer))


def render(capture, pointer, box, translucent):
    x0, y0, x1, y1 = box
    canvas = Image.new('RGBA', (x1 - x0, y1 - y0), (0, 0, 0, 0))
    for flags, left, top, tpage, clut, u, v, w, h in reversed(parts(capture, pointer)):
        part = Image.fromarray(rgba(texels(capture.vram, tpage, clut, u, v, w, h), translucent))
        if flags & 1:
            part = part.transpose(Image.FLIP_LEFT_RIGHT)
        if flags & 2:
            part = part.transpose(Image.FLIP_TOP_BOTTOM)
        canvas.alpha_composite(part, (left - x0, top - y0))
    return canvas


def something_clips(capture):
    """advance_actor_animation_pose: idle, then one of seven reactions picked at random (D_80089684)."""
    table = [capture.u32(0x80089684 + 4 * i) for i in range(9)]
    idle = sequence(capture, table[0])[0]
    tail = sequence(capture, 0x800F9D80)[0]
    clips = [(idle, False, 0)]
    for index in range(1, 8):
        frames = list(sequence(capture, table[index])[0])
        bob = 0
        if index == 3:  # hovers for 0xDC ticks with a 22-tick cosine bob
            hover = sequence(capture, table[8])[0]
            bob = sum(t for t, _ in frames)
            total = 0
            while total < 0xDC:
                for frame in hover:
                    frames.append(frame)
                    total += frame[0]
        elif index in (4, 5):
            frames += tail
        clips.append((frames, False, bob))
    return clips


def export_sprites(capture):
    result = {}
    for kind, (name, pointers) in SPRITES.items():
        if pointers is None:
            clips = something_clips(capture)
        else:
            clips = [(*sequence(capture, pointer), 0) for pointer in pointers]
        distinct = []
        for frames, _, _ in clips:
            for _, pointer in frames:
                if pointer not in distinct:
                    distinct.append(pointer)
        boxes = []
        for pointer in distinct:
            for _, left, top, _, _, _, _, w, h in parts(capture, pointer):
                boxes.append((left, top, left + w, top + h))
        box = (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))
        width, height = box[2] - box[0], box[3] - box[1]
        columns = min(len(distinct), max(1, 1024 // (width + 2)))
        rows = (len(distinct) + columns - 1) // columns
        strip = Image.new('RGBA', (columns * (width + 2), rows * (height + 2)), (0, 0, 0, 0))
        rects = []
        for i, pointer in enumerate(distinct):
            x, y = (i % columns) * (width + 2) + 1, (i // columns) * (height + 2) + 1
            strip.paste(render(capture, pointer, box, kind in TRANSLUCENT), (x, y))
            rects.append(dict(x=x, y=y))
        file = f'goods_{kind:02d}_{name}'
        save(strip, GOODS / f'{file}.png')
        result[kind] = dict(
            texture=file, width=width, height=height, originX=-box[0], originY=-box[1], frames=rects,
            clips=[dict(frames=[distinct.index(p) for _, p in frames], ticks=[max(1, t) for t, _ in frames],
                        loop=loop, bobStart=bob) for frames, loop, bob in clips])
    return result


# ---------------------------------------------------------------- meshes
def mesh_faces(capture, index):
    faces_table, vertices = capture.u32(0x80083340), capture.u32(0x80083344)
    q = capture.u32(faces_table + 4 * index)
    result = []
    for _ in range(256):
        corners = [capture.unpack('<3h', vertices + 8 * i) for i in capture.unpack('<4H', q)]
        u0, v0, clut = capture.unpack('<BBH', q + 8)
        u1, v1, tpage = capture.unpack('<BBH', q + 12)
        u2, v2, u3, v3 = capture.unpack('<4B', q + 0x12)
        result.append(dict(p=corners, uv=[(u0, v0), (u1, v1), (u2, v2), (u3, v3)], clut=clut, tpage=tpage))
        if capture.ram[(q + 0x16) & 0x1fffff] == 1 and capture.ram[(q + 0x17) & 0x1fffff] >= 128:
            return result
        q += 0x18
    raise ValueError(f'Unterminated mesh {index}')


def mesh_models(capture, rank):
    """Goods drawn as 3D meshes: (key, [(mesh index, offset x, offset y, height) in PS1 units])."""
    pairs = [capture.unpack('<2H', 0x80089660 + 4 * i) for i in range(4)]  # apply_item_..._actor_state
    models = []
    canopy = pairs[rank]
    models.append(('canopy', [(canopy[0], 0, 0, 0), (canopy[1], 64, 0, 0)]))
    if rank == 0:  # the plain bed is only written in the first house; later houses already have beds
        models.append(('bed', [(pairs[3][0], 0, 0, 0), (pairs[3][1], 64, 0, 0)]))
    carpets = [[capture.u32(0x800D214C + 8 * e + 4 * i) for i in range(2)] for e in range(2)]
    # case 5 falls into case 6: type 6 (Carpet 1) uses entry 1, type 7 (Carpet 2) entry 0.
    models.append(('carpet_1', [(m, 0, 0, 8) for m in carpets[1]]))
    models.append(('carpet_2', [(m, 0, 0, 8) for m in carpets[0]]))
    models.append(('carpet_3', [(1 + x + 4 * y, 64 * x, 64 * y, 0) for y in range(4) for x in range(4)]))
    models.append(('tiger_fur', [(capture.u32(0x800D215C + 4 * i), 0, 0, 8) for i in range(4)]))
    wall = [[capture.u32(0x800D2134 + 8 * e + 4 * i) for i in range(2)] for e in range(3)]
    models.append(('painting', [(wall[0][0], 0, 0, 0)]))
    models.append(('painting_alt', [(wall[0][1], 0, 0, 0)]))
    models.append(('scrolls', [(wall[1][0], 0, 0, 0)]))
    models.append(('poster', [(wall[2][0], 0, 0, 0)]))
    return models


def export_meshes(capture, rank):
    models = [(key, [(f, dx, dy, lift) for m, dx, dy, lift in pieces for f in
                     (dict(face, offset=(dx, dy, lift)) for face in mesh_faces(capture, m))])
              for key, pieces in mesh_models(capture, rank)]
    crops = {}
    for key, pieces in models:
        for face, *_ in pieces:
            us, vs = [u for u, _ in face['uv']], [v for _, v in face['uv']]
            face['crop'] = (face['tpage'], face['clut'], min(us), min(vs),
                            max(us) - min(us) + 1, max(vs) - min(vs) + 1)
            crops[face['crop']] = None
    atlas_width, x, y, shelf = 1024, 0, 0, 0
    for crop in sorted(crops, key=lambda c: (-c[5], -c[4], c)):
        w, h = crop[4] + 2, crop[5] + 2
        if x + w > atlas_width:
            x, y, shelf = 0, y + shelf, 0
        crops[crop] = (x + 1, y + 1)
        x, shelf = x + w, max(shelf, h)
    atlas_height = 1
    while atlas_height < y + shelf:
        atlas_height *= 2
    # The canopy and the plain bed carry the wall behind them, so they follow the wallpaper too.
    variants = {0: capture.vram}
    if rank in HOUSE_TEXTURE_SETS:
        with (ROOT / 'Azure Dreams.bin').open('rb') as disc:
            for wallpaper in (1, 2, 3):
                variants[wallpaper] = capture.vram.copy()
                apply_texture_set(variants[wallpaper], disc, HOUSE_TEXTURE_SETS[rank][wallpaper])
    for wallpaper, vram in variants.items():
        atlas = np.zeros((atlas_height, atlas_width, 4), np.uint8)
        for crop, (cx, cy) in crops.items():
            tpage, clut, u, v, w, h = crop
            image = rgba(texels(vram, tpage, clut, u, v, w, h))
            atlas[cy - 1:cy + h + 1, cx - 1:cx + w + 1] = np.pad(image, ((1, 1), (1, 1), (0, 0)), mode='edge')
        suffix = f'_wp{wallpaper}' if wallpaper else ''
        save(Image.fromarray(atlas), GOODS / f'home_meshes_h{rank + 1}{suffix}.png')
    result = []
    for key, pieces in models:
        vertices, uvs = [], []
        for face, *_ in pieces:
            dx, dy, lift = face['offset']
            cx, cy = crops[face['crop']]
            _, _, u0, v0, _, _ = face['crop']
            for (px, py, pz), (u, v) in zip(face['p'], face['uv']):
                # x/z = the two ground axes, y = height (PS1 z grows downwards); 64 units = one cell.
                vertices += [(px + dx) / 64, (lift - pz) / 64, (py + dy) / 64]
                uvs += [(cx + u - u0 + 0.5) / atlas_width, 1 - (cy + v - v0 + 0.5) / atlas_height]
        result.append(dict(rank=rank, key=key, vertices=vertices, uv=uvs))
    return result


# ---------------------------------------------------------------- cells replaced in the captured rooms
def replaced_cells(rank, layout):
    obj = PROJECT / 'Assets/AzureDreams/Models/Town/CapturedScenes' / f'ad_model_building_{CAPTURES[rank]}' / 'catalog.obj'
    groups, count, group = {}, 0, None
    for line in obj.read_text().splitlines():
        if line.startswith('v '):
            count += 1
        elif line.startswith('g '):
            group = line[2:].strip()
        elif line.startswith('f '):
            groups.setdefault(group, set()).update(int(t.split('/')[0]) - 1 for t in line.split()[1:])
    geometry = json.loads((HOME.parent / 'Interiors' / f'Interior_{CAPTURES[rank]}' / 'geometry.json').read_text())
    assert len(geometry['vertices']) == count, 'geometry.json no longer matches the captured OBJ'
    wanted = {}
    for cell in layout:
        if cell['rank'] != rank:
            continue
        x, y = cell['x'] + 8, cell['y'] + 8
        if cell['category'] == 0:
            wanted[(0, cell['order'])] = [(x, y), (x + 1, y)]
        elif cell['category'] == 4:
            wanted[(4, cell['order'])] = [(x + i, y + j) for j in range(4) for i in range(4)]
    result = []
    for (category, order), cells in sorted(wanted.items()):
        vertices = sorted(set().union(*(groups.get(f'cell_{x}_{y}', set()) for x, y in cells)))
        result.append(dict(rank=rank, category=category, order=order, vertices=vertices))
    return result


# ---------------------------------------------------------------- wallpaper
def decompress(source, position, size):
    """decompress_lz (SLUS)."""
    out = bytearray()
    flags, left = 0, 1

    def bit():
        nonlocal flags, left, position
        left -= 1
        if left == 0:
            flags, left = source[position], 8
            position += 1
        value = flags & 1
        flags >>= 1
        return value

    while len(out) < size:
        if bit() == 0:
            out.append(source[position])
            position += 1
            continue
        if bit() == 0:
            offset = source[position] << 8 | source[position + 1]
            if offset == 0:
                break
            length = offset & 15
            position += 2
            if length:
                length += 2
            else:
                length = source[position] + 1
                position += 1
            offset >>= 4
        else:
            length = bit() << 1
            length += 2 + bit()
            offset = source[position] or 256
            position += 1
        for _ in range(length):
            out.append(out[-offset])
    return bytes(out).ljust(size, b'\0')


def apply_texture_set(vram, disc, sector):
    """run_image_load_commands: only the VRAM upload commands these sets use."""
    data = bytearray()
    for i in range(6):
        disc.seek((sector + i) * 2352 + 24)
        data += disc.read(2048)
    entry = 0
    while True:
        command, size, offset = struct.unpack_from('<HHI', data, entry)
        x, y, w, h = struct.unpack_from('<4H', data, entry + 8)
        if not 1 <= command <= 9:
            return
        if command == 1:
            raw = decompress(data, offset, w * h * 2)
            vram[y:y + h, x:x + w] = np.frombuffer(raw, '<u2').reshape(h, w)
        elif command == 6:
            slot, count = (x - 0x7000) >> 6, y * 16
            colours = np.frombuffer(bytes(data[offset:offset + count * 2]), '<u2').copy()
            colours[1:] |= 0x8000
            if not w & 1:
                left = ((slot & 0x40) << 1) + ((x & 0x3f) << 4)
                vram[(slot & 0x3f) + 0x1c0, left:left + count] = colours
        else:
            raise ValueError(f'Unhandled image command {command}')
        if size == 0:
            return
        entry += size


def export_wallpapers():
    result = []
    with (ROOT / 'Azure Dreams.bin').open('rb') as disc:
        for rank, sectors in HOUSE_TEXTURE_SETS.items():
            capture = Capture(CAPTURES[rank])
            source = PROJECT / 'Assets/AzureDreams/Textures/Town/CapturedScenes' / f'ad_model_building_{CAPTURES[rank]}' / 'textures'
            names = sorted(p.stem for p in source.glob('page_*.png') if not p.stem.endswith('_stp'))
            plain = capture.vram.copy()
            apply_texture_set(plain, disc, sectors[0])
            for wallpaper in (1, 2, 3):
                vram = capture.vram.copy()
                apply_texture_set(vram, disc, sectors[wallpaper])
                changed = []
                for name in names:
                    _, page, _, clut = name.split('_')
                    page, clut = int(page), int(clut)
                    entries = 16 << (4 * ((page >> 7) & 3))
                    row, left = clut >> 6, (clut & 63) * 16
                    if np.array_equal(plain[row, left:left + entries], vram[row, left:left + entries]):
                        continue
                    image = Image.fromarray(rgba(texels(vram, page, clut, 0, 0, 256, 256)))
                    save(image, WALLPAPER / f'h{rank + 1}_wp{wallpaper}' / f'{name}.png', source / f'{name}.png.meta')
                    changed.append(name)
                result.append(dict(rank=rank, wallpaper=wallpaper, textures=changed))
    return result


# ---------------------------------------------------------------- files
def folder_meta(path):
    meta = path.with_name(path.name + '.meta')
    if not meta.exists():
        meta.write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n'
                        '  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def save(image, path, template=None):
    """PNG plus its importer: a copy of `template`, or point-filtered, uncompressed and non-rescaled."""
    for parent in (WALLPAPER, path.parent):
        parent.mkdir(parents=True, exist_ok=True)
        folder_meta(parent)
    image.save(path)
    meta = path.with_name(path.name + '.meta')
    guid = uuid.uuid4().hex
    if meta.exists():
        for line in meta.read_text().splitlines():
            if line.startswith('guid: '):
                guid = line[6:].strip()
    if template:
        lines = [f'guid: {guid}' if line.startswith('guid: ') else line
                 for line in template.read_text().splitlines()]
        meta.write_text('\n'.join(lines) + '\n')
        return
    meta.write_text(
        f'fileFormatVersion: 2\nguid: {guid}\nTextureImporter:\n  serializedVersion: 13\n'
        '  mipmaps:\n    enableMipMap: 0\n    sRGBTexture: 1\n  isReadable: 0\n  maxTextureSize: 2048\n'
        '  textureSettings:\n    serializedVersion: 2\n    filterMode: 0\n    aniso: 1\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n'
        '  nPOTScale: 0\n  alphaUsage: 1\n  alphaIsTransparency: 1\n  textureType: 0\n  textureShape: 1\n'
        '  platformSettings:\n  - serializedVersion: 4\n    buildTarget: DefaultTexturePlatform\n'
        '    maxTextureSize: 2048\n    textureFormat: -1\n    textureCompression: 0\n    overridden: 0\n'
        '  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def text(capture, address):
    start = address & 0x1fffff
    raw = capture.ram[start:capture.ram.index(0, start)].decode('shift_jis')
    return '\n'.join(' '.join(line.split()) for line in unicodedata.normalize('NFKC', raw).split('\n'))


def main():
    capture = Capture(CAPTURES[0])
    layout_path = GOODS / 'goods_layout.json'
    layout = json.loads(layout_path.read_text(encoding='utf-8'))
    sprites = export_sprites(capture)
    records = capture.u32(0x80073600)  # goods records, indexed by object type (+4 name, +8 description)
    items = []
    for kind in range(1, 32):
        box_index = capture.unpack('<b', 0x800D2238 + kind)[0]  # -1: the original has nothing to examine
        box = [v / 65536 / 64 for v in capture.unpack('<6i', 0x800D225C + 24 * box_index)] if box_index >= 0 else []
        item = dict(type=kind, name=text(capture, capture.u32(records + kind * 20 + 4)),
                    en=text(capture, capture.u32(records + kind * 20 + 8)), pt=PORTUGUESE[kind], box=box)
        if kind in sprites:
            item['sprite'] = sprites[kind]
        items.append(item)
    meshes, cells = [], []
    for rank, name in enumerate(CAPTURES):
        meshes += export_meshes(Capture(name), rank)
        cells += replaced_cells(rank, layout['cells'])
    data = dict(items=items, meshes=meshes, cells=cells, wallpapers=export_wallpapers())
    out = GOODS / 'koh_goods.json'
    out.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
    meta = out.with_name(out.name + '.meta')
    if not meta.exists():
        meta.write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nTextScriptImporter:\n  externalObjects: {{}}\n')
    # Keep the older layout file's sprite origins in step with the new strips.
    for item in layout['items']:
        if item['type'] in sprites:
            item['originX'], item['originY'] = sprites[item['type']]['originX'], sprites[item['type']]['originY']
    layout_path.write_text(json.dumps(layout, ensure_ascii=False, indent=1), encoding='utf-8')
    print('sprites', len(sprites), 'meshes', len(meshes), 'cells', len(cells))
    for entry in data['wallpapers']:
        print('wallpaper house', entry['rank'] + 1, entry['wallpaper'], entry['textures'])


if __name__ == '__main__':
    main()
