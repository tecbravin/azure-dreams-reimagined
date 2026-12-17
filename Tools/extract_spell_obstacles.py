"""Extract the retail obstacle sprites: DeaRock's hot rock, DeRock's iceberg, DeoRock's tornado and Volcano's rock.

Factories in the decomp, src/dungeon/actor/position:
  create_actor_at_tile           DeaRock  (module DUNGEON.BIN 0x18B2800)  animation 0x800E2178, scale 1.5
  create_actor_sprite_at_tile    DeRock   (0x18B8800)                     single part 0x800E221C, scale 1.25
  create_actor_graphics_at_tile  DeoRock  (0x18BE800)  animation 0x800DEF08, CLUT 0x7E02, scale 1.5 x 2, additive
  create_actor_with_tile_flags   Volcano               animation 0x800DEEC0, CLUT 0x7E40, scale 1
Animation entry: u16 ticks, u16 type (2 frame, 1 loop, 0 end), u32 part. Part, 12 bytes: flags (1 = mirrored),
GPU command, s8 x, s8 y, u16 tpage, u16 clut, u, v, w, h. The pixels live in the dungeon's shared VRAM uploads.

Writes Resources/Tower/Retail/Obstacles/<name>.png (one row of cels, transparent) and obstacles.json.
Usage: python Tools/extract_spell_obstacles.py [--check]
"""
import hashlib
import importlib.util
import json
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("tower", PROJECT / "Tools/extract_tower_retail.py")
tower = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tower)
DUNGEON = (PROJECT.parent / "DUNGEON/DUNGEON.BIN").read_bytes()
OUT = PROJECT / "Assets/AzureDreams/Resources/Tower/Retail/Obstacles"

# name, table, animated, palette override, scale x, scale y, additive
OBSTACLES = [
    ("HotRock", 0x800E2178, True, None, 1.5, 1.5, False),
    ("Iceberg", 0x800E221C, False, None, 1.25, 1.25, False),
    ("Tornado", 0x800DEF08, True, 0x7E02, 1.5, 2.0, True),
    ("VolcanoRock", 0x800DEEC0, True, 0x7E40, 1.0, 1.0, False),
]


def at(va):
    return 0xA3000 + va - 0x80088760


def parts(table, animated):
    if not animated:
        return [(0, at(table))], False
    frames, position = [], at(table)
    while True:
        ticks, kind, pointer = struct.unpack_from("<HHI", DUNGEON, position)
        if kind != 2:
            return frames, kind == 1 or len(frames) == 1
        frames.append((ticks, at(pointer)))
        position += 8


def main():
    vram = tower.Vram()
    for descriptor in tower.SHARED:
        vram.load(tower.read_desc(descriptor))
    report, images = [], {}
    for name, table, animated, palette, scale_x, scale_y, additive in OBSTACLES:
        frames, loops = parts(table, animated)
        cels, info = [], None
        for ticks, offset in frames:
            flags, _, x, y, tpage, clut, u, v, w, h = struct.unpack_from("<BBbbHHBBBB", DUNGEON, offset)
            page = vram.page(tpage & 0x9F, palette if palette is not None else clut)
            cel = page[v:v + h, u:u + w]
            cels.append(cel[:, ::-1] if flags & 1 else cel)
            if info is None:
                info = (x, y, w, h)
            assert info == (x, y, w, h), (name, info, (x, y, w, h))
        x, y, w, h = info
        sheet = np.concatenate(cels, 1)
        opaque = int((sheet[..., 3] > 0).sum())
        assert opaque > 50, (name, "blank")
        images[name] = Image.fromarray(sheet, "RGBA")
        report.append(dict(name=name, x=x, y=y, width=w, height=h, scaleX=scale_x, scaleY=scale_y, additive=additive,
                           ticks=[t for t, _ in frames], sha256=hashlib.sha256(sheet.tobytes()).hexdigest()))
        print(f"{name}: {len(cels)} x {w}x{h} at ({x},{y}), loops {loops}, {opaque} opaque texels")
    text = json.dumps({"obstacles": report}, indent=1)
    if "--check" in sys.argv:
        assert (OUT / "obstacles.json").read_text() == text
        for name, image in images.items():
            assert (np.asarray(Image.open(OUT / f"{name}.png").convert("RGBA")) == np.asarray(image)).all(), name
        print("installed files match the disc")
        return
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "obstacles.json").write_text(text)
    for name, image in images.items():
        image.save(OUT / f"{name}.png")


if __name__ == "__main__":
    main()
