"""Recover Killer's 25 dynamically uploaded special frames from the authenticated NTSC-U bank.

The special frames are compressed upload records, not pixels at their UVs in
the local atlas. Their source offsets are relative to header[3] and are listed
backwards before each frame chain (only entries uploaded by
upload_entry_textures consume offsets). The decoder mirrors
engine/resource/decode_or_copy_resource_pixels.c.

Outputs review assets only; this tool does not install or edit runtime assets.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT.parent
EXPECTED_DUNGEON_SHA256 = "3b94aaa7b4f54f2fa9486b2b5ce419a8a399e6957b3452b113723460c71ce537"
BANK = 0x16A6800
# Source catalog uses96px/origin47,74 and clips special-part bounds at -14,-13.
# Pad all four sides by16; keep native coordinates and pixel scale unchanged.
CELL = 128
ORIGIN = (63, 90)
LOCAL_FRAMES = (30, 33, 36, 39, 42)
SPECIAL_GROUPS = tuple(range(55, 60))
FRAME_STARTS = (105, 110, 115, 120, 125)


def png_chunk(tag: bytes, payload: bytes) -> bytes:
    return (struct.pack(">I", len(payload)) + tag + payload +
            struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF))


def write_png(path: Path, width: int, height: int, rgba: bytes) -> None:
    rows = b"".join(b"\0" + rgba[y * width * 4:(y + 1) * width * 4]
                    for y in range(height))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" +
                     png_chunk(b"IHDR", struct.pack(">2I5B", width, height, 8, 6, 0, 0, 0)) +
                     png_chunk(b"IDAT", zlib.compress(rows, 9)) +
                     png_chunk(b"IEND", b""))


def read_monster_bank(dungeon: bytes):
    header = struct.unpack_from("<10I", dungeon, BANK)
    if header[9] != 0:
        raise ValueError(f"Unexpected Killer bank anchor {header[9]}")
    chains = {}
    chain_start = header[0] + header[1] * 4
    for position in range(chain_start, header[2], 8):
        ticks, kind, pointer = struct.unpack_from("<HHI", dungeon, BANK + position)
        if kind != 2 or pointer in chains:
            continue
        parts = []
        entry = pointer
        for _ in range(512):
            flags, code, x, y, page, clut, u, v, width, height = struct.unpack_from(
                "<BBbbHHBBBB", dungeon, BANK + entry)
            parts.append({"flags": flags, "x": x, "y": y, "page": page,
                          "clut": clut, "u": u, "v": v,
                          "width": width, "height": height})
            entry += 12
            if flags & 0x80:
                break
        else:
            raise ValueError(f"Unterminated Killer sprite chain at 0x{pointer:X}")
        chains[pointer] = parts

    image_offset = 26 * 2048
    raw = dungeon[BANK + image_offset:BANK + image_offset + 0x8000]
    if len(raw) != 0x8000:
        raise ValueError("Truncated Killer 4bpp texture payload")
    indices = bytearray(256 * 256)
    for block in range(4):
        ox, oy = (block // 2) * 128, (block % 2) * 128
        for y in range(128):
            for x in range(64):
                value = raw[block * 8192 + y * 64 + x]
                at = (oy + y) * 256 + ox + x * 2
                indices[at] = value & 15
                indices[at + 1] = value >> 4
    palette = struct.unpack_from("<256H", dungeon, BANK + image_offset + 0x8000)

    animations = []
    for animation in range(header[1]):
        position = struct.unpack_from("<I", dungeon, BANK + header[0] + animation * 4)[0]
        entries = []
        for _ in range(1024):
            ticks, kind, pointer = struct.unpack_from("<HHI", dungeon, BANK + position)
            entries.append({"ticks": ticks, "kind": kind, "pointer": pointer})
            position += 8
            if kind != 2:
                break
        else:
            raise ValueError(f"Killer animation {animation} did not terminate")
        animations.append(entries)
    return header, chains, indices, palette, animations


def native_bounds(part: dict) -> tuple[int, int, int, int]:
    x, y, width, height = (part[key] for key in ("x", "y", "width", "height"))
    if part["flags"] & 1:
        x = -x - width
    if part["flags"] & 2:
        y = -y - height
    return x, y, width, height


def decode_resource_pixels(encoded: bytes, width: int, height: int) -> tuple[bytearray, dict]:
    """Port of decode_or_copy_resource_pixels.c into a texture rect buffer."""
    row_bytes = ((width + 3) // 4) * 2
    output_size = row_bytes * (height + 1)
    out = bytearray(output_size)
    header = encoded[0]
    if header == 0:
        size = int.from_bytes(encoded[1:3], "little")
        if size > output_size:
            raise ValueError(f"Raw image size {size} exceeds rect {output_size}")
        out[:size] = encoded[3:3 + size]
        return out, {"codec": "raw", "encoded_bytes": 3 + size, "decoded_bytes": output_size}

    column_order = not (header & 1)
    size = int.from_bytes(encoded[1:3], "little") if column_order else output_size
    if column_order and size != output_size:
        raise ValueError(f"Column image size {size} does not match rect {output_size}")
    stride = header >> 1 if column_order else 0
    cursor = 3 if column_order else 1
    destination = destination_start = 0
    dst_high = src_low = 0
    decoded_nibbles = 0

    def put_nibble(value: int) -> None:
        nonlocal destination, destination_start, dst_high, decoded_nibbles
        if destination >= output_size:
            return
        if dst_high == 0:
            out[destination] = value
        else:
            out[destination] |= value << 4
            if not column_order:
                destination += 1
        decoded_nibbles += 1
        if column_order:
            destination += stride
            if destination >= output_size:
                dst_high ^= 1
                if dst_high == 0:
                    destination_start += 1
                    if destination_start >= stride:
                        destination = output_size
                        return
                destination = destination_start
        else:
            dst_high ^= 1

    while cursor < len(encoded):
        control = encoded[cursor]
        cursor += 1
        if (control & 0xF0) == 0:
            remaining = control * 2
            if remaining == 0:
                break
            src_low = 0
            while remaining:
                if src_low == 0:
                    if cursor >= len(encoded):
                        raise ValueError("Truncated literal run")
                    packed = encoded[cursor]
                    cursor += 1
                value = (packed >> 4) & 15 if src_low == 0 else packed & 15
                put_nibble(value)
                src_low ^= 1
                remaining -= 1
        else:
            remaining = (control >> 4) + 1
            value = control & 15
            while remaining:
                put_nibble(value)
                remaining -= 1
        if column_order and destination >= output_size:
            break

    return out, {"codec": "column-rle" if column_order else "linear-rle",
                 "encoded_bytes": cursor, "decoded_bytes": output_size,
                 "decoded_nibbles": decoded_nibbles}


def palette_rgba(word: int) -> tuple[int, int, int, int]:
    r, g, b = ((word >> shift) & 31 for shift in (0, 5, 10))
    expand = lambda value: (value << 3) | (value >> 2)
    return expand(r), expand(g), expand(b), 0 if (word & 0x7FFF) == 0 else 255


def render_frame(parts: list[dict], pointer: int, resource_base: int,
                 dungeon: bytes, texture_indices: bytearray, palette: tuple[int, ...],
                 origin: tuple[int, int] = ORIGIN) -> tuple[bytearray, bytearray, list[dict]]:
    rgba = bytearray(CELL * CELL * 4)
    indexed = bytearray(CELL * CELL * 4)
    upload_offsets = {}
    dynamic_count = 0
    metadata = []
    # The upload routine decrements the preceding u16 offset only for uploaded
    # entries; shared/local entries (flags & 0x60) do not consume an offset.
    for index, part in enumerate(parts):
        if not (part["flags"] & 0x60):
            dynamic_count += 1
            upload_offsets[index] = struct.unpack_from(
                "<H", dungeon, BANK + pointer - 2 * dynamic_count)[0]
    for part_index in reversed(range(len(parts))):
        part = parts[part_index]
        x, y, width, height = native_bounds(part)
        flags = part["flags"]
        if origin[0]+x < 0 or origin[1]+y < 0 or origin[0]+x+width > CELL or origin[1]+y+height > CELL:
            raise ValueError("Part bounds leave the padded canvas; refusing cropped extraction")
        row = part["clut"] if part["clut"] < 16 else (part["clut"] >> 6) & 15
        if flags & 0x40:
            texels = [texture_indices[(part["v"] + py) * 256 + part["u"] + px]
                      for py in range(height) for px in range(width)]
            codec = {"codec": "local-atlas"}
            data_offset = None
        else:
            data_offset = upload_offsets[part_index]
            decoded, codec = decode_resource_pixels(
                dungeon[BANK + resource_base + data_offset:BANK + resource_base + data_offset + 4096],
                width, height)
            row_bytes = ((width + 3) // 4) * 2
            texels = [((decoded[py * row_bytes + px // 2] >> ((px & 1) * 4)) & 15)
                      for py in range(height) for px in range(width)]
        if flags & 1:
            texels = [texels[py * width + (width - 1 - px)]
                      for py in range(height) for px in range(width)]
        if flags & 2:
            texels = [texels[(height - 1 - py) * width + px]
                      for py in range(height) for px in range(width)]
        for py in range(height):
            for px in range(width):
                tx, ty = origin[0] + x + px, origin[1] + y + py
                if not (0 <= tx < CELL and 0 <= ty < CELL):
                    continue
                index = row * 16 + texels[py * width + px]
                color = palette_rgba(palette[index])
                if color[3] == 0:
                    continue
                pixel = (ty * CELL + tx) * 4
                indexed[pixel:pixel + 4] = bytes((index, 0, 0, 255))
                rgba[pixel:pixel + 4] = bytes(color)
        metadata.append({"x": x, "y": y, "width": width, "height": height,
                         "flags": flags, "clut_raw": part["clut"],
                         "clut_row": row, "data_offset": data_offset,
                         "source": codec["codec"]})
    return rgba, indexed, metadata


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path,
                        default=PROJECT / "Validation" / "SpecialEffects" / "KillerVram")
    parser.add_argument("--check", action="store_true", help="Verify installed indexed atlas matches the recovered pixels")
    args = parser.parse_args()
    dungeon = (ROOT / "DUNGEON" / "DUNGEON.BIN").read_bytes()
    digest = hashlib.sha256(dungeon).hexdigest()
    if digest != EXPECTED_DUNGEON_SHA256:
        raise ValueError("DUNGEON.BIN is not the authenticated NTSC-U source")
    header, chains, indices, palette, animations = read_monster_bank(dungeon)
    pointers = sorted(chains)
    pointer_index = {pointer: index for index, pointer in enumerate(pointers)}
    animation_frames = []
    for animation in range(50, 65):
        frames = [entry for entry in animations[animation]
                  if entry["kind"] == 2 and entry["pointer"] in pointer_index]
        animation_frames.append({"animation": animation,
                                 "frames": [{"frame_index": pointer_index[e["pointer"]],
                                             "ticks": e["ticks"],
                                             "pointer": f"0x{e['pointer']:X}"} for e in frames]})

    # The five initial lift poses are the one-frame direction tables 50..54;
    # special loops 55..59 contribute their five directional groups.
    requested = list(LOCAL_FRAMES) + [frame for start in FRAME_STARTS for frame in range(start, start + 5)]
    frames_out = []
    atlas_rgba = bytearray(6 * CELL * 5 * CELL * 4)
    atlas_indexed = bytearray(6 * CELL * 5 * CELL * 4)
    for output_index, frame_index in enumerate(requested):
        if frame_index >= len(pointers):
            raise ValueError(f"Frame index {frame_index} outside Killer bank")
        pointer = pointers[frame_index]
        parts = chains[pointer]
        rgba, indexed, part_metadata = render_frame(parts, pointer, header[3],
                                                    dungeon, indices, palette)
        cell_x, cell_y = (output_index % 6) * CELL, (output_index // 6) * CELL
        for y in range(CELL):
            src = y * CELL * 4
            dst = ((cell_y + y) * 6 * CELL + cell_x) * 4
            atlas_rgba[dst:dst + CELL * 4] = rgba[src:src + CELL * 4]
            atlas_indexed[dst:dst + CELL * 4] = indexed[src:src + CELL * 4]
        frames_out.append({"output_index": output_index,
                           "cell": [output_index % 6, output_index // 6],
                           "bank_frame_index": frame_index,
                           "chain_pointer": f"0x{pointer:X}",
                           "rgba_sha256": hashlib.sha256(rgba).hexdigest(),
                           "indexed_sha256": hashlib.sha256(indexed).hexdigest(),
                           "parts": part_metadata})

    args.output.mkdir(parents=True, exist_ok=True)
    write_png(args.output / "KillerSpecial30.png", 6 * CELL, 5 * CELL, bytes(atlas_rgba))
    write_png(args.output / "KillerSpecial30Indexed.png", 6 * CELL, 5 * CELL,
              bytes(atlas_indexed))
    report = {
        "source": "NTSC-U DUNGEON/DUNGEON.BIN",
        "dungeon_sha256": digest,
        "direction_tables": {f"0x{off:X}": list(dungeon[off:off+8])
                             for off in (0xFFE890, 0xFFE898, 0xFFE8A0)},
        "bank_offset": f"0x{BANK:X}",
        "bank_header": [f"0x{x:X}" for x in header],
        "resource_data_base_relative_to_bank": f"0x{header[3]:X}",
        "local_texture_offset_relative_to_bank": "0xD000",
        "clut_offset_relative_to_bank": "0x15000",
        "clut_word_count": len(palette),
        "clut_raw_values": sorted({p["clut"] for ptr in requested
                                    for p in chains[pointers[ptr]]}),
        "animation_tables": animation_frames,
        "layout": {"columns": 6, "rows": 5, "cell": CELL,
                   "origin": list(ORIGIN), "frames": 30,
                   "first_five_frames": list(LOCAL_FRAMES),
                   "special_frames": [105, 129]},
        "index_format": "RGBA32: R=(clut_row*16+4bpp index), G/B=0, alpha=0 for transparent palette word",
        "frames": frames_out,
        "limitations": ["RGBA preview is classic indexed art rendered with the source Killer CLUT.",
                        "Direction interpolation/flip mapping remains runtime integration work."],
    }
    (args.output / "KillerSpecial30.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    if args.check:
        installed = PROJECT / "Assets/AzureDreams/Resources/Monsters/NativeEffects/KillerSpecial.png"
        if installed.read_bytes() != (args.output / "KillerSpecial30Indexed.png").read_bytes():
            raise ValueError("Installed atlas differs from reproducible indexed extraction")
        print("Installed indexed atlas: check PASS")
    print(f"Extracted 30 original Killer special poses: {args.output}")
    print(f"Atlas: {6*CELL}x{5*CELL}; {CELL}px cells; origin {ORIGIN}; source {digest}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
