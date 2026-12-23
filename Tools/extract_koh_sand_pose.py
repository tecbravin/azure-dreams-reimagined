"""Extract Koh's sand-use poses and the sparkle they throw, from the retail disc.

DUNGEON.BIN, player action 0x2E (advance_direction_gated_actor_action): Red Sand plays animation table 0x800DD148
(group 214, from frame 2, a sword flourish ending with the blade raised), Blue Sand 0x800DD158 (group 179, shield up).
Both face the camera only. The cel with an anchor part (flag 0x20) starts create_radial_effect_controller there.
Sparkle: secondary_sprite 0x800DEA68 (update_radial_effect / update_spiral_effect).

Writes to Resources/Tower: KohSandPose.png (body, 8 cels of 64px: 7 of the sword, 1 of the shield),
KohSandWeapons.png (21 rows: 12 swords, 9 wands), KohSandShields.png (11 rows), KohSandPose.json, SandSparkle.png.
Run from anywhere: python Tools/extract_koh_sand_pose.py
"""
import json
import struct

import numpy as np
from PIL import Image

import extract_koh_strike_pose as pose
import extract_tower_retail as tower
from extract_koh_equipment import equipment_tile, read_equipment
from psx_disc import DiscImage

CELL = 64
OUT = pose.PROJECT / "Assets/AzureDreams/Resources/Tower"


def at(va):
    return 0xA3000 + va - 0x80088760


def main():
    data = (pose.W / "DUNGEON/DUNGEON.BIN").read_bytes()
    bank = data[0x4DB800:]
    meta = pose.parse_metadata(bank)
    texture = meta["header_words"][3]
    palette = [pose.color(word) for word in struct.unpack_from("<64H", bank, meta["header_words"][7])]
    chains = {chain["pointer"]: chain["parts"] for chain in meta["chains"]}

    def frames(group):
        offset, = struct.unpack_from("<I", bank, meta["animation_table_offset"] + group * 4)
        while True:
            ticks, kind, pointer = struct.unpack_from("<HHI", bank, offset)
            if kind != 2 or not ticks:
                return
            yield ticks, chains[pointer], pointer
            offset += 8

    cels = list(frames(214))[2:] + list(frames(179))
    assert len(cels) == 8, len(cels)
    disc = DiscImage(pose.W / "Azure Dreams.bin")
    exe, _ = disc.read_file("SLUS_006.14")
    weapons = [read_equipment(disc, exe, 0x800710F8, i) for i in range(1, 13)] + \
              [read_equipment(disc, exe, 0x800711C0, i) for i in range(1, 10)]
    shields = [read_equipment(disc, exe, 0x80071160, i) for i in range(1, 12)]
    body = Image.new("RGBA", (CELL * 8, CELL))
    held = {0x7A40: (weapons, Image.new("RGBA", (CELL * 8, CELL * 21))),
            0x7A41: (shields, Image.new("RGBA", (CELL * 8, CELL * 11)))}
    info = []
    for column, (ticks, parts, pointer) in enumerate(cels):
        entry = dict(ticks=ticks, weaponBehind=0, shieldBehind=0, anchorX=0, anchorY=0)
        main_index = next(i for i, p in enumerate(parts) if not p["flags"] & 0x60)
        real = 0  # shared and anchor parts own no compressed tile
        for index, part in enumerate(parts):
            x, y = CELL * column + 32 + part["x"], 53 + part["y"]
            if part["flags"] & 0x40:
                pages, sheet = held[part["clut_raw"]]
                for row, page in enumerate(pages):
                    tile = equipment_tile(page, part)
                    left = CELL * column + 32 + (-part["x"] - tile.width if part["flags"] & 1 else part["x"])
                    sheet.alpha_composite(tile, (left, CELL * row + y))
                # The PS1 draws the chain's last part first.
                entry["weaponBehind" if part["clut_raw"] == 0x7A40 else "shieldBehind"] = int(index > main_index)
            elif part["flags"] & 0x20:
                entry["anchorX"], entry["anchorY"] = part["x"], -part["y"]
            else:
                offset, = struct.unpack_from("<I", bank, pointer - (real + 1) * 4)
                real += 1
                stream, _ = pose.decode(bank[texture + offset:], 8192)
                pixels = bytearray()
                for i, token in enumerate(stream):
                    if token == 1 and stream[i + 1:i + 2] == b"\x01":
                        break
                    pixels.extend(bytes([token & 63]) * (1 + (token >> 6)))
                width, height = part["width"], part["height"]
                stride = (width + 1) // 2 * 2
                tile = Image.new("RGBA", (width, height))
                tile.putdata([palette[pixels[r * stride + c]] for r in range(height) for c in range(width)])
                body.alpha_composite(tile, (x, y))
        info.append(entry)

    vram = tower.Vram()
    for descriptor in tower.SHARED:
        vram.load(tower.read_desc(descriptor))
    sparkle, position = [], at(0x800DEA68)
    while True:
        ticks, kind, pointer = struct.unpack_from("<HHI", data, position)
        if kind != 2:
            break
        flags, _, x, y, tpage, clut, u, v, w, h = struct.unpack_from("<BBbbHHBBBB", data, at(pointer))
        cel = vram.page(tpage & 0x9F, clut)[v:v + h, u:u + w]
        print("sparkle", ticks, (x, y, w, h), hex(tpage), hex(clut), int((cel[..., 3] > 0).sum()))
        sparkle.append(cel[:, ::-1] if flags & 1 else cel)
        position += 8
    Image.fromarray(np.concatenate(sparkle, 1), "RGBA").save(OUT / "SandSparkle.png")
    body.save(OUT / "KohSandPose.png")
    held[0x7A40][1].save(OUT / "KohSandWeapons.png")
    held[0x7A41][1].save(OUT / "KohSandShields.png")
    (OUT / "KohSandPose.json").write_text(json.dumps(dict(cels=info), indent=1) + "\n")
    print(info)


if __name__ == "__main__":
    main()
