"""Lists every dialogue voice of the Japanese version: which script line triggers it and which recording it is.

  python Tools/list_japanese_voices.py      (from the project root)

Source: ../Other Life Azure Dreams (Japan).bin (SLPM-86047). Script opcode 0x1D (script_play_voice_cue) carries two words:
  word 0 = XA channel << 24 | STR file << 19 | first sector      word 1 = XA file number << 24 | last sector
Sectors count from the start of the STR file; the STR file number is the letter of its name (0 = A02301AK.STR ... 16 =
Q_GUY_M.STR in STR/, the others in STRT/). A trigger is accepted only when a recording really starts at that sector,
with that XA file and channel, in the file of that letter. SLPM_860.47 holds the heroines' replies to gifts.
Writes ../extracted_assets/japan_rom/voices.csv (one row per trigger) and voices_unused.csv (recordings without one).
"""
import collections
import csv
import json
import re
import struct
from pathlib import Path

import extract_japanese_localization as jp

PROJECT = Path(__file__).resolve().parents[1]
DISC, OUT = PROJECT.parent / "Other Life Azure Dreams (Japan).bin", PROJECT.parent / "extracted_assets/japan_rom"
EXTRA = {0: "(sem falante)", 1: "Koh", 2: "Kewne", 17: "Beldo", 29: "voz da escolha do nome", 51: "atendente do cassino", -1: "(definido pelo jogo)"}


def str_files(disc):
    def read(lba, size):
        disc.seek(lba * 2352)
        raw = disc.read((size + 2047) // 2048 * 2352)
        return b"".join(raw[i + 24:i + 2072] for i in range(0, len(raw), 2352))[:size]

    def listing(lba, size):
        d, p, out = read(lba, size), 0, {}
        while p < len(d):
            if not d[p]:
                p = (p // 2048 + 1) * 2048
                continue
            name = d[p + 33:p + 33 + d[p + 32]].decode("latin1").split(";")[0]
            out[name] = struct.unpack_from("<I", d, p + 2)[0], struct.unpack_from("<I", d, p + 10)[0]
            p += d[p]
        return out

    pvd = read(16, 2048)
    root = listing(*(struct.unpack_from("<I", pvd, o)[0] for o in (158, 166)))
    out = {}
    for folder in ("STRT", "STR"):
        for name, place in listing(*root[folder]).items():
            if re.fullmatch(r"[A-Q](\d{5}[A-Z]{2}|_GUY_M)\.STR", name):
                out[ord(name[0]) - 65] = (folder + "/" + name, *place)
    return out


def recordings(disc, files):
    """(letter, XA file, channel, first sector) -> (last sector, seconds)"""
    clips = {}
    for letter, (_, lba, size) in files.items():
        count = size // 2048
        disc.seek(lba * 2352)
        raw, tracks = disc.read(count * 2352), collections.defaultdict(list)
        for i in range(count):
            o = i * 2352
            if raw[o + 18] & 4:
                tracks[raw[o + 16], raw[o + 17]].append((i, raw[o + 18], raw[o + 19]))
        for (number, channel), sectors in tracks.items():
            runs = [[sectors[0]]]
            for s in sectors[1:]:
                if s[0] - runs[-1][-1][0] > 64 or runs[-1][-1][1] & 0x81:
                    runs.append([])
                runs[-1].append(s)
            for run in runs:
                coding = run[0][2]
                seconds = len(run) * 4032 / (2 if coding & 1 else 1) / (18900 if coding & 4 else 37800)
                clips[letter, number, channel, run[0][0]] = run[-1][0], seconds
    return clips


def speakers():
    names = dict(EXTRA)
    for path in sorted((PROJECT / "Assets/AzureDreams/Resources/Town/Residents/Retail").glob("*.json")):
        source = json.loads(path.read_text(encoding="utf-8-sig")).get("source")
        slot = source.get("slot") if isinstance(source, dict) else None
        if slot is not None and not path.stem.startswith("pool_"):
            names.setdefault(slot, path.stem)
    return names


def line_after(d, p):
    """The text spoken from the voice command to the next voice, page or end."""
    text, choices = "", 0
    for _ in range(600):
        kind, op, args, following, choices = jp.step(d, p, choices)
        if kind == "glyph":
            text += args.decode("cp932", "replace")
        elif kind == "value":
            text += "{nome}" if args[:1] == b"\0" else "{...}"
        elif kind in ("bad", "zero") or op in jp.END or op in (0x1D, 0x57, 0x19, 0x2A, 0x2C):
            break
        elif op == 0x0A:
            text += "\n"
        elif op == 0x0B and text:
            break
        p = following
    return jp.unwrap(text).replace("\n", " ")


def triggers():
    names = speakers()
    with DISC.open("rb") as disc:
        files = str_files(disc)
        clips = recordings(disc, files)
    rows = []
    for module in ("TOWN.BIN", "DUNGEON.BIN", "SLPM_860.47"):
        d, speaker, last = (OUT / module).read_bytes(), -1, 0
        for match in re.finditer(rb"\x1d(?=(.{8}))", d, re.S):
            first, second = struct.unpack("<2I", match[1])
            key = first >> 19 & 31, second >> 24, first >> 24, first & 0x7FFFF
            if key not in clips or abs((second & 0xFFFFFF) - clips[key][0]) > 40:
                continue
            at = match.start()
            # The page command 0x57 names the speaker; without one nearby the previous line's speaker goes on.
            page = re.findall(rb"\x57([\x00-\x73])(?=[\x00-\x58])", d[max(last, at - 400):at], re.S)
            speaker = page[-1][0] if page else speaker if at - last < 1500 else -1
            last = at
            rows.append(dict(key=key, modulo=module, offset=f"0x{at:X}", falante=speaker, nome=names.get(speaker, "?"),
                             fala=line_after(d, at + 9), arquivo=files[key[0]][0], arquivo_xa=key[1], canal=key[2],
                             setor_inicial=key[3], setor_final=second & 0xFFFFFF, segundos=round(clips[key][1], 2)))
    return names, rows, clips, files


def main():
    names, rows, clips, files = triggers()
    used = collections.Counter(r["key"] for r in rows)
    for r in rows:
        del r["key"]
    with (OUT / "voices.csv").open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, rows[0])
        w.writeheader()
        w.writerows(rows)
    with (OUT / "voices_unused.csv").open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["arquivo", "arquivo_xa", "canal", "setor_inicial", "setor_final", "segundos"])
        w.writerows([files[k[0]][0], *k[1:], v[0], round(v[1], 2)] for k, v in sorted(clips.items()) if k not in used)
    total, hit = (collections.Counter(k[0] for k in c) for c in (clips, used))
    for letter in sorted(files):
        mine = [r for r in rows if r["arquivo"] == files[letter][0]]
        who = collections.Counter(r["nome"] for r in mine).most_common(7)
        where = collections.Counter(r["modulo"][:4] + " " + hex(int(r["offset"], 16) >> 16 << 16) for r in mine).most_common(4)
        print(f"{files[letter][0]:18} {hit[letter]:4}/{total[letter]:4} gravacoes {len(mine):4} disparos {who} {where}")
    print(len(rows), "disparos;", len(used), "de", len(clips), "gravacoes usadas;", sum(not r["fala"] for r in rows), "sem texto")


if __name__ == "__main__":
    main()
