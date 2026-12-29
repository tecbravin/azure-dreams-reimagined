"""Official Japanese text of "Other Life Azure Dreams" (SLPM-86047) keyed by the remake's English strings.

python Tools/extract_japanese_localization.py [--report folder] [--install]

Sources, read in place: ../Other Life Azure Dreams (Japan).zip (same disc as the .chd) and the US files in
../TOWN and ../DUNGEON. Dialogue: the 49 event banks of both TOWN.BIN files and the DUNGEON script regions are
parsed as VM code; text groups are paired by the instructions around them (never by order), pages inside a
group by sentence. Items, monsters, furniture, dishes, book: string pools, by record.
--install writes Resources/Localization/JapaneseRetail.json. Text written for the remake: JapaneseMenu.json.
"""
import argparse
import collections
import difflib
import functools
import json
import re
import struct
import subprocess
import sys
import tempfile
import unicodedata
import zipfile
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
WORKSPACE = PROJECT.parent
sys.path.insert(0, str(PROJECT / "Tools"))
from align_pal_dialogues import ADDRESS_ONLY, bank_ranges  # noqa: E402
from extract_localization_sources import parse_string_token, read_source_text  # noqa: E402
from extract_pal_localization import FIXED_OPERANDS  # noqa: E402
from japanese_retail_tables import (BOOK, DESCRIPTIONS, DISHES, EQUIPMENT, FURNITURE, ITEM_POOLS, OPENING, PAGES, PEOPLE, REJECT,  # noqa: E402
                                    REVIEWED, SHARED, SMALL_MONSTERS, SPECIES, SPELLS)

LOCAL = PROJECT / "Assets/AzureDreams/Resources/Localization"
END = {0x01, 0x16, 0x17, 0x1A, 0x48}          # instructions that finish a script unit
SKIP = {0x30, 0x1D, 0x1E, 0x12, 0x54, 0x55}   # voices, sounds and waits: the Japanese disc has more of them


