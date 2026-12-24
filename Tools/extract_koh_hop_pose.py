"""Extract Koh's native dodge hop: the airborne and the landing pose, five views.

DUNGEON.BIN bank 0x4DB800; update_actor_hop_and_return (0x80091C64) uses player_hop_frames (0x800DD038, groups 90, 97,
104, 111, 118) and player_landing_frame_set (0x800DD058, groups 93, 100, 107, 114, 121). One row per view (front, front
diagonal, side, back diagonal, back). Run from anywhere: python Tools/extract_koh_hop_pose.py
"""
from pathlib import Path
import struct
import sys

from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
W = PROJECT.parent
sys.path[:0] = [str(W / "extracted_assets/verified_decode"), str(W / "azure-dreams-decomp-master/tools/decoded")]
from extract_verified_sprites import color, parse_metadata  # noqa: E402
from lz import decode  # noqa: E402

CELL, COLUMNS = 64, 2


def main():
    data = (W / "DUNGEON/DUNGEON.BIN").read_bytes()
    bank = data[0x4DB800:]
    meta = parse_metadata(bank)
    texture = meta["header_words"][3]
    palette = [color(word) for word in struct.unpack_from("<64H", bank, meta["header_words"][7])]
    chains = {chain["pointer"]: chain["parts"] for chain in meta["chains"]}

    def frames(group):
        offset = struct.unpack_from("<I", bank, meta["animation_table_offset"] + group * 4)[0]
        while True:
            ticks, kind, pointer = struct.unpack_from("<HHI", bank, offset)
            if kind != 2 or not ticks:
                return
            yield pointer
            offset += 8

    def paste(sheet, pointer, left, top):
        parts = [part for part in chains[pointer] if not part["flags"] & 0x60]  # body only, no shared equipment
        for index in reversed(range(len(parts))):
            part = parts[index]
            width, height = part["width"], part["height"]
            offset = struct.unpack_from("<I", bank, pointer - (index + 1) * 4)[0]
            stream, _ = decode(bank[texture + offset:], 8192)
            pixels = bytearray()
            for i, token in enumerate(stream):
                if token == 1 and stream[i + 1:i + 2] == b"\x01":
                    break
                pixels.extend(bytes([token & 63]) * (1 + (token >> 6)))
            stride = (width + 1) // 2 * 2
            tile = Image.new("RGBA", (width, height))
            tile.putdata([palette[pixels[y * stride + x]] for y in range(height) for x in range(width)])
            sheet.alpha_composite(tile, (left + 32 + part["x"], top + 53 + part["y"]))

    sheet = Image.new("RGBA", (CELL * COLUMNS, CELL * 5))
    for view in range(5):
        for column, group in enumerate((90 + view * 7, 93 + view * 7)):
            cels = list(dict.fromkeys(frames(group)))
            print(group, len(cels), "cels, equipment parts", [part["flags"] for part in chains[cels[0]] if part["flags"] & 0x60])
            paste(sheet, cels[0], column * CELL, view * CELL)
    sheet.save(PROJECT / "Assets/AzureDreams/Resources/Tower/KohHopPose.png")


if __name__ == "__main__":
    main()
