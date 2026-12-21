"""Recover the retail Holy Scroll image indices from its shared VRAM uploads.

Descriptors are D_800777E8 in SLUS_006.14 and D_800DF3B4 in DUNGEON.BIN;
their UV/TPAGE/CLUT fields are decoded by engine/graphics/draw_sprite_clipped.c.
The upload list mirrors the verified dungeon banks used by extract_brazier_flame.py.
This writes review-only index previews and a coverage report under Validation/SpecialEffects/HolyVram.
Color PNGs are written only if their original CLUT words are found in the traced uploads.
"""
from __future__ import annotations

import hashlib
import importlib.util
import json
import struct
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT.parent
OUT = PROJECT / "Validation" / "SpecialEffects" / "HolyVram"
EXPECTED_EXE_SHA256 = "ae19d8d4bdd2db9a933b1e44d70dd61be670781e441d7cb37da85250a7aed31f"
EXPECTED_DUNGEON_SHA256 = "3b94aaa7b4f54f2fa9486b2b5ce419a8a399e6957b3452b113723460c71ce537"

# Adjacent dungeon asset-bank descriptors around the effect's texture banks.
# The six non-adjacent entries are also used by extract_brazier_flame.py; nearby
# resource descriptors are included to search for the palettes loaded separately.
UPLOAD_DESCRIPTORS = (0x80080E00, 0x80080E08, 0x80080E10, 0x80080E18,
                      0x80080E20, 0x80080E30, 0x80080EE8, 0x80080EF0)
VRAM_WIDTH = 1024  # 16-bit words, not texels
VRAM_HEIGHT = 512


def png_chunk(tag: bytes, data: bytes) -> bytes:
    return (struct.pack(">I", len(data)) + tag + data +
            struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))


def write_png(path: Path, width: int, height: int, rgba: bytes) -> None:
    rows = b"".join(b"\0" + rgba[y * width * 4:(y + 1) * width * 4]
                    for y in range(height))
    image = (b"\x89PNG\r\n\x1a\n" +
             png_chunk(b"IHDR", struct.pack(">2I5B", width, height, 8, 6, 0, 0, 0)) +
             png_chunk(b"IDAT", zlib.compress(rows, 9)) + png_chunk(b"IEND", b""))
    path.write_bytes(image)


def nearest_preview(rgba: bytes, width: int, height: int, scale: int) -> bytes:
    """Enlarge a crop for review without changing its original pixel data."""
    out_width = width * scale
    output = bytearray(out_width * height * scale * 4)
    for y in range(height):
        source_row = rgba[y * width * 4:(y + 1) * width * 4]
        expanded_row = bytearray()
        for x in range(width):
            pixel = source_row[x * 4:(x + 1) * 4]
            expanded_row.extend(pixel * scale)
        row = bytes(expanded_row)
        for dy in range(scale):
            start = ((y * scale + dy) * out_width) * 4
            output[start:start + len(row)] = row
    return bytes(output)


def psx_color(word: int) -> tuple[int, int, int, int]:
    r, g, b = ((word >> shift) & 31 for shift in (0, 5, 10))
    expand = lambda value: (value << 3) | (value >> 2)
    alpha = 0 if (word & 0x7FFF) == 0 else 255
    return expand(r), expand(g), expand(b), alpha


