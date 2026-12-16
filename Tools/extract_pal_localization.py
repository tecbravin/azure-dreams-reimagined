"""Read official EN/FR/DE text from the local European PS1 disc image.

This tool is deliberately read-only with respect to the game assets. It extracts
the three region-specific TOWN event-bank-8 script streams and checks whether
existing EuropeanMenu strings occur in each retail executable. All records keep
their source file, file offset, raw bytes and decode notes for review.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path
from typing import Any

PROJECT = Path(__file__).resolve().parents[1]
WORKSPACE = PROJECT.parent
sys.path.insert(0, str(PROJECT / "Tools"))
from psx_disc import DiscImage  # noqa: E402

DEFAULT_DISC = WORKSPACE / "Azure Dreams (Europe) (En,Fr,De).bin"
DEFAULT_OUTPUT = PROJECT / "Validation" / "EuropeanPAL" / "report" / "extracted"

LANGUAGES = {
    "en": {"prefix": "E", "exe": "AZ_ENG.EXE"},
    "fr": {"prefix": "F", "exe": "AZ_FRA.EXE"},
    "de": {"prefix": "G", "exe": "AZ_GER.EXE"},
}

# Script banks begin with little-endian word 8 at 0x800-aligned offsets.
# There are 49 in each regional TOWN.BIN; the next aligned 8 or 9 header bounds
# a bank payload. Their order is stable across the three PAL languages.

# Byte widths from docs/guide/script.md. The special 0x1A width is the number
# of choices from the most recent menu. 0x0F's second operand is omitted for
# actor 0, as specified by the decompilation guide.
FIXED_OPERANDS = {
    0x05: 1, 0x09: 1, 0x0C: 2, 0x0D: 2, 0x12: 2, 0x13: 2,
    0x15: 4, 0x17: 4, 0x18: 6, 0x19: 1, 0x1C: 2, 0x1D: 8, 0x1E: 2,
    0x24: 1, 0x25: 1, 0x26: 1, 0x27: 2, 0x2A: 1, 0x2B: 6,
    0x2C: 1, 0x2E: 1, 0x2F: 5, 0x31: 1, 0x32: 1, 0x33: 2,
    0x34: 5, 0x35: 2, 0x36: 6, 0x37: 2, 0x38: 1, 0x39: 2,
    0x3A: 6, 0x3B: 2, 0x3C: 2, 0x3D: 2, 0x3E: 5, 0x3F: 5,
    0x40: 5, 0x41: 5, 0x42: 5, 0x43: 5, 0x44: 2, 0x45: 5,
    0x46: 6, 0x47: 6, 0x48: 1, 0x49: 2, 0x4A: 2, 0x4B: 1,
    0x4C: 4, 0x4D: 6, 0x4E: 6, 0x4F: 6, 0x50: 6, 0x53: 2,
    0x54: 1, 0x57: 1,
}
NO_OPERAND = {
    0x01, 0x02, 0x03, 0x04, 0x06, 0x07, 0x08, 0x0A, 0x0B,
    0x0E, 0x10, 0x11, 0x14, 0x16, 0x1A, 0x1B, 0x1F, 0x20,
    0x21, 0x22, 0x23, 0x28, 0x29, 0x2D, 0x30, 0x51, 0x52,
    0x55, 0x56,
}
TEXT_LEADS = tuple(range(0x81, 0xA0)) + tuple(range(0xE0, 0xFD))


def decode_glyph(raw: bytes) -> str:
    """Decode one Shift-JIS glyph and remap PAL F0xx Latin-1 accents."""
    value = raw.decode("cp932")
    if len(value) == 1 and 0xE000 <= ord(value) <= 0xE0FF:
        latin = ord(value) - 0xDF9F
        if 0xA0 <= latin <= 0xFF:
            return chr(latin)
    return value


def decode_text_bytes(raw: bytes) -> str:
    """Decode text payload bytes while preserving variables and line breaks."""
    output: list[str] = []
    i = 0
    while i < len(raw):
        value = raw[i]
        if value == 0x0A:
            output.append("\n")
            i += 1
        elif value == 0xFD and i + 1 < len(raw):
            output.append("{v" + str(raw[i + 1]) + "}")
            i += 2
        elif value == 0xFE and i + 1 < len(raw):
            output.append("{name}" if raw[i + 1] == 0 else "{message:" + str(raw[i + 1]) + "}")
            i += 2
        elif value == 0xFF and i + 4 < len(raw):
            address = int.from_bytes(raw[i + 1:i + 5], "little")
            output.append("{string@" + hex(address) + "}")
            i += 5
        elif value in TEXT_LEADS and i + 1 < len(raw):
            try:
                output.append(decode_glyph(raw[i:i + 2]))
            except UnicodeDecodeError:
                output.append("{glyph:" + raw[i:i + 2].hex() + "}")
            i += 2
        else:
            output.append("{byte:" + format(value, "02x") + "}")
            i += 1
    return "".join(output)


def extract_bank(data: bytes, bank: dict[str, Any], language: str) -> dict[str, Any]:
    start, end = int(bank["start"]), int(bank["end"])
    if end > len(data) or start + 4 > end:
        raise ValueError(f"{language}: bank-8 range outside TOWN.BIN")
    block_id = int.from_bytes(data[start:start + 4], "little")
    if block_id != 8:
        raise ValueError(f"{language}: expected block header 8 at {start:#x}, got {block_id}")

    cursor = start + 4
    text_start: int | None = None
    text = bytearray()
    speaker: int | None = None
    pages: list[dict[str, Any]] = []
    ops: list[tuple[str, str]] = []
    page_index = -1
    unknown: list[dict[str, Any]] = []
    last_choice_count = 0

    def flush() -> None:
        nonlocal text_start, text
        if text:
            raw = bytes(text)
            decoded = decode_text_bytes(raw).strip()
            decoded = __import__("unicodedata").normalize("NFKC", decoded)
            if decoded:
                pages.append({
                    "index": page_index,
                    "speaker_id": speaker,
                    "file": bank["path"],
                    "file_offset": hex(text_start if text_start is not None else cursor),
                    "raw_hex": raw.hex(" "),
                    "text": decoded,
                })
                ops.append(("TEXT", str(len(pages) - 1)))
        text_start = None
        text = bytearray()

    def add_opcode(opcode: int, args: bytes = b"") -> None:
        # Strip relocated code/data addresses. Retain values that distinguish
        # control flow, speakers, flags, and choice counts across languages.
        if opcode in (0x15, 0x17, 0x4C, 0x1A):
            args = b""
        elif opcode in (0x18, 0x2B):
            args = args[:2]
        elif opcode in (0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43):
            args = args[:1]
        elif opcode in (0x34, 0x45) and len(args) == 5 and args[-1] == 0x80:
            args = args[:1]
        elif opcode in (0x36, 0x46, 0x47, 0x3A, 0x4D, 0x4E, 0x4F, 0x50):
            args = args[:2]
        ops.append((hex(opcode), args.hex()))

    while cursor < end:
        value = data[cursor]
        if value == 0x00:
            flush()
            cursor += 1
            continue
        if value >= 0x80 and value not in TEXT_LEADS and value not in (0xFD, 0xFE, 0xFF):
            unknown.append({"offset": hex(cursor), "byte": hex(value), "reason": "invalid byte; likely bank padding"})
            ops.append(("INVALID", hex(value)))
            cursor += 1
            continue
        if 0x59 <= value <= 0x7F:
            unknown.append({"offset": hex(cursor), "byte": hex(value), "reason": "outside script opcode table; likely bank padding"})
            ops.append(("INVALID", hex(value)))
            cursor += 1
            continue
        if value in TEXT_LEADS:
            if text_start is None:
                text_start = cursor
            if cursor + 1 >= end:
                unknown.append({"offset": hex(cursor), "byte": hex(value), "reason": "truncated glyph"})
                break
            text.extend(data[cursor:cursor + 2])
            cursor += 2
            continue
        if value in (0xFD, 0xFE):
            if text_start is None:
                text_start = cursor
            text.extend(data[cursor:cursor + 2])
            cursor += 2
            continue
        if value == 0xFF:
            if text_start is None:
                text_start = cursor
            text.extend(data[cursor:cursor + 5])
            cursor += 5
            continue
        if value == 0x0A:
            if text_start is None:
                text_start = cursor
            text.append(value)
            cursor += 1
            continue

        # Positive bytes are opcodes, so flush text before interpreting one.
        flush()
        opcode_offset = cursor
        if value == 0x57:
            if cursor + 1 >= end:
                unknown.append({"offset": hex(cursor), "opcode": hex(value), "reason": "missing speaker"})
                break
            page_index += 1
            speaker = data[cursor + 1]
            add_opcode(value, bytes((speaker,)))
            cursor += 2
            continue
        if value == 0x0F:
            if cursor + 1 >= end:
                unknown.append({"offset": hex(cursor), "opcode": hex(value), "reason": "missing actor"})
                break
            actor = data[cursor + 1]
            width = 1 if actor == 0 else 2
            args = data[cursor + 1:cursor + 1 + width]
            add_opcode(value, args)
            cursor += 1 + width
            continue
        if value == 0x1A:
            width = last_choice_count * 4
            add_opcode(value, data[cursor + 1:cursor + 1 + width])
            cursor += 1 + width
            continue
        if value in (0x19, 0x2A, 0x2C):
            if cursor + 1 >= end:
                unknown.append({"offset": hex(cursor), "opcode": hex(value), "reason": "missing choice count"})
                break
            last_choice_count = data[cursor + 1]
            add_opcode(value, bytes((last_choice_count,)))
            cursor += 2
            continue
        if value in NO_OPERAND:
            add_opcode(value)
            cursor += 1
            continue
        width = FIXED_OPERANDS.get(value)
        if width is None:
            unknown.append({"offset": hex(opcode_offset), "opcode": hex(value), "reason": "unknown byte in script bank"})
            # One byte advance keeps diagnostics bounded while allowing recovery.
            ops.append(("INVALID", hex(value)))
            cursor += 1
        else:
            args = data[cursor + 1:cursor + 1 + width]
            add_opcode(value, args)
            cursor += 1 + width
        if cursor > end:
            unknown.append({"offset": hex(opcode_offset), "opcode": hex(value), "reason": "operands exceed bank"})
            cursor = end

    flush()
    return {
        "language": language,
        "file": bank["path"],
        "bank_id": block_id,
        "start": hex(start),
        "end": hex(end),
        "bytes": end - start,
        "pages": pages,
        "text_run_count": len(pages),
        "page_marker_count": page_index + 1,
        "ops": ops,
        "unknown_opcodes": unknown,
    }


def align_text_clusters(english: dict[str, Any], localized: dict[str, Any]) -> dict[str, Any]:
    """Pair text runs only inside structurally identical opcode boundaries."""
    from difflib import SequenceMatcher

    def non_text_stream(bank: dict[str, Any]) -> tuple[list[tuple[str, str]], list[list[int]]]:
        stream: list[tuple[str, str]] = []
        gaps: list[list[int]] = [[]]
        for kind, payload in bank["ops"]:
            if kind == "TEXT":
                gaps[-1].append(int(payload))
            else:
                stream.append((kind, payload))
                gaps.append([])
        return stream, gaps

    source_ops, source_gaps = non_text_stream(english)
    target_ops, target_gaps = non_text_stream(localized)
    matcher = SequenceMatcher(None, source_ops, target_ops, autojunk=False)
    pairs: list[dict[str, Any]] = []
    for tag, a0, a1, b0, b1 in matcher.get_opcodes():
        if tag != "equal":
            continue
        for offset in range(a1 - a0):
            ai, bi = a0 + offset, b0 + offset
            left_ids, right_ids = source_gaps[ai], target_gaps[bi]
            if not left_ids or len(left_ids) != len(right_ids):
                continue
            left_rows = [english["pages"][i] for i in left_ids]
            right_rows = [localized["pages"][i] for i in right_ids]
            if any(a["speaker_id"] != b["speaker_id"] for a, b in zip(left_rows, right_rows)):
                continue
            pairs.append({
                "anchor_opcode": source_ops[ai],
                "english_text_runs": left_rows,
                "localized_text_runs": right_rows,
                "pairing": "between-identical-opcode-anchors-and-equal-speaker-ids",
                "confidence": "structural candidate; review language semantics before importing",
            })
    return {
        "source_nontext_ops": len(source_ops),
        "localized_nontext_ops": len(target_ops),
        "opcode_similarity": round(matcher.ratio(), 5),
        "structurally_paired_text_groups": len(pairs),
        "pairs": pairs,
    }


def encode_pal_text(text: str) -> bytes | None:
    """Encode normalized game text for exact byte searching in PAL resources."""
    encoded = bytearray()
    try:
        for char in text:
            code = ord(char)
            if char == " ":
                encoded.extend(b"\x81\x40")
            elif char == "\n":
                encoded.append(0x0A)
            elif 0x21 <= code <= 0x7E:
                encoded.extend(chr(code + 0xFEE0).encode("cp932"))
            elif 0xA0 <= code <= 0xFF:
                encoded.extend((0xF0, code - 0x20))
            elif char in ("–", "−"):
                encoded.extend(b"\x81\x7C")
            else:
                return None
    except UnicodeEncodeError:
        return None
    return bytes(encoded)


def find_all(data: bytes, needle: bytes) -> list[int]:
    found: list[int] = []
    cursor = 0
    while True:
        cursor = data.find(needle, cursor)
        if cursor < 0:
            return found
        found.append(cursor)
        cursor += max(1, len(needle))


def discover_event_banks(data: bytes, path: str) -> list[dict[str, Any]]:
    """Find aligned script headers and stop at the next script or MIPS module."""
    starts = [offset for offset in range(0, len(data) - 8, 0x800) if data[offset:offset + 4] == b"\x08\0\0\0"]
    boundaries = [
        offset for offset in range(0, len(data) - 8, 0x800)
        if data[offset:offset + 4] in (b"\x08\0\0\0", b"\x09\0\0\0")
        or data[offset + 4:offset + 8] == b"\x07\x07\x07\x4c"
    ]
    banks: list[dict[str, Any]] = []
    for order, start in enumerate(starts):
        end = min([offset for offset in boundaries if offset > start] + [len(data), start + 0x20000])
        end_id = int.from_bytes(data[end:end + 4], "little") if end + 4 <= len(data) else None
        banks.append({
            "path": path,
            "start": start,
            "end": end,
            "bank_ordinal": order + 1,
            "next_header_id": end_id,
        })
    return banks


def menu_audit(disc: DiscImage, catalog_path: Path) -> dict[str, Any]:
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    entries = catalog.get("entries", [])
    executables = {lang: disc.read_file(spec["exe"])[0] for lang, spec in LANGUAGES.items()}
    verified: list[dict[str, Any]] = []
    unverified: list[dict[str, Any]] = []
    per_language = {lang: 0 for lang in LANGUAGES}

    for index, entry in enumerate(entries):
        hit_row: dict[str, Any] = {"catalog_index": index, "en": entry.get("en", "")}
        encodings = {lang: encode_pal_text(entry.get(lang, "")) for lang in LANGUAGES}
        hits = {
            lang: (find_all(executables[lang], encoded) if encoded is not None else [])
            for lang, encoded in encodings.items()
        }
        hit_row["matches"] = {
            lang: {"file": LANGUAGES[lang]["exe"], "offsets": [hex(x) for x in offsets]}
            for lang, offsets in hits.items()
        }
        hit_row["exact_all_languages"] = all(hits[lang] for lang in LANGUAGES)
        hit_row["unencodable_languages"] = [lang for lang, data in encodings.items() if data is None]
        for lang in LANGUAGES:
            if hits[lang]:
                per_language[lang] += 1
        (verified if hit_row["exact_all_languages"] else unverified).append(hit_row)

    return {
        "source": "local Europe PAL disc image; AZ_ENG.EXE / AZ_FRA.EXE / AZ_GER.EXE",
        "catalog": str(catalog_path.relative_to(PROJECT)).replace("\\", "/"),
        "entry_count": len(entries),
        "exact_occurrences_per_language": per_language,
        "exact_all_language_pairs": len(verified),
        "verified_entries": verified,
        "unverified_entries": unverified,
        "method": "Exact fullwidth Shift-JIS byte search; PAL F0xx Latin-1 glyphs encoded as F0 (codepoint-0x20). A hit confirms the phrase occurs in that language's retail EXE; it does not prove all three hits share a UI slot when the text is short/common.",
        "limits": [
            "Menu strings absent from the retail EXEs may be remake-only or use a different spacing/punctuation/control sequence.",
            "The report does not treat a missing exact hit as proof that the official translation is absent.",
            "Event-bank dialogue is separately extracted with source offsets and numeric speaker IDs; speaker names are not inferred from the ID here.",
        ],
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--disc", type=Path, default=DEFAULT_DISC, help="local Europe PAL .bin image")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT, help="report output folder")
    args = parser.parse_args()
    if not args.disc.is_file():
        raise FileNotFoundError(f"PAL disc image not found: {args.disc}")

    args.output.mkdir(parents=True, exist_ok=True)
    disc = DiscImage(args.disc)
    banks_by_language: dict[str, list[dict[str, Any]]] = {}
    disc_manifest: list[dict[str, Any]] = []
    for lang, language in LANGUAGES.items():
        town_path = language["prefix"] + "TOWN/TOWN.BIN"
        raw, record = disc.read_file(town_path)
        digest = hashlib.sha256(raw).hexdigest()
        bank_ranges = discover_event_banks(raw, town_path)
        banks_by_language[lang] = []
        for bank in bank_ranges:
            banks_by_language[lang].append({
                "file": bank["path"],
                "start": hex(bank["start"]),
                "end": hex(bank["end"]),
                "bytes": bank["end"] - bank["start"],
                "bank_id": 8,
                "next_header_id": bank["next_header_id"],
                "bank_ordinal": bank["bank_ordinal"],
                "sha256": hashlib.sha256(raw[bank["start"]:bank["end"]]).hexdigest(),
            })
        disc_manifest.append({
            "language": lang,
            "file": town_path,
            "lba": record["lba"],
            "bytes": record["bytes"],
            "sha256": digest,
            "event_banks": len(bank_ranges),
            "bank_offsets": [hex(bank["start"]) for bank in bank_ranges],
        })

    bank_counts = {lang: len(banks) for lang, banks in banks_by_language.items()}
    if len(set(bank_counts.values())) != 1:
        raise ValueError(f"Regional TOWN banks differ in count: {bank_counts}")
    banks_out = []
    for bank_index in range(next(iter(bank_counts.values()))):
        regional = {}
        for lang in LANGUAGES:
            bank = banks_by_language[lang][bank_index]
            regional[lang] = {
                "file": bank["file"],
                "start": bank["start"],
                "end": bank["end"],
                "bytes": bank["bytes"],
                "bank_id": bank["bank_id"],
                "next_header_id": bank["next_header_id"],
                "sha256": bank["sha256"],
            }
        banks_out.append({"bank_ordinal": bank_index + 1, "languages": regional})
    event_banks_report = {
        "source": "European PAL TOWN.BIN; each 0x800-aligned block with header word 8, bounded by the next header 8/9 or the MIPS-module magic 0x4C070707",
        "bank_count_per_language": bank_counts,
        "alignment_note": "Regional banks are grouped by ordered header occurrence only. Detailed EN/FR/DE text groups and opcode-anchor proofs are emitted by Tools/align_pal_dialogues.py; never align global text-run ordinals directly.",
        "banks": banks_out,
    }
    (args.output / "town-event-banks.json").write_text(json.dumps(event_banks_report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    catalog_path = PROJECT / "Assets" / "AzureDreams" / "Resources" / "Localization" / "EuropeanMenu.json"
    audit = menu_audit(disc, catalog_path)
    (args.output / "european-menu-audit.json").write_text(json.dumps(audit, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    manifest = {
        "disc_path": str(args.disc),
        "disc_sha256": hashlib.sha256(args.disc.read_bytes()).hexdigest(),
        "extraction": "Mode2/2352 Form-1 sectors via Tools/psx_disc.py; no source assets or game files written",
        "resources": disc_manifest,
        "event_bank_counts": bank_counts,
        "menu_audit": {
            "catalog_entries": audit["entry_count"],
            "exact_hits_per_language": audit["exact_occurrences_per_language"],
            "exact_all_language_hits": audit["exact_all_language_pairs"],
        },
        "report_files": ["town-event-banks.json", "european-menu-audit.json"],
        "limits": "This compact manifest reports the 49 regional bank ranges and hashes. Detailed EN/FR/DE text groups and opcode-anchor proofs are in aligned-dialogues.json and all-anchored-triples.json generated by Tools/align_pal_dialogues.py.",
    }
    (args.output / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({k: manifest[k] for k in ("event_bank_counts", "menu_audit")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
