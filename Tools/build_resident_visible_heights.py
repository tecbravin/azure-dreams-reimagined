#!/usr/bin/env python3
"""Measure per-frame opaque top rows for town resident atlases.

Only scans resident JSON and their matching local PNG/DXT5 texture data. PNG
filter reversal and BC3 alpha extraction use the standard library so this can
run offline on the project machine without Pillow or Unity.
"""
from pathlib import Path
import argparse
import gzip
import json
import re
import shutil
import struct
import sys
import zlib

PROJECT = Path(__file__).resolve().parents[1]
ASSETS = PROJECT / "Assets"
RES = ASSETS / "AzureDreams/Resources"
BASE = RES / "BaseGameData"
STREAM = ASSETS / "StreamingAssets/HdArt"
BACKUP = PROJECT / "Validation/PerformanceAdditional/Height/Before"
TOP_FIELD = "frameOpaqueTopPixels"
THRESHOLD = 16


def png_alpha_rows(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not PNG")
    pos, compressed = 8, bytearray()
    width = height = channels = None
    palette_alpha = None
    while pos < len(data):
        length = int.from_bytes(data[pos:pos + 4], "big")
        kind = data[pos + 4:pos + 8]
        block = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if kind == b"IHDR":
            width, height, depth, color, comp, filt, interlace = struct.unpack(">IIBBBBB", block)
            if (depth != 8 and not (color == 3 and depth in (1, 2, 4))) or interlace or color not in (2, 3, 6) or comp or filt:
                raise ValueError(f"unsupported PNG layout color/depth/interlace={color}/{depth}/{interlace}")
            channels = 4 if color == 6 else 3 if color == 2 else 1
        elif kind == b"PLTE":
            palette_alpha = bytearray([255]) * (len(block) // 3)
        elif kind == b"tRNS":
            if palette_alpha is not None:
                palette_alpha[:len(block)] = block
        elif kind == b"IDAT":
            compressed.extend(block)
        elif kind == b"IEND":
            break
    if width is None:
        raise ValueError("PNG has no IHDR")
    raw = zlib.decompress(compressed)
    stride = (width * channels * depth + 7) // 8
    bpp = max(1, (channels * depth + 7) // 8)
    prev = bytearray(stride)
    rows = []
    off = 0
    for _ in range(height):
        ft = raw[off]
        off += 1
        scan = bytearray(raw[off:off + stride])
        off += stride
        for i in range(stride):
            left = scan[i - bpp] if i >= bpp else 0
            up = prev[i]
            upper_left = prev[i - bpp] if i >= bpp else 0
            if ft == 1:
                scan[i] = (scan[i] + left) & 255
            elif ft == 2:
                scan[i] = (scan[i] + up) & 255
            elif ft == 3:
                scan[i] = (scan[i] + (left + up) // 2) & 255
            elif ft == 4:
                p = left + up - upper_left
                pa, pb, pc = abs(p - left), abs(p - up), abs(p - upper_left)
                predictor = left if pa <= pb and pa <= pc else up if pb <= pc else upper_left
                scan[i] = (scan[i] + predictor) & 255
            elif ft != 0:
                raise ValueError(f"unknown PNG filter {ft}")
        rows.append(scan if channels in (1, 4) else None)
        prev = scan
    return width, height, channels, depth, rows, palette_alpha


def _unpack_alpha_block(block):
    a0, a1 = block[0], block[1]
    bits = int.from_bytes(block[2:8], "little")
    if a0 > a1:
        table = [a0, a1] + [((7 - i) * a0 + i * a1) // 7 for i in range(1, 7)]
    else:
        table = [a0, a1] + [((5 - i) * a0 + i * a1) // 5 for i in range(1, 5)] + [0, 255]
    return [table[(bits >> (3 * i)) & 7] for i in range(16)]


def _mip_chain_size(width, height):
    total = 0
    while True:
        total += ((width + 3) // 4) * ((height + 3) // 4) * 16
        if width == 1 and height == 1:
            return total
        width, height = max(1, width // 2), max(1, height // 2)


def dxt5_alpha_rows(data, width, min_height, cell):
    # Both packaged resident banks and streamed .dxt5z files are gzip-wrapped
    # mip chains of raw DXT5 blocks. Also accept DDS for reproducibility.
    if data[:2] == b"\x1f\x8b":
        data = gzip.decompress(data)
    elif data[:2] == b"\x78\x9c":
        data = zlib.decompress(data)
    if data[:4] == b"DDS ":
        dds_h, dds_w = struct.unpack_from("<II", data, 12)
        if dds_w != width or dds_h < min_height:
            raise ValueError(f"DDS dimensions {dds_w}x{dds_h} do not cover expected width/frames {width}x{min_height}")
        if data[84:88] != b"DXT5":
            raise ValueError(f"expected DXT5 DDS, got {data[84:88]!r}")
        height = dds_h
        data = data[128:]
    else:
        # Raw Unity resident banks contain a full DXT5 mip chain and no
        # dimension header. Atlas height is recoverable from its byte length;
        # generated resident sheets are cell-aligned, often padded with
        # transparent rows to a square. Never infer only from frameCount.
        matches = [h for h in range(min_height, max(width, min_height) + cell, cell)
                   if _mip_chain_size(width, h) == len(data)]
        if len(matches) == 1:
            height = matches[0]
        else:
            candidates = [h for h in range(min_height, max(width, min_height) + cell, cell)
                          if ((width + 3) // 4) * ((h + 3) // 4) * 16 == len(data)]
            if len(candidates) == 1:
                height = candidates[0]  # base-level-only bank
            else:
                raise ValueError(f"cannot infer cell-aligned DXT5 atlas height (payload={len(data)}, width={width}, minimum={min_height})")

    blocks_x, blocks_y = (width + 3) // 4, (height + 3) // 4
    base_size = blocks_x * blocks_y * 16
    if len(data) < base_size:
        raise ValueError(f"truncated DXT5 base mip: {len(data)} < {base_size}")

    if cell % 4:
        raise ValueError(f"DXT5 cellSize {cell} is not aligned to 4-pixel blocks")
    # Keep a 4-bit x-occupancy mask per block-row: exact row occupancy at
    # quarter the storage cost of a full alpha bitmap.
    rows = [bytearray(blocks_x) for _ in range(height)]
    off = 0
    for by in range(blocks_y):
        for bx in range(blocks_x):
            alphas = _unpack_alpha_block(data[off:off + 16])
            off += 16
            for py in range(4):
                y = by * 4 + py
                if y >= height:
                    continue
                base = py * 4
                mask = 0
                for px in range(4):
                    if bx * 4 + px < width and alphas[base + px] > THRESHOLD:
                        mask |= 1 << px
                rows[y][bx] = mask
    return rows


def measure_frames(rows, cell, columns, count, bottom_up=False, block_rows=False):
    result = []
    width, height = len(rows[0]) * (4 if block_rows else 1), len(rows)
    if width != cell * columns:
        raise ValueError(f"sheet width {width} != cellSize*columns {cell * columns}")
    need_h = ((count + columns - 1) // columns) * cell
    if height < need_h:
        raise ValueError(f"sheet height {height} < required {need_h}")
    for frame in range(count):
        x0 = (frame % columns) * cell
        frame_row = frame // columns
        y0 = height - (frame_row + 1) * cell if bottom_up else frame_row * cell
        top = 0
        scan = range(cell - 1, -1, -1) if bottom_up else range(cell)
        for dy in scan:
            row = rows[y0 + dy]
            present = any(row[x0 // 4:(x0 + cell) // 4]) if block_rows else any(row[x0:x0 + cell])
            if present:
                top = dy + 1 if bottom_up else cell - dy
                break
        result.append(top)
    return result


def png_heights(path, cell, columns, count):
    w, h, channels, depth, rows, palette_alpha = png_alpha_rows(path.read_bytes())
    if w != cell * columns:
        raise ValueError(f"PNG width {w} != cellSize*columns {cell * columns}")
    # RGB PNGs have no alpha, therefore every pixel is opaque.
    if channels == 3:
        opaque = [bytearray([1]) * w for _ in range(h)]
        return measure_frames(opaque, cell, columns, count)
    alpha_rows = []
    for row in rows:
        if channels == 4:
            alpha_rows.append(bytearray(1 if row[x * 4 + 3] > THRESHOLD else 0 for x in range(w)))
        elif palette_alpha is None:
            alpha_rows.append(bytearray([1]) * w)
        elif depth == 8:
            alpha_rows.append(bytearray(1 if palette_alpha[index] > THRESHOLD else 0 for index in row))
        else:
            shift = 8 - depth
            mask = (1 << depth) - 1
            indices = ((row[x * depth // 8] >> (shift - (x * depth % 8))) & mask for x in range(w))
            alpha_rows.append(bytearray(1 if palette_alpha[index] > THRESHOLD else 0 for index in indices))
    return measure_frames(alpha_rows, cell, columns, count)


def dxt5_heights(path, cell, columns, count):
    width = cell * columns
    min_height = ((count + columns - 1) // columns) * cell
    if path.suffix == '.bytes' and 'Residents' in path.parts:
        import pack_resident_atlases
        pack_resident_atlases.require_grid(path.relative_to(pack_resident_atlases.BLOBS).with_suffix('').as_posix())
    rows = dxt5_alpha_rows(path.read_bytes(), width, min_height, cell)
    return measure_frames(rows, cell, columns, count, bottom_up=True, block_rows=True)


def source_for(json_path, hd):
    root = RES / ("Reimagined/Town/Residents" if hd else "Town/Residents")
    rel = json_path.relative_to(root).with_suffix("")
    if hd:
        candidates = [
            (BASE / "Town/Residents" / rel).with_suffix(".bytes"),
            (STREAM / "Town/Residents" / rel).with_suffix(".dxt5z"),
        ]
        for path in candidates:
            if path.is_file():
                return path, "dxt5"
    else:
        png = (RES / "Town/Residents" / rel).with_suffix(".png")
        if png.is_file():
            return png, "png"
    return None, None


def _insert_field_preserving_text(path, key, values):
    text = path.read_text(encoding="utf-8-sig")
    parsed = json.loads(text)
    if not isinstance(parsed, dict):
        raise ValueError("resident metadata root must be an object")
    if parsed.get(key) == values:
        return False
    # Replace just this generated numeric array if it already exists, keeping
    # every unrelated JSON byte and avoiding duplicate keys.
    encoded = json.dumps(values, separators=(",", ":"))
    existing = re.search(r'("' + re.escape(key) + r'"\s*:\s*)\[[^\]]*\]', text)
    if existing:
        updated = text[:existing.start(1)] + existing.group(1) + encoded + text[existing.end():]
        path.write_text(updated, encoding="utf-8", newline="")
        return True
    end = text.rfind("}")
    if end < 0:
        raise ValueError("JSON object closing brace not found")
    prefix = text[:end]
    trimmed = prefix.rstrip()
    close_ws = prefix[len(trimmed):]
    if not trimmed:
        raise ValueError("empty JSON object unexpectedly has no opening brace")
    comma = "" if trimmed.endswith("{") else ","
    newline = "\r\n" if "\r\n" in text else "\n"
    close_indent = re.search(r"(?:^|\n)([ \t]*)$", close_ws)
    root_indent = close_indent.group(1) if close_indent else ""
    # Infer top-level property indent where possible; default to two spaces.
    key_match = re.search(r"(?:^|\n)([ \t]*)\"[^\"\n]+\"\s*:", text)
    prop_indent = key_match.group(1) if key_match else "  "
    # Existing pretty JSON may have an indented close brace. Preserve that and
    # all original text/fields, adding just one property before the final brace.
    insertion = f"{comma}{newline}{prop_indent}{json.dumps(key)}: {encoded}{newline}{root_indent}"
    path.write_text(trimmed + insertion + text[end:], encoding="utf-8", newline="")
    return True


def copy_backup(path):
    rel = path.relative_to(ASSETS)
    target = BACKUP / rel
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.exists():
        shutil.copy2(path, target)
    meta = path.with_suffix(path.suffix + ".meta")
    if meta.is_file():
        backup_meta = target.with_suffix(target.suffix + ".meta")
        if not backup_meta.exists():
            shutil.copy2(meta, backup_meta)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="compare metadata without writing")
    parser.add_argument("--dry-run", action="store_true", help="measure and report without writing")
    args = parser.parse_args()
    reports, errors = [], []
    for hd, folder in ((False, RES / "Town/Residents"), (True, RES / "Reimagined/Town/Residents")):
        for json_path in sorted(folder.rglob("*.json")):
            try:
                data = json.loads(json_path.read_text(encoding="utf-8-sig"))
                cell, columns, count = int(data["cellSize"]), int(data["columns"]), int(data["frameCount"])
                if cell <= 0 or columns <= 0 or count < 0:
                    raise ValueError(f"invalid cell/columns/frameCount {cell}/{columns}/{count}")
                src, kind = source_for(json_path, hd)
                if src is None:
                    reports.append((json_path, "SKIP", "matching local atlas missing"))
                    continue
                try:
                    heights = png_heights(src, cell, columns, count) if kind == "png" else dxt5_heights(src, cell, columns, count)
                except ValueError as ex:
                    if "cannot infer cell-aligned DXT5 atlas height" in str(ex):
                        reports.append((json_path, "SKIP", f"unsupported resident DXT payload ({src.name}): {ex}"))
                        continue
                    raise
                if len(heights) != count:
                    raise ValueError(f"measured {len(heights)} values for {count} frames")
                current = data.get(TOP_FIELD)
                if args.check:
                    if current != heights:
                        errors.append(f"{json_path}: metadata differs from alpha scan")
                        reports.append((json_path, "MISMATCH", f"{count} frames"))
                    else:
                        reports.append((json_path, "CHECK", f"{count} frames"))
                    continue
                if current == heights:
                    reports.append((json_path, "SAME", f"{count} frames"))
                    continue
                if not args.dry_run:
                    copy_backup(json_path)
                    _insert_field_preserving_text(json_path, TOP_FIELD, heights)
                reports.append((json_path, "UPDATED", f"{count} frames from {src.name}"))
            except Exception as ex:
                errors.append(f"{json_path}: {type(ex).__name__}: {ex}")
    updated = sum(state == "UPDATED" for _, state, _ in reports)
    skipped = sum(state == "SKIP" for _, state, _ in reports)
    checked = sum(state == "CHECK" for _, state, _ in reports)
    mismatched = sum(state == "MISMATCH" for _, state, _ in reports)
    print(f"resident frame metadata: {len(reports)} JSON, {updated} needing update, {skipped} skipped, {checked} verified, {mismatched} mismatched")
    for path, state, detail in reports:
        if state in ("SKIP", "UPDATED", "MISMATCH"):
            print(f"{state} {path.relative_to(PROJECT)}: {detail}")
    for error in errors:
        print("ERROR", error)
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
