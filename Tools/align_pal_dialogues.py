"""Align PAL dialogue using homologous event banks and non-text VM anchors.

Reads the owner's disc locally. Only exact normalized English source matches
between corresponding opcode anchors become runtime candidates. Never zips the
whole text stream: localized page counts and byte offsets differ.
"""
import argparse
import difflib
import hashlib
import json
import re
import unicodedata
from collections import defaultdict
from pathlib import Path

from psx_disc import DiscImage
from extract_pal_localization import FIXED_OPERANDS, decode_glyph

PROJECT = Path(__file__).resolve().parents[1]
LAYOUT = {0x08, 0x0A, 0x0B, 0x11}
ADDRESS_ONLY = {0x15, 0x17, 0x4C, 0x1A}


def normalized(text):
    text = unicodedata.normalize("NFKC", text)
    text = text.translate(str.maketrans({"’": "'", "‘": "'", "“": '"', "”": '"', "−": "-", "–": "-", "…": "..."}))
    return re.sub(r"\s+", " ", text).strip()


def aliases(text):
    text = normalized(text)
    yield text.casefold()
    if text.startswith("[") and text.endswith("]"):
        inner = text[1:-1].strip()
        yield inner.casefold()
        yield inner.rstrip(".!?").casefold()


def read_bank(data, start, end):
    ops, groups, chunks, chars = [], {}, [], []
    pos, char_start, choices = start + 4, None, 0

    def flush_text():
        nonlocal chars, char_start
        if chars:
            text = "".join(chars).strip()
            if text:
                chunks.append({"text": text, "offset": hex(char_start), "end": hex(pos)})
        chars, char_start = [], None

    def flush_group():
        nonlocal chunks
        flush_text()
        if chunks:
            groups[len(ops) - 1] = chunks
            chunks = []

    while pos < end:
        at, op = pos, data[pos]
        pos += 1
        if 0x81 <= op <= 0x9F or 0xE0 <= op <= 0xFC:
            if pos >= end:
                break
            if char_start is None:
                char_start = at
            try:
                chars.append(unicodedata.normalize("NFKC", decode_glyph(data[at:pos + 1])))
            except UnicodeDecodeError:
                chars.append("{unknown-glyph}")
            pos += 1
        elif op in (0xFD, 0xFE):
            if pos >= end:
                break
            if char_start is None:
                char_start = at
            chars.append(("{name}" if data[pos] == 0 else "{message:%d}" % data[pos]) if op == 0xFE else "{v%d}" % data[pos])
            pos += 1
        elif op == 0xFF:
            if char_start is None:
                char_start = at
            chars.append("{indirect-string}")
            pos += 4
        elif op == 0x0A:
            if char_start is None:
                char_start = at
            chars.append("\n")
        elif op in LAYOUT or op == 0:
            flush_text()
        elif 1 <= op <= 0x58:
            flush_group()
            width = FIXED_OPERANDS.get(op, 0)
            if op == 0x0F:
                width = 1 if data[pos] == 0 else 2
            if op == 0x1A:
                width = choices * 4
            if op in (0x19, 0x2A, 0x2C):
                choices = data[pos]
            args = data[pos:pos + width]
            pos += width
            if op in ADDRESS_ONLY:
                args = b""
            elif op in (0x18, 0x2B):
                args = args[:2]
            elif op in range(0x3E, 0x44):
                args = args[:1]
            elif op in (0x34, 0x45) and len(args) == 5 and args[-1] == 0x80:
                args = args[:1]
            elif op in (0x36, 0x46, 0x47, 0x3A, 0x4D, 0x4E, 0x4F, 0x50):
                args = args[:2]
            ops.append((op, args.hex()))
        else:
            flush_group()
            # Preserve invalid bytes as barriers. No pair spanning one of
            # these uncertain/padding regions may qualify as an anchor.
            ops.append((-1, hex(op)))
    flush_group()
    return ops, groups


