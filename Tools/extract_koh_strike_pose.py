"""Extract Koh's full native sword attack (wind-up, raised sword, swing, crouch) from the retail dungeon bank.

DUNGEON.BIN bank 0x4DB800, frame tables 0x800DD068..0x800DD090 (groups 124..129 + 10 per view), used by
advance_actor_attack_sequence. One row per view (front, front diagonal, side, back diagonal, back), nine 64px
cels in playing order; the older koh-retail-attack.png only has the cels after the blow.
Run from anywhere: python Tools/extract_koh_strike_pose.py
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

CELL, COLUMNS = 64, 9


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
        order = []
        for group in range(124 + view * 10, 130 + view * 10):
            for pointer in frames(group):
                if pointer not in order:
                    order.append(pointer)
        for column, pointer in enumerate(order[1:COLUMNS + 1]):  # order[0] is the standing cel
            paste(sheet, pointer, column * CELL, view * CELL)
    sheet.save(PROJECT / "Assets/AzureDreams/Resources/Tower/KohStrikePose.png")


if __name__ == "__main__":
    main()
