#!/usr/bin/env python3
"""Extract Golem animation entry 0x3F (native frames 303-318) without third-party packages.

Run from any directory:
  python Tools/extract_golem_rocket_punch.py          # rebuild the base Resources atlas + report
  python Tools/extract_golem_rocket_punch.py --check  # compare every decoded RGBA pixel + report

The checked asset is intentionally compared by decoded pixels rather than PNG compression bytes.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import struct
import sys
import zlib
from pathlib import Path


PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
ANIMATION_ENTRY = 0x3F
SOURCE_RELATIVE = Path("extracted_assets/rom_monster_sprites/44_Golem.png")
JSON_RELATIVE = Path("extracted_assets/rom_monster_sprites/44_Golem.json")
DECOMP_RELATIVE = Path("azure-dreams-decomp-master/src/dungeon/monster/golem")
ASSET_RELATIVE = Path("Assets/AzureDreams/Resources/Monsters/NativeEffects/GolemRocketPunch.png")
REPORT_RELATIVE = Path("Validation/SpecialEffects/GolemExtraction/manifest.json")


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _paeth(left: int, above: int, upper_left: int) -> int:
    estimate = left + above - upper_left
    distances = (abs(estimate - left), abs(estimate - above), abs(estimate - upper_left))
    if distances[0] <= distances[1] and distances[0] <= distances[2]:
        return left
    if distances[1] <= distances[2]:
        return above
    return upper_left


def decode_rgba_png(data: bytes, label: str) -> tuple[int, int, list[bytes]]:
    """Decode non-interlaced 8-bit RGBA PNG data, including all five PNG row filters."""
    if not data.startswith(PNG_SIGNATURE):
        raise ValueError(f"{label}: assinatura PNG inválida")

    offset = len(PNG_SIGNATURE)
    width = height = bit_depth = color_type = interlace = None
    compressed = bytearray()
    while offset < len(data):
        if offset + 12 > len(data):
            raise ValueError(f"{label}: chunk PNG truncado")
        length = struct.unpack_from(">I", data, offset)[0]
        chunk_type = data[offset + 4 : offset + 8]
        chunk_start = offset + 8
        chunk_end = chunk_start + length
        crc_end = chunk_end + 4
        if crc_end > len(data):
            raise ValueError(f"{label}: payload PNG truncado")
        chunk_data = data[chunk_start:chunk_end]
        stored_crc = struct.unpack_from(">I", data, chunk_end)[0]
        actual_crc = zlib.crc32(chunk_type + chunk_data) & 0xFFFFFFFF
        if stored_crc != actual_crc:
            raise ValueError(f"{label}: CRC inválido no chunk {chunk_type.decode('ascii', 'replace')}")

        if chunk_type == b"IHDR":
            if length != 13:
                raise ValueError(f"{label}: IHDR inválido")
            width, height, bit_depth, color_type, compression, filtering, interlace = struct.unpack(
                ">IIBBBBB", chunk_data
            )
            if compression != 0 or filtering != 0:
                raise ValueError(f"{label}: método PNG de compressão/filtro não suportado")
        elif chunk_type == b"IDAT":
            compressed.extend(chunk_data)
        elif chunk_type == b"IEND":
            break
        offset = crc_end

    if not width or not height or bit_depth != 8 or color_type != 6 or interlace != 0:
        raise ValueError(f"{label}: esperado PNG RGBA8 não intercalado")

    stride = width * 4
    raw = zlib.decompress(compressed)
    if len(raw) != height * (stride + 1):
        raise ValueError(f"{label}: tamanho de dados PNG inconsistente")

    rows: list[bytes] = []
    previous = bytearray(stride)
    cursor = 0
    for _ in range(height):
        filter_type = raw[cursor]
        cursor += 1
        scanline = bytearray(raw[cursor : cursor + stride])
        cursor += stride
        if filter_type == 1:  # Sub
            for i in range(stride):
                scanline[i] = (scanline[i] + (scanline[i - 4] if i >= 4 else 0)) & 0xFF
        elif filter_type == 2:  # Up
            for i in range(stride):
                scanline[i] = (scanline[i] + previous[i]) & 0xFF
        elif filter_type == 3:  # Average
            for i in range(stride):
                left = scanline[i - 4] if i >= 4 else 0
                scanline[i] = (scanline[i] + ((left + previous[i]) // 2)) & 0xFF
        elif filter_type == 4:  # Paeth
            for i in range(stride):
                left = scanline[i - 4] if i >= 4 else 0
                above = previous[i]
                upper_left = previous[i - 4] if i >= 4 else 0
                scanline[i] = (scanline[i] + _paeth(left, above, upper_left)) & 0xFF
        elif filter_type != 0:
            raise ValueError(f"{label}: filtro PNG {filter_type} não suportado")
        rows.append(bytes(scanline))
        previous = scanline
    return width, height, rows


def _png_chunk(chunk_type: bytes, payload: bytes) -> bytes:
    return (
        struct.pack(">I", len(payload))
        + chunk_type
        + payload
        + struct.pack(">I", zlib.crc32(chunk_type + payload) & 0xFFFFFFFF)
    )


def encode_rgba_png(width: int, height: int, rows: list[bytes]) -> bytes:
    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    scanlines = b"".join(b"\x00" + row for row in rows)
    return (
        PNG_SIGNATURE
        + _png_chunk(b"IHDR", header)
        + _png_chunk(b"IDAT", zlib.compress(scanlines, level=9))
        + _png_chunk(b"IEND", b"")
    )


def load_source(project_root: Path) -> tuple[list[bytes], int, int, dict, bytes, bytes]:
    source_path = project_root.parent / SOURCE_RELATIVE
    json_path = project_root.parent / JSON_RELATIVE
    source_bytes = source_path.read_bytes()
    json_bytes = json_path.read_bytes()
    width, height, source_rows = decode_rgba_png(source_bytes, str(source_path))
    metadata = json.loads(json_bytes.decode("utf-8"))

    cell_size = int(metadata["cell_size"])
    columns = int(metadata["columns"])
    animation = metadata["animations"][ANIMATION_ENTRY]
    cels = [entry for entry in animation if entry.get("kind") == 2 and entry.get("frame") is not None]
    if len(cels) != 16 or any(int(entry["ticks"]) != 2 for entry in cels):
        raise ValueError("JSON animation 0x3F mudou: esperado 16 quadros com 2 ticks cada")
    if [int(entry["frame"]) for entry in cels] != list(range(303, 319)):
        raise ValueError("JSON animation 0x3F mudou: esperado frames 303–318")
    if metadata["name"] != "Golem" or cell_size != 96 or columns != 16:
        raise ValueError("JSON fonte não corresponde ao banco nativo esperado do Golem")
    if width % cell_size or height % cell_size:
        raise ValueError("Dimensões da folha fonte não alinham com as células 96×96")
    if height // cell_size * columns < 319:
        raise ValueError("Folha fonte não contém o frame nativo 318")

    return source_rows, width, height, metadata, source_bytes, json_bytes


def extract(project_root: Path) -> tuple[bytes, dict]:
    source_rows, source_width, source_height, metadata, source_bytes, json_bytes = load_source(project_root)
    cell = int(metadata["cell_size"])
    source_columns = int(metadata["columns"])
    output_columns = 4
    output_rows_count = 4
    output_width = output_columns * cell
    output_height = output_rows_count * cell
    output_rows = [bytearray(output_width * 4) for _ in range(output_height)]
    frame_records = []
    animation = metadata["animations"][ANIMATION_ENTRY]
    cels = [entry for entry in animation if entry.get("kind") == 2 and entry.get("frame") is not None]

    for output_index, cel in enumerate(cels):
        frame = int(cel["frame"])
        source_x = (frame % source_columns) * cell
        source_y = (frame // source_columns) * cell
        destination_x = (output_index % output_columns) * cell
        destination_y = (output_index // output_columns) * cell
        frame_data = bytearray()
        for row_index in range(cell):
            row = source_rows[source_y + row_index]
            pixels = row[source_x * 4 : (source_x + cell) * 4]
            frame_data.extend(pixels)
            target = output_rows[destination_y + row_index]
            target[destination_x * 4 : (destination_x + cell) * 4] = pixels
        frame_records.append(
            {
                "source_frame": frame,
                "source_pointer": int(cel["pointer"]),
                "native_ticks": int(cel["ticks"]),
                "source_rect": [source_x, source_y, cell, cell],
                "output_rect": [destination_x, destination_y, cell, cell],
                "rgba_sha256": sha256(bytes(frame_data)),
            }
        )

    rows = [bytes(row) for row in output_rows]
    encoded = encode_rgba_png(output_width, output_height, rows)
    manifest_base = {
        "format": 1,
        "source": {
            "png": SOURCE_RELATIVE.as_posix(),
            "png_sha256": sha256(source_bytes),
            "json": JSON_RELATIVE.as_posix(),
            "json_sha256": sha256(json_bytes),
            "species": int(metadata["species"]),
            "animation_entry": ANIMATION_ENTRY,
            "decomp": (DECOMP_RELATIVE / "create_randomized_offset_object.c").as_posix(),
            "trail_decomp": (DECOMP_RELATIVE / "draw_randomized_shaded_polylines.c").as_posix(),
        },
        "timing": {
            "ticks_per_frame": [int(cel["ticks"]) for cel in cels],
            "frame_count": len(cels),
            "total_ticks": sum(int(cel["ticks"]) for cel in cels),
        },
        "layout": {
            "cell_size": cell,
            "columns": output_columns,
            "rows": output_rows_count,
            "width": output_width,
            "height": output_height,
        },
        "frames": frame_records,
        "generated_png_sha256": sha256(encoded),
    }
    return encoded, manifest_base


def compare_pixels(expected_png: bytes, actual_png: bytes) -> tuple[int, int, int]:
    expected_width, expected_height, expected_rows = decode_rgba_png(expected_png, "extração esperada")
    actual_width, actual_height, actual_rows = decode_rgba_png(actual_png, "asset instalado")
    if (actual_width, actual_height) != (expected_width, expected_height):
        return -1, expected_width, expected_height
    differences = 0
    for expected_row, actual_row in zip(expected_rows, actual_rows):
        for offset in range(0, len(expected_row), 4):
            if expected_row[offset : offset + 4] != actual_row[offset : offset + 4]:
                differences += 1
    return differences, expected_width, expected_height


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="não reescreve o asset; compara todos os pixels RGBA")
    args = parser.parse_args()

    project_root = Path(__file__).resolve().parents[1]
    asset_path = project_root / ASSET_RELATIVE
    report_path = project_root / REPORT_RELATIVE
    generated_png, report = extract(project_root)

    if args.check:
        if not asset_path.is_file():
            print(f"Asset instalado ausente: {asset_path}", file=sys.stderr)
            return 1
        differences, width, height = compare_pixels(generated_png, asset_path.read_bytes())
        if differences != 0:
            print(f"Falha: {differences} pixels diferem (ou dimensões não coincidem) em {width}×{height}.", file=sys.stderr)
            return 1
    else:
        asset_path.parent.mkdir(parents=True, exist_ok=True)
        asset_path.write_bytes(generated_png)

    installed = asset_path.read_bytes()
    report["asset"] = {
        "path": ASSET_RELATIVE.as_posix(),
        "sha256": sha256(installed),
        "pixel_match": True,
        "pixel_differences": 0,
    }
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    operation = "check" if args.check else "extract"
    print(f"Golem animation 0x3F: {operation} PASS; 16 frames, 32 native ticks, 0 pixel differences.")
    print(f"Report: {report_path.relative_to(project_root)}")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (KeyError, OSError, ValueError, zlib.error) as error:
        print(f"Erro: {error}", file=sys.stderr)
        raise SystemExit(1)