def main() -> int:
    exe = (ROOT / "SLUS_006.14").read_bytes()
    dungeon = (ROOT / "DUNGEON" / "DUNGEON.BIN").read_bytes()
    exe_hash = hashlib.sha256(exe).hexdigest()
    dungeon_hash = hashlib.sha256(dungeon).hexdigest()
    if exe_hash != EXPECTED_EXE_SHA256 or dungeon_hash != EXPECTED_DUNGEON_SHA256:
        raise ValueError("Input disc assets do not match the authenticated NTSC-U sources.")

    decoder_spec = importlib.util.spec_from_file_location(
        "verified_lz", ROOT / "extracted_assets" / "verified_decode" / "verify_container_reports.py")
    if decoder_spec is None or decoder_spec.loader is None:
        raise RuntimeError("Verified LZ decoder was not found.")
    decoder = importlib.util.module_from_spec(decoder_spec)
    decoder_spec.loader.exec_module(decoder)

    vram = bytearray(VRAM_WIDTH * VRAM_HEIGHT * 2)
    coverage = bytearray(VRAM_WIDTH * VRAM_HEIGHT)
    upload_reports = []
    padded_uploads = []

    def upload(x: int, y: int, width: int, height: int, data: bytes) -> None:
        if width == 0 or height == 0:
            return
        if x < 0 or y < 0 or width < 0 or height < 0 or x + width > VRAM_WIDTH or y + height > VRAM_HEIGHT:
            raise ValueError(f"Invalid VRAM upload rectangle {(x, y, width, height)}")
        required = width * height * 2
        if len(data) < required:
            # Match the project's verified VRAM decoder: a handful of legacy
            # upload records leave the trailing word padded with zero.
            padded_uploads.append({"rect_words": [x, y, width, height],
                                   "source_bytes": len(data), "expected_bytes": required})
            data = data.ljust(required, b"\0")
        for row in range(height):
            src = row * width * 2
            dst_word = (y + row) * VRAM_WIDTH + x
            vram[dst_word * 2:(dst_word + width) * 2] = data[src:src + width * 2]
            coverage[dst_word:dst_word + width] = b"\1" * width

    for address in UPLOAD_DESCRIPTORS:
        packed, lba = struct.unpack_from("<II", exe, address - 0x8002D000 + 0x800)
        sectors = packed >> 23
        start = (lba - 12310) * 2048
        raw = dungeon[start:start + sectors * 2048]
        if len(raw) != sectors * 2048:
            raise ValueError(f"Texture bank 0x{address:08X} falls outside DUNGEON.BIN")
        commands = []
        position = 0
        while position + 16 <= len(raw):
            command, size, data_offset, x, y, width, height = struct.unpack_from(
                "<HHI4h", raw, position)
            if not 1 <= command <= 9:
                break
            if data_offset >= len(raw):
                raise ValueError(f"Image data offset outside bank 0x{address:08X}")
            data = raw[data_offset:]
            rectangle = None
            if command in (1, 5):
                if command == 1:
                    data, _ = decoder.decode_lz(data)
                rectangle = (x, y, width, height)
                upload(*rectangle, data)
            elif command in (2, 6, 7, 8):
                if command in (7, 8):
                    data = bytearray(data)
                    for index in range(1, y * 16):
                        if command == 7 or index % 16:
                            color = struct.unpack_from("<H", data, index * 2)[0]
                            struct.pack_into("<H", data, index * 2, color | 0x8000)
                if not width & 1:
                    slot = (x - 0x7000) >> 6
                    rectangle = (((slot & 0x40) << 1) + ((x & 63) << 4),
                                 (slot & 63) + 0x1C0, y * 16, 1)
                    upload(*rectangle, data)
            if not size:
                break
            if size < 16 or position + size > len(raw):
                raise ValueError(f"Invalid upload command stride in bank 0x{address:08X}")
            commands.append({"cmd": command, "file_offset": position,
                              "data_offset": data_offset, "rect_words": rectangle})
            position += size
        upload_reports.append({"descriptor": f"0x{address:08X}", "lba": lba,
                               "container_offset": start,
                               "sectors": sectors, "sha256": hashlib.sha256(raw).hexdigest(),
                               "commands": commands})

    # Exact 12-byte sprite entries from the retail data. Tpage x is in 16-bit
    # words; the 4bpp UV coordinate is converted to a VRAM word within the page.
    sprites = {
        "Center": {"descriptor": "D_800777E8", "rom_asset": "SLUS_006.14",
                   "file_offset": 307176, "entry": [0xC0, 0x2C, -8, -14, 0x000F, 0x7B44,
                                                      64, 128, 16, 16]},
        "Light": {"descriptor": "D_800DF3B4", "rom_asset": "DUNGEON/DUNGEON.BIN",
                  "file_offset": 1023060, "entry": [0xC0, 0x3E, -16, 0, 0x003A, 0x7E0F,
                                                     0, 128, 64, 16]},
    }
    for label, sprite in sprites.items():
        (record_source := exe if label == "Center" else dungeon)
        if record_source[sprite["file_offset"]:sprite["file_offset"] + 12] != bytes(
                value & 0xFF for value in sprite["entry"][:4]) + struct.pack(
                    "<HHBBBB", *sprite["entry"][4:]):
            raise ValueError(f"Unexpected retail image entry {sprite['descriptor']}")

        flags, code, offset_x, offset_y, tpage, clut, u, v, width, height = sprite["entry"]
        # dispatch.c writes the child phase over V at node+0x24+9. The
        # callback in screen/menu.c scrolls it through (V-4)&0xBF.
        if label == "Light":
            spritesheet_height = 192 + height
            sheet = bytearray()
            for row in range(spritesheet_height):
                for x in range(width):
                    pos = (256 + row) * VRAM_WIDTH + 640 + x // 4
                    index = (struct.unpack_from("<H", vram, pos * 2)[0] >> (4 * (x % 4))) & 15
                    palette = 504 * VRAM_WIDTH + 240 + index
                    if not coverage[pos] or not coverage[palette]:
                        raise ValueError(f"Missing child VRAM row {row}")
                    sheet.extend(psx_color(struct.unpack_from("<H", vram, palette * 2)[0]))
            OUT.mkdir(parents=True, exist_ok=True)
            write_png(OUT / "HolyScrollBeam.png", width, spritesheet_height, bytes(sheet))
        depth = (tpage >> 7) & 3
        if depth != 0:
            raise ValueError(f"Expected 4bpp entry for {label}, found depth {depth}")
        page_x = (tpage & 0x0F) * 64
        page_y = ((tpage >> 4) & 1) * 256
        clut_x = (clut & 0x3F) * 16
        clut_y = clut >> 6
        rgba = bytearray(width * height * 4)
        indexed_rgba = bytearray(width * height * 4)
        indices_raw = bytearray(width * height)
        used_indices = set()
        missing_words = set()
        for py in range(height):
            for px in range(width):
                texel_x = (u + px) & 0xFF
                texel_y = (v + py) & 0xFF
                word_x = page_x + texel_x // 4
                word_y = page_y + texel_y
                if word_x >= VRAM_WIDTH:
                    word_x %= VRAM_WIDTH
                word_index = word_y * VRAM_WIDTH + word_x
                if not coverage[word_index]:
                    missing_words.add((word_x, word_y))
                word = struct.unpack_from("<H", vram, word_index * 2)[0]
                color_index = (word >> ((texel_x & 3) * 4)) & 15
                used_indices.add(color_index)
                indices_raw[py * width + px] = color_index
                debug = color_index * 17
                indexed_rgba[(py * width + px) * 4:(py * width + px + 1) * 4] = bytes(
                    (debug, debug, debug, 0 if color_index == 0 else 255))
                color_word = struct.unpack_from("<H", vram,
                                                (clut_y * VRAM_WIDTH + clut_x + color_index) * 2)[0]
                rgba[(py * width + px) * 4:(py * width + px + 1) * 4] = bytes(psx_color(color_word))
        clut_missing = [index for index in sorted(used_indices)
                        if not coverage[clut_y * VRAM_WIDTH + clut_x + index]]
        sprite["tpage_fields"] = {"raw": f"0x{tpage:04X}", "vram_word_x": page_x,
                                  "vram_pixel_y": page_y, "depth": "4bpp"}
        sprite["clut_fields"] = {"raw": f"0x{clut:04X}", "vram_word_x": clut_x,
                                 "vram_y": clut_y, "used_indices": sorted(used_indices)}
        sprite["texture_coverage_missing_words"] = sorted(map(list, missing_words))
        sprite["clut_coverage_missing_indices"] = clut_missing
        sprite["rgba_sha256"] = hashlib.sha256(rgba).hexdigest()
        sprite["indices_sha256"] = hashlib.sha256(indices_raw).hexdigest()
        sprite["indexed_debug_file"] = f"HolyScroll{label}_indexed_debug.png"
        sprite["rgba"] = rgba if not clut_missing else None
        sprite["indexed_debug_rgba"] = indexed_rgba

    OUT.mkdir(parents=True, exist_ok=True)
    for label, sprite in sprites.items():
        width, height = sprite["entry"][8], sprite["entry"][9]
        color_path = OUT / f"HolyScroll{label}.png"
        preview_scale = 16 if label == "Center" else 8
        if sprite["rgba"] is not None:
            rgba = sprite.pop("rgba")
            write_png(color_path, width, height, rgba)
            preview_name = f"HolyScroll{label}_preview_x{preview_scale}.png"
            write_png(OUT / preview_name, width * preview_scale, height * preview_scale,
                      nearest_preview(rgba, width, height, preview_scale))
            sprite["review_preview_file"] = preview_name
        else:
            sprite.pop("rgba")
            if color_path.exists():
                color_path.unlink()
        write_png(OUT / sprite.pop("indexed_debug_file"), width, height,
                  sprite.pop("indexed_debug_rgba"))
    report = {"exe_sha256": exe_hash, "dungeon_sha256": dungeon_hash,
              "padded_uploads_zero_filled": padded_uploads,
              "source": "NTSC-U retail VRAM upload banks; UV and CLUT from sprite entries",
              "upload_descriptors": upload_reports,
              "sprites": sprites}
    (OUT / "source.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    for label, sprite in sprites.items():
        print(f"{label}: {sprite['entry'][8]}x{sprite['entry'][9]}, "
              f"TPAGE {sprite['tpage_fields']['raw']}, CLUT {sprite['clut_fields']['raw']}, "
              f"missing tex words={len(sprite['texture_coverage_missing_words'])}, "
              f"missing CLUT indices={sprite['clut_coverage_missing_indices']}")
    print(f"Wrote review crops and source report: {OUT}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