def bank_ranges(data):
    starts = [i for i in range(0, len(data) - 8, 0x800) if data[i:i + 4] == b"\x08\0\0\0"]
    boundaries = [i for i in range(0, len(data) - 8, 0x800)
                  if data[i:i + 4] in (b"\x08\0\0\0", b"\x09\0\0\0")
                  or data[i + 4:i + 8] == b"\x07\x07\x07\x4c"]
    return [(start, min([i for i in boundaries if i > start] + [len(data), start + 0x20000])) for start in starts]


def opcode_map(english, translated):
    matcher = difflib.SequenceMatcher(None, english, translated, autojunk=False)
    mapping, sizes = {}, {}
    for block in matcher.get_matching_blocks():
        if block.size < 8:
            continue
        for i in range(block.size):
            if english[block.a + i][0] != -1:
                mapping[block.a + i] = block.b + i
                sizes[block.a + i] = block.size
    return mapping, sizes


def export(disc_path, output):
    disc = DiscImage(disc_path)
    source_path = PROJECT / "Validation/SpanishLocalization/sources-final.json"
    if not source_path.exists():
        source_path = PROJECT / "Validation/SpanishLocalization/sources.json"
    sources = json.loads(source_path.read_text(encoding="utf8"))["entries"]
    by_key = defaultdict(list)
    for entry in sources:
        by_key[normalized(entry["english"]).casefold()].append(entry["english"])
    data, ranges, manifest = {}, {}, {}
    for lang, prefix in (("en", "E"), ("fr", "F"), ("de", "G")):
        filename = prefix + "TOWN/TOWN.BIN"
        raw, record = disc.read_file(filename)
        data[lang], ranges[lang] = raw, bank_ranges(raw)
        manifest[lang] = {"file": filename, "sha256": hashlib.sha256(raw).hexdigest(), "lba": record["lba"], "banks": len(ranges[lang])}
    if len({len(r) for r in ranges.values()}) != 1:
        raise ValueError("The three versions do not have the same event-bank count")
    town_bank_count = len(ranges["en"])
    datasets = {lang: [{"raw": data[lang], "file": manifest[lang]["file"], "domain": "TOWN"} for _ in ranges[lang]] for lang in data}
    # The resident VM's text-bearing routines do not have sector-aligned event
    # headers. This bounded region includes the Kewne tutorial and gift replies;
    # the same two-anchor matching rules still apply, with no ordinal page zip.
    for lang, filename in (("en", "AZ_ENG.EXE"), ("fr", "AZ_FRA.EXE"), ("de", "AZ_GER.EXE")):
        raw, record = disc.read_file(filename)
        ranges[lang].append((0x3E000 - 4, 0x46000))
        datasets[lang].append({"raw": raw, "file": filename, "domain": "resident-executable"})
        manifest[lang]["residentExecutable"] = {"file": filename, "sha256": hashlib.sha256(raw).hexdigest(), "lba": record["lba"], "region": ["0x3e000", "0x46000"]}
    # Native dialogue anchors: PAL EDUNGEON 0x7D4DB6 (Kewne attack
    # instructions) and 0x135EE74/0x135F051/0x135F3B8 (Beldo finale).
    # These streams have no sector-aligned event-bank header. Bounds include
    # surrounding script instructions, while matches still require both VM
    # anchors and exact source equality in all three localized resources.
    dungeon_windows = (("tower-dialogues", 0x7C8000, 0x7E8000),
                       ("beldo-encounter", 0x1272000, 0x127A000),
                       ("beldo-finale", 0x1358000, 0x1370000))
    for lang, prefix in (("en", "E"), ("fr", "F"), ("de", "G")):
        filename = prefix + "DUNGEON/DUNGEON.BIN"
        raw, record = disc.read_file(filename)
        manifest[lang]["dungeon"] = {"file": filename, "sha256": hashlib.sha256(raw).hexdigest(), "lba": record["lba"], "regions": [[name, hex(start), hex(end)] for name, start, end in dungeon_windows]}
        for domain, start, end in dungeon_windows:
            ranges[lang].append((start - 4, end))
            datasets[lang].append({"raw": raw, "file": filename, "domain": domain})
    candidates, stats = defaultdict(list), []
    all_triples = []
    for index in range(len(ranges["en"])):
        parsed = {lang: read_bank(datasets[lang][index]["raw"], *ranges[lang][index]) for lang in data}
        files = {lang: datasets[lang][index]["file"] for lang in data}
        domain = datasets["en"][index]["domain"]
        en_ops, en_groups = parsed["en"]
        maps = {lang: opcode_map(en_ops, parsed[lang][0]) for lang in ("fr", "de")}
        accepted = 0
        messages = []
        for group_ordinal, (previous, en_chunks) in enumerate(en_groups.items()):
            if previous < 0:
                continue
            local = {"en": en_chunks}
            anchors = {}
            for lang in ("fr", "de"):
                mapping, sizes = maps[lang]
                target = mapping.get(previous)
                if target is None or mapping.get(previous + 1) != target + 1:
                    break
                local[lang] = parsed[lang][1].get(target, [])
                anchors[lang] = {"previous_opcode": previous, "translated_opcode": target, "matching_run": sizes[previous]}
            if len(local) != 3 or any(not local[lang] for lang in local):
                continue
            speaker = next((args for op, args in reversed(en_ops[:previous + 1]) if op == 0x57), None)
            messages.append({"ordinal": group_ordinal, "speaker": speaker, "anchors": anchors, "native": {
                lang: {"text": "\n\n".join(chunk["text"] for chunk in local[lang]), "offset": local[lang][0]["offset"]}
                for lang in local}})
            triples = []
            # Equal sub-page counts are safe inside the two surrounding VM
            # anchors; differing counts qualify only as one complete message.
            if len({len(chunks) for chunks in local.values()}) == 1:
                triples.extend([{lang: local[lang][i] for lang in local} for i in range(len(en_chunks))])
            triples.append({lang: {"text": "\n\n".join(chunk["text"] for chunk in local[lang]), "offset": local[lang][0]["offset"]} for lang in local})
            for triple in triples:
                if any("{unknown-glyph}" in item["text"] or "{indirect-string}" in item["text"] for item in triple.values()):
                    continue
                item = {"bank_ordinal": index, "domain": domain, "files": files, "anchors": anchors, "native": triple}
                all_triples.append(item)
                for alias in aliases(triple["en"]["text"]):
                    for key in by_key.get(alias, []):
                        row = {"en": key, "fr": normalized(triple["fr"]["text"]), "de": normalized(triple["de"]["text"]), "proof": item}
                        if key.startswith("[") is False and triple["en"]["text"].strip().startswith("["):
                            row["fr"] = row["fr"].strip("[]")
                            row["de"] = row["de"].strip("[]")
                        if sorted(re.findall(r"\{[^{}]+\}", key)) != sorted(re.findall(r"\{[^{}]+\}", row["fr"])) or sorted(re.findall(r"\{[^{}]+\}", key)) != sorted(re.findall(r"\{[^{}]+\}", row["de"])):
                            continue
                        candidates[key].append(row)
                        accepted += 1
        # The remake sometimes presents several consecutive retail pages as
        # one line (Guy's birth scene, for example). Join only consecutive
        # anchored messages with the same native speaker; exact English source
        # equality remains mandatory. Never join across a missing interval.
        for first in range(len(messages)):
            for length in range(2, 5):
                sequence = messages[first:first + length]
                if len(sequence) != length or sequence[0]["speaker"] is None:
                    continue
                if any(message["speaker"] != sequence[0]["speaker"] or message["ordinal"] != sequence[0]["ordinal"] + i for i, message in enumerate(sequence)):
                    continue
                native = {lang: {"text": "\n\n".join(message["native"][lang]["text"] for message in sequence), "offsets": [message["native"][lang]["offset"] for message in sequence]} for lang in data}
                if any("{unknown-glyph}" in value["text"] or "{indirect-string}" in value["text"] for value in native.values()):
                    continue
                proof = {"bank_ordinal": index, "domain": domain, "files": files, "speaker": sequence[0]["speaker"], "consecutive_messages": length, "anchors": [message["anchors"] for message in sequence], "native": native}
                for alias in aliases(native["en"]["text"]):
                    for key in by_key.get(alias, []):
                        row = {"en": key, "fr": normalized(native["fr"]["text"]), "de": normalized(native["de"]["text"]), "proof": proof}
                        placeholders = sorted(re.findall(r"\{[^{}]+\}", key))
                        if all(sorted(re.findall(r"\{[^{}]+\}", row[lang])) == placeholders for lang in ("fr", "de")):
                            candidates[key].append(row)
                            accepted += 1
        stats.append({"ordinal": index, "domain": domain, "ranges": {lang: [hex(v) for v in ranges[lang][index]] for lang in ranges}, "ops": {lang: len(parsed[lang][0]) for lang in parsed}, "candidate_matches": accepted})
    entries, ambiguous, page_fragments = [], [], []
    source_context = {entry["english"]: entry for entry in sources}
    for key, rows in sorted(candidates.items()):
        values = {(r["fr"], r["de"]) for r in rows}
        if len(values) == 1:
            row = rows[0]
            result = {"en": key, "fr": row["fr"], "de": row["de"], "proof": row["proof"]}
            # A meal's localized page boundaries differ. Mapping a short
            # continuation such as "brightly." to a complete translated
            # sentence would repeat descriptions in the remake's page loop.
            contexts = source_context[key]["sources"]
            if contexts and all("restaurant_meals" in context["file"] for context in contexts):
                page_fragments.append(result)
            else:
                entries.append(result)
        else:
            ambiguous.append({"en": key, "alternatives": rows})
    report = {"source": str(disc_path), "resources": manifest, "method": "Homologous sector-aligned TOWN event bank ordinal plus bounded resident and DUNGEON VM script regions; identical normalized non-text opcode runs >=8; text interval bounded on both sides by adjacent matching opcodes; equal subpage counts or complete concatenated message; exact normalized English runtime-key match; ambiguous keys excluded.", "native_event_banks": town_bank_count, "additional_vm_regions": 1 + len(dungeon_windows), "banks": stats, "matched_keys": len(entries), "ambiguous_keys": ambiguous, "restaurant_page_fragments_not_imported": page_fragments, "unmatched_keys": [entry["english"] for entry in sources if entry["english"] not in {e["en"] for e in entries}], "entries": entries}
    output.mkdir(parents=True, exist_ok=True)
    (output / "aligned-dialogues.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf8")
    (output / "all-anchored-triples.json").write_text(json.dumps(all_triples, ensure_ascii=False, indent=2) + "\n", encoding="utf8")
    print(json.dumps({"banks": len(stats), "anchored_triples": len(all_triples), "matched_keys": len(entries), "ambiguous": len(ambiguous), "meal_fragments_excluded": len(page_fragments)}))
    return report


def install_runtime(report):
    entries = []
    for entry in report["entries"]:
        proof = entry["proof"]
        offsets = {lang: value.get("offsets", [value.get("offset")]) for lang, value in proof["native"].items()}
        entries.append({"en": entry["en"], "de": entry["de"], "fr": entry["fr"],
                        "source": {"bankOrdinal": proof["bank_ordinal"], "files": proof["files"], "offsets": offsets}})
    catalog = {"provenance": "Official European PAL text extracted locally; only structurally anchored, unambiguous matches. Typographic width and hard wraps normalized; wording retained.", "resources": report["resources"], "entries": entries}
    destination = PROJECT / "Assets/AzureDreams/Resources/Localization/EuropeanPAL.json"
    destination.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--disc", type=Path, default=PROJECT.parent / "Azure Dreams (Europe) (En,Fr,De).bin")
    parser.add_argument("--output", type=Path, default=PROJECT / "Validation/EuropeanPAL")
    parser.add_argument("--install", action="store_true", help="Install reviewed, unambiguous runtime entries")
    arguments = parser.parse_args()
    report = export(arguments.disc, arguments.output)
    if arguments.install:
        install_runtime(report)