def japanese_files(archive):
    """The files we need out of the MODE2/2352 image inside the zip, kept in ../extracted_assets/japan_rom."""
    kept = {name: WORKSPACE / "extracted_assets/japan_rom" / name for name in ("SLPM_860.47", "TOWN.BIN", "DUNGEON.BIN", "MAIN.BIN")}
    if all(path.exists() for path in kept.values()):
        return {name.split(".")[0]: path.read_bytes() for name, path in kept.items()}
    with zipfile.ZipFile(archive) as z:
        image = z.read(next(n for n in z.namelist() if n.lower().endswith(".bin")))

    def sectors(lba, size):
        return b"".join(image[(lba + i) * 2352 + 24:(lba + i) * 2352 + 2072] for i in range((size + 2047) // 2048))[:size]

    def listing(lba, size):
        data, at, out = sectors(lba, size), 0, {}
        while at < len(data):
            if data[at] == 0:
                at = (at // 2048 + 1) * 2048
                continue
            name = data[at + 33:at + 33 + data[at + 32]].decode("ascii", "ignore").split(";")[0]
            out[name] = struct.unpack_from("<I", data, at + 2)[0], struct.unpack_from("<I", data, at + 10)[0]
            at += data[at]
        return out

    pvd = sectors(16, 2048)
    root = listing(struct.unpack_from("<I", pvd, 158)[0], struct.unpack_from("<I", pvd, 166)[0])
    out = {"SLPM_860": sectors(*root["SLPM_860.47"])}
    for folder in ("TOWN", "DUNGEON", "MAIN"):
        out[folder] = sectors(*listing(*root[folder])[folder + ".BIN"])
    for name, path in kept.items():
        path.parent.mkdir(exist_ok=True)
        path.write_bytes(out[name.split(".")[0]])
    return out


def halfwidth(text):
    """Latin letters and digits in half width; Japanese punctuation as on the disc."""
    return "".join(chr(ord(c) - 0xFEE0) if "０" <= c <= "９" or "Ａ" <= c <= "Ｚ" or "ａ" <= c <= "ｚ" else " " if c == "\u3000" else
                   "♥" if c == "‰" else c for c in text)  # the game's font draws a heart there


def unwrap(text):
    """The disc breaks lines by hand and starts each new sentence line with a space."""
    out = ""
    for line in text.split("\n"):
        out += ("\n" if out and line.startswith((" ", "\u3000")) else "") + line.strip(" \u3000")
    return out.strip()


def key_of(text):
    text = unicodedata.normalize("NFKC", text).translate(str.maketrans({"’": "'", "‘": "'"})).lower()
    return re.sub(r"[^a-z0-9@]+", " ", re.sub(r"\{[^}]*\}", "@", text)).strip()


def step(d, p, choices):
    b = d[p]
    if 0x81 <= b <= 0x9F or 0xE0 <= b <= 0xFC:
        return "glyph", b, d[p:p + 2], p + 2, choices
    if b in (0xFD, 0xFE):
        return "value", b, d[p + 1:p + 2], p + 2, choices
    if b == 0xFF:
        return "value", b, d[p + 1:p + 5], p + 5, choices
    if b == 0:
        return "zero", 0, b"", p + 1, choices
    if b > 0x58:
        return "bad", b, b"", p + 1, choices
    width = FIXED_OPERANDS.get(b, 0)
    if b == 0x0F:
        width = 1 if d[p + 1] == 0 else 2
    if b == 0x1A:
        width = choices * 4
    if b in (0x19, 0x2A, 0x2C):
        choices = d[p + 1]
    return "op", b, d[p + 1:p + 1 + width], p + 1 + width, choices


def quality(d, p, end, count=14):
    """How far the bytes decode from here: finds the start of the next unit after alignment padding."""
    score = choices = 0
    for _ in range(count):
        if p >= end - 8:
            break
        kind, op, args, following, choices = step(d, p, choices)
        if kind in ("bad", "zero"):
            return score
        if kind == "glyph":
            try:
                args.decode("cp932")
            except UnicodeDecodeError:
                return score
        score += 1
        if kind == "op" and op in END:
            return count
        p = following
    return score


def parse(d, start, end):
    p, ops, groups, pages, current, offset, choices = start, [], {}, [], "", None, 0
    while p < end - 1:
        kind, op, args, following, choices = step(d, p, choices)
        if kind in ("glyph", "value"):
            offset = p if offset is None else offset
            if kind == "glyph":
                current += args.decode("cp932", "replace")
            else:
                current += "{str}" if op == 0xFF else "{v%d}" % args[0] if op == 0xFD else "{name}" if args == b"\0" else "{msg%d}" % args[0]
        elif kind == "op" and op == 0x0A:
            current += "\n"
        else:
            if current.strip(" \u3000\n"):
                pages.append(current.strip(" \u3000\n"))
            current = ""
            if not (kind == "zero" or kind == "op" and (op in (0x08, 0x0B, 0x11) or op in SKIP)):
                if pages:
                    groups[len(ops) - 1] = pages, offset
                pages, offset = [], None
                if kind == "bad":
                    ops.append((-1, b""))
                else:
                    if op in ADDRESS_ONLY:
                        args = b""
                    elif op in (0x18, 0x2B):
                        args = args[:2]
                    elif 0x3E <= op < 0x44 or op in (0x34, 0x45) and args[-1:] == b"\x80":
                        args = args[:1]
                    elif op in (0x36, 0x46, 0x47, 0x3A, 0x4D, 0x4E, 0x4F, 0x50):
                        args = args[:2]
                    ops.append((op, bytes(args)))
                    if op in END and following % 4:
                        following = max(range(following, (following + 3) // 4 * 4 + 1), key=lambda q: (quality(d, q, end), -q))
                        choices = 0
        p = following
    return ops, groups


def script_only(ops, groups):
    """A bank ends where its bytes stop being script."""
    bad = 0
    for i, (op, _) in enumerate(ops):
        bad = bad + 1 if op == -1 else max(0, bad - .12)
        if bad > 14:
            return ops[:i], {k: v for k, v in groups.items() if k < i}
    return ops, groups


def sentences(pages):
    out = []
    for page in pages:
        current = ""
        for line in page.split("\n"):
            if line.startswith((" ", "\u3000")) and current:
                out.append(current)
                current = ""
            current += line.strip(" \u3000")
        if current:
            out.append(current)
    return out


def pair_pages(english, japanese):
    """Monotone pairing of pages with sentences by length, question marks and choice brackets."""
    ratio = sum(map(len, japanese)) / max(1, sum(map(len, english)))

    @functools.lru_cache(None)
    def best(a, b):
        if a == len(english) and b == len(japanese):
            return 0, ()
        result = 1e9, ()
        for x in range(1, 5):
            for y in range(1, 7):
                if min(x, y) > 1 or a + x > len(english) or b + y > len(japanese):
                    continue
                u, v = sum(map(len, english[a:a + x])) * ratio, sum(map(len, japanese[b:b + y]))
                cost = abs(u - v) / (u + v) ** .5 * .3 + .45 * (x - 1) + .12 * (y - 1)
                cost += .6 * ((english[a + x - 1].rstrip()[-1:] == "?") != (japanese[b + y - 1].rstrip()[-1:] in ("?", "？")))
                cost += 1.5 * (english[a].startswith(("[", "［")) != japanese[b].startswith(("[", "［")))
                rest = best(a + x, b + y)
                if cost + rest[0] < result[0]:
                    result = cost + rest[0], ((a, a + x, b, b + y),) + rest[1]
        return result

    cost, path = best(0, 0)
    return list(path) if cost < 1e9 else [(0, len(english), 0, len(japanese))]


def split_evenly(text, parts):
    """One Japanese sentence that covers several English pages: cut at its own punctuation, or not at all."""
    cuts = [m.end() for m in re.finditer(r"[、。！？]+(?!」|』|）|］)", text) if m.end() < len(text)]
    out, last = [], 0
    for i in range(1, parts):
        near = [c for c in cuts if c > last]
        if not near:
            return None
        cut = min(near, key=lambda c: abs(c - len(text) * i / parts))
        out.append(text[last:cut].strip("\n"))
        last = cut
    return out + [text[last:].strip("\n")]


def script_groups(us, jp):
    windows = [("TOWN", a[0] + 4, a[1], b[0] + 4, b[1]) for a, b in zip(bank_ranges(us["TOWN"]), bank_ranges(jp["TOWN"]))]
    # Scripts outside the banks: town streets, Koh's house, resident gift replies.
    windows += [("TOWN", *w) for w in ((0x2CF800, 0x2E0000, 0x2D5800, 0x2E4000), (0x3E4000, 0x3F9000, 0x3E8000, 0x3FD000),
                                       (0x414000, 0x422000, 0x414000, 0x424000), (0x6EE000, 0x6F0000, 0x6C8000, 0x6CA000))]
    windows += [("SLPM_860", 0x3EF00, 0x40600, 0x3FF00, 0x41240)]
    windows += [("DUNGEON", s, e, s, e) for s, e in ((0x7C8000, 0x7D0000), (0x7D0000, 0x7D6000), (0x1274000, 0x127A000), (0x135C000, 0x1360000))]
    groups = []
    for name, a, b, c, d in windows:
        en_ops, en_groups = parse(us[name], a, b)
        ja_ops, ja_groups = parse(jp[name], c, d)
        if name == "TOWN" and (a - 4) % 0x800 == 0:  # an event bank
            en_ops, en_groups = script_only(en_ops, en_groups)
            ja_ops, ja_groups = script_only(ja_ops, ja_groups)
        where = {}
        for block in difflib.SequenceMatcher(None, en_ops, ja_ops, autojunk=False).get_matching_blocks():
            for i in range(block.size):
                where[block.a + i] = block.b + i
        used = set()
        for at, (pages, offset) in en_groups.items():
            target = where.get(at, where.get(at + 1, 0) - 1)
            if target not in ja_groups or target in used or offset in REJECT:
                continue
            used.add(target)
            ja_pages, ja_offset = ja_groups[target]
            ja_pages, pages = [halfwidth(p) for p in ja_pages], [unicodedata.normalize("NFKC", p) for p in pages]
            if offset in PAGES or len(pages) != len(ja_pages):
                parts = sentences(ja_pages)
                links = PAGES.get(offset) or pair_pages(tuple(pages), tuple(parts))
            else:
                parts, links = [unwrap(p) for p in ja_pages], [(i, i + 1, i, i + 1) for i in range(len(pages))]
            text = [None] * len(pages)   # Japanese of each English page
            for a0, a1, b0, b1 in links:
                whole = "\n".join(parts[b0:b1])
                pieces = [whole] if a1 - a0 == 1 else split_evenly(whole, a1 - a0)
                for i in range(a0, a1):
                    text[i] = pieces[i - a0] if pieces else None, whole, a0, a1
            groups.append({"file": name, "us": offset, "jp": ja_offset, "pages": pages, "ja": text})
    return groups


def match_dialogue(groups, sources):
    pages = [(key_of(p), g, i) for g, group in enumerate(groups) for i, p in enumerate(group["pages"])]
    by_word = collections.defaultdict(list)
    for i, (key, _, _) in enumerate(pages):
        if key:
            by_word[key.split()[0]].append(i)
    found = {}
    for source in sources:
        wanted, rows = key_of(source["english"]), []
        if len(wanted) < 2:
            continue
        for first in by_word.get(wanted.split()[0], ()):
            text, last = pages[first][0], first
            while len(text) < len(wanted) and last + 1 < len(pages) and last - first < 12 and wanted.startswith(text):
                last += 1
                text += " " + pages[last][0] if pages[last][0] else ""
            if text == wanted:
                score = 1.
            elif len(wanted) > 12 and abs(len(text) - len(wanted)) <= max(3, .25 * len(wanted)):
                score = difflib.SequenceMatcher(None, text, wanted, autojunk=False).ratio()
                if score < .86:
                    continue
            else:
                continue
            spans = collections.OrderedDict()
            for x in range(first, last + 1):
                spans.setdefault(pages[x][1], []).append(pages[x][2])
            lines, english = [], []
            for g, wanted_pages in spans.items():
                i = wanted_pages[0]
                while i <= wanted_pages[-1]:
                    entry = groups[g]["ja"][i]
                    if entry is None:
                        lines.append(None)
                        i += 1
                    elif entry[2] >= wanted_pages[0] and entry[3] - 1 <= wanted_pages[-1]:
                        lines.append(entry[1])
                        i = entry[3]
                    else:
                        lines.append(entry[0])
                        i += 1
                english += [groups[g]["pages"][i] for i in wanted_pages]
            if None in lines:
                continue
            group = groups[pages[first][1]]
            rows.append((score, group["file"] + str(group["us"] >> 14), group, "\n".join(lines), "\n".join(english)))
        if rows:
            found[source["english"]] = rows
    match_dialogue.rows = found  # every place in the script: build_japanese_narration.py
    # The same English line can be said by several people: prefer the scene the rest of that code uses.
    votes = collections.defaultdict(collections.Counter)
    places = {s["english"]: {(x["file"], x.get("method")) for x in s["sources"]} for s in sources}
    for english, rows in found.items():
        if len({r[1] for r in rows}) == 1:
            for place in places[english]:
                votes[place][rows[0][1]] += 1
                votes[place[0]][rows[0][1]] += 1
    out = {}
    for english, rows in found.items():
        row = max(rows, key=lambda r: (r[0], sum(votes[p][r[1]] * 5 + votes[p[0]][r[1]] for p in places[english])))
        ja = row[3]
        if not english.lstrip().startswith("[") and re.fullmatch(r"[\[［][^\]］]*[\]］]", ja):
            ja = ja[1:-1]
        # Values: the k-th value of the US line is the k-th slot of the key.
        slots, values = re.findall(r"\{[^{}]*\}", english), re.findall(r"\{[^{}]*\}", row[4])
        rename = dict(zip(values, slots)) if len(slots) == len(values) else {}
        ja = re.sub(r"\{[^{}]*\}", lambda m: rename.get(m[0], m[0]), ja)
        if any(v != "{name}" and v not in slots for v in re.findall(r"\{[^{}]*\}", ja)) or "\ufffd" in ja:
            continue
        others = {r[3] for r in rows if r[0] == row[0]} - {row[3]}
        out[english] = {"ja": ja, "file": row[2]["file"], "us": hex(row[2]["us"]), "jp": hex(row[2]["jp"]),
                        "score": round(row[0], 3), "others": sorted(others)[:3]}
    return out


def strings(d, start, end):
    out = []
    for m in re.finditer(rb"[^\0]{2,}", d[start:end]):
        try:
            text = m.group().decode("cp932")
        except UnicodeDecodeError:
            continue
        if ord(text[0]) > 0x2000 or text[0] == "\n":
            out.append(halfwidth(text))
    return out


def book_pages(town):
    lines = []
    for m in re.finditer(rb"[^\0]{2,}", town[0x8C0CCC:0x8C3B00]):
        text = m.group().decode("cp932", "ignore")
        if text and ord(text[0]) > 0x2000:
            lines.append(text)
    paragraphs = []
    for line in reversed(lines):
        if line.startswith("\u3000") or not paragraphs:
            paragraphs.append("")
        paragraphs[-1] += line.strip("\u3000")
    for i, p in enumerate(paragraphs):
        if not p.endswith(("。", "）")):
            paragraphs[i] += next((v for k, v in SHARED.items() if p.endswith(k)), "")
    pages = {}
    for name, starts in BOOK.items():
        found = [next((p for p in paragraphs if p.startswith(s)), None) for s in starts.split("|")]
        if None in found or not all(p.endswith("。") for p in found):
            raise ValueError(f"book page {name}: {found}")
        pages[name] = OPENING.get(name, "") + "\n".join(halfwidth(p) for p in found)
    return pages


def item_texts(main):
    """(kind, id) -> (name, description). The pool holds the last record first: [unidentified name,] description, name."""
    pool, out = strings(main, 0x20780, 0x21C00), {}
    for kind, ids, first, stride in ITEM_POOLS:
        at = next(i for i, s in enumerate(pool) if s.startswith(first))
        for item in ids:
            out[kind, item] = unwrap(pool[at + 1]), unwrap(pool[at])
            at += stride
    return out


def listed_pairs(known):
    """("English", "Português") pairs kept in lists and tuples: extract_localization_sources.py only reads direct T()/StoryTalk() calls."""
    found = {}
    for path in sorted((PROJECT / "Assets/AzureDreams/Scripts").rglob("*.cs")):
        if path.name.split(".")[-2] in ("SeedTexts", "SeedMenu", "SeedGame", "SaveTransfer", "LibraryMemoir", "SaveFilePicker"):
            continue  # five languages side by side: their English is written by hand in JapaneseMenu.json
        text = read_source_text(path)
        for m in re.finditer(r'(?<![\w\\"])[$@]*"', text):
            token = parse_string_token(text, m.start())
            follow = token and re.compile(r'\s*,\s*(?=[$@]*")').match(text, token[1])
            if not follow:
                continue
            english, other = token[0]["value"], parse_string_token(text, follow.end())
            if (english in known or english in found or not other or other[0]["value"] == english or english[:1] in ",;)" or
                    not re.search("[A-Za-z]{2}", english) or re.search(r"[a-z]_|/|\.png|\.cs|=>|;$|^[a-z]+$|^_|^[A-Z][a-z]+[A-Z0-9]\w*$", english)):
                continue
            found[english] = {"english": english, "sources": [{"file": path.name, "line": text.count("\n", 0, m.start()) + 1, "method": None}],
                              "portuguese": other[0]["value"]}
    return list(found.values())


def build():
    jp = japanese_files(WORKSPACE / "Other Life Azure Dreams (Japan).zip")
    us = {name: (WORKSPACE / name / (name + ".BIN")).read_bytes() for name in ("TOWN", "DUNGEON")}
    us["SLPM_860"] = (WORKSPACE / "SLUS_006.14").read_bytes()
    with tempfile.TemporaryDirectory() as folder:
        path = Path(folder) / "sources.json"
        subprocess.run([sys.executable, str(PROJECT / "Tools/extract_localization_sources.py"), "--output", str(path)], check=True, stdout=subprocess.DEVNULL)
        sources = json.loads(path.read_text(encoding="utf8"))["entries"]
    sources += listed_pairs({s["english"] for s in sources})
    groups = script_groups(us, jp)
    dialogue = match_dialogue(groups, sources)
    entries = {en: {"en": en, "ja": row["ja"], "source": f'{row["file"]}.BIN {row["jp"]} (US {row["us"]})'} for en, row in dialogue.items()}

    def add(en, ja, source):
        entries[en] = {"en": en, "ja": ja, "source": source}

    for en, ja in {**SPECIES, **SMALL_MONSTERS}.items():
        add(en, ja, "SLPM_860.47 / MAIN.BIN monster names")
        add(en.upper(), ja, "SLPM_860.47 / MAIN.BIN monster names")
    for en, ja in PEOPLE.items():
        add(en, ja, "SLPM_860.47 people")
    resources = PROJECT / "Assets/AzureDreams/Resources"
    book = book_pages(jp["TOWN"])
    for page in json.loads(next(resources.rglob("pages.json")).read_text(encoding="utf8"))["pages"]:
        if page["name"] in book:
            add(page["description"], book[page["name"]], "TOWN.BIN 0x8c0ccc monster book")
    pool = strings(jp["DUNGEON"], 0xC200, 0xCB30)
    at = next(i for i, s in enumerate(pool) if s.startswith("優勝カップ\n"))
    goods = {name: (pool[at + 2 * i + 1], unwrap(pool[at + 2 * i].split("\n", 1)[1])) for i, name in enumerate(FURNITURE)}
    items = item_texts(jp["MAIN"])
    for item in json.loads((resources / "Town/Retail/inventory_text.json").read_text(encoding="utf8"))["entries"]:
        record = item["kind"], item["id"]
        name, description = items.get(record, (None, None))
        name = EQUIPMENT.get(record, name)
        if name:
            add(item["en"], name, "SLPM_860.47 / MAIN.BIN items")
        if record in DESCRIPTIONS:
            add(item["descriptionEn"], DESCRIPTIONS[record] or description, "SLPM_860.47 / MAIN.BIN items")
    for item in json.loads((resources / "Town/GeneralStore/catalog.json").read_text(encoding="utf8"))["entries"]:
        if item["id"] in goods:
            add(item["name"], goods[item["id"]][0], "DUNGEON.BIN 0xc298 general store")
            add(item["description"], goods[item["id"]][1], "DUNGEON.BIN 0xc298 general store")
    for en, ja in SPELLS.items():
        add(en, ja, "SLPM_860.47 spell table")
    for en, ja in DISHES.items():
        add(en, ja, "DUNGEON.BIN 0xcb2c dishes")
    unknown = REVIEWED.keys() - {s["english"] for s in sources}
    if unknown:
        print("reviewed keys the game no longer has:", unknown)
    for en, ja in REVIEWED.items():
        if ja is None:
            entries.pop(en, None)
        else:
            add(en, ja, "reviewed by hand against both discs")
    return sources, groups, dialogue, entries, goods, items


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--install", action="store_true")
    options = parser.parse_args()
    sources, groups, dialogue, entries, goods, items = build()
    used = {s["english"] for s in sources}
    if options.report:
        (options.report / "rep.json").write_text(json.dumps({
            "dialogue": dialogue, "entries": list(entries.values()), "goods": goods, "items": {f"{k[0]},{k[1]}": v for k, v in items.items()},
            "missing": [s for s in sources if s["english"] not in entries],
            "groups": [{**g, "ja": [x and x[0:2] for x in g["ja"]]} for g in groups]}, ensure_ascii=False, indent=0), encoding="utf8")
    if options.install:
        (LOCAL / "JapaneseRetail.json").write_text(json.dumps({
            "provenance": "Official Japanese text of Other Life Azure Dreams (SLPM-86047), read from the owner's disc by Tools/extract_japanese_localization.py.",
            "entries": sorted(entries.values(), key=lambda e: e["en"])}, ensure_ascii=False, indent=1) + "\n", encoding="utf8", newline="\n")
    print(len(sources), "strings;", len(dialogue), "official lines;", len(entries), "entries;", len(used & entries.keys()), "strings covered")
