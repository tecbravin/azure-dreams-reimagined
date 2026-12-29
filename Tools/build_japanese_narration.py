"""Finds which Japanese recording belongs to each English line of the remake and installs the recordings.

  python Tools/build_japanese_narration.py            report only
  python Tools/build_japanese_narration.py --install  also writes the audio and the index

The English line is matched to its place in the Japanese script by extract_japanese_localization.py; the voice command
(0x1D) at that place names the recording (list_japanese_voices.py). Only lines with a recording are listed.
Audio: Assets/StreamingAssets/Media/Voice/<STR letter><XA file>_<channel>_<first sector>.mp3 (mp3: every browser decodes it), downloaded when spoken.
Index: Resources/Localization/JapaneseVoices.json. Each line has one or more "takes": s = speaker slot, c = recordings in
order, k = the line starts inside this recording (it goes on speaking from the line before). "check" = short everyday line
("Thank you."): the game only speaks it when the person on screen is the one of the recording.
"""
import argparse
import json
import re
import subprocess
import sys
import tempfile
import unicodedata
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import extract_japanese_localization as jp
import list_japanese_voices as voices

PROJECT = voices.PROJECT
INDEX = PROJECT / "Assets/AzureDreams/Resources/Narration/JapaneseVoices.json"
AUDIO = PROJECT / "Assets/StreamingAssets/Media/Voice"
FFMPEG = PROJECT.parent / "Tools/ffmpeg-portable/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe"
SHORT = 12  # Japanese letters: below this a line is an everyday phrase that several people say


def plain(text):
    return re.sub(r"\{[^{}]*\}|\s", "", unicodedata.normalize("NFKC", text))


def walk(d, cues, start, length):
    """Spoken text from `start`, with the place of every voice command and page change in it."""
    p, text, events, choices = start, "", [], 0
    while p < len(d) - 9 and len(text) < length and p - start < 6000:
        if p in cues:
            events.append((len(text), cues[p]))
            p += 9
            continue
        kind, op, args, following, choices = jp.step(d, p, choices)
        if kind == "glyph":
            text += plain(jp.halfwidth(args.decode("cp932", "replace")))
        elif kind == "op" and (op == 0x57 or op in jp.END):
            events.append((len(text), None))
        p = following
    return text, events


def take(d, cues, at, japanese):
    """(recordings that start in this text, recording already running when it starts)"""
    want = plain(japanese)
    first = min((o for o in range(at - 40, at) if o in cues), default=at)
    text, events = walk(d, cues, first, len(want) * 3 + 400)
    pos = text.find(want)
    if pos < 0 and len(want) > 12:
        pos = text.find(want[:10])
    if pos < 0 or len(want) < 1:
        return None
    end, running, inside = pos + len(want), None, []
    for where, cue in events:
        if where <= pos and cue is None and where < pos + 1:
            running = None
        elif cue is not None and where < pos:
            running = cue
        elif cue is not None and where < end:
            inside.append((where, cue))
    return [c for _, c in inside], running if not inside or inside[0][0] > pos else None


def build():
    sources, groups, dialogue, entries, _, _ = jp.build()
    names, rows, clips, files = voices.triggers()
    data = {m: (voices.OUT / m).read_bytes() for m in ("TOWN.BIN", "DUNGEON.BIN", "SLPM_860.47")}
    cues = {m: {} for m in data}
    for r in rows:
        cues[r["modulo"]][int(r["offset"], 16)] = (r["key"], r["falante"], len(plain(r["fala"])))
    module = {"TOWN": "TOWN.BIN", "DUNGEON": "DUNGEON.BIN", "SLPM_860": "SLPM_860.47"}
    lines, lost = {}, []
    for english, candidates in jp.match_dialogue.rows.items():
        best = max(c[0] for c in candidates)
        takes = {}
        for score, _, group, japanese, _ in candidates:
            if score < best:
                continue
            m = module[group["file"]]
            found = take(data[m], cues[m], group["jp"], japanese)
            if found is None:
                lost.append(english)
                continue
            inside, running = found
            size = len(plain(japanese))
            if size <= 6 and inside and inside[0][2] > size * 3:
                continue  # "Yes." would speak a whole paragraph
            if inside or running:
                speaker = (inside or [running])[0][1]
                takes.setdefault(speaker, (tuple(c[0] for c in inside), running and running[0], japanese))
        if takes:
            lines[english] = takes
    return lines, lost, names, clips, files


def clip_name(key):
    letter, number, channel, first = key
    return f"{chr(65 + letter)}{number}_{channel}_{first}"


def encode(job):
    key, files, last, folder = job
    _, number, channel, first = key
    out, raw = AUDIO / (clip_name(key) + ".mp3"), Path(folder) / (clip_name(key) + ".str")
    if out.exists():
        return
    lba = files[key[0]][1]
    with voices.DISC.open("rb") as disc, raw.open("wb") as sectors:
        disc.seek((lba + first) * 2352)
        data = disc.read((last - first + 1) * 2352)
        for i in range(0, len(data), 2352):
            if data[i + 18] & 4 and data[i + 16] == number and data[i + 17] == channel:
                sectors.write(data[i:i + 2352])
    subprocess.run([str(FFMPEG), "-v", "error", "-y", "-f", "psxstr", "-i", str(raw), "-ac", "1", "-ar", "44100",
                    "-c:a", "libmp3lame", "-q:a", "4", "-map_metadata", "-1", str(out)], check=True)
    raw.unlink()


def main():
    sys.stdout.reconfigure(encoding="utf8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--install", action="store_true")
    options = parser.parse_args()
    lines, lost, names, clips, files = build()
    used = {k for t in lines.values() for v in t.values() for k in (*v[0], *([v[1]] if v[1] else ()))}
    print(len(jp.match_dialogue.rows), "falas com roteiro japones;", len(lines), "com voz;", len(set(lost)), "nao localizadas;", len(used), "gravacoes;",
          round(sum(clips[k][1] for k in used) / 60, 1), "min;", sum(len(t) > 1 for t in lines.values()), "com mais de um falante")
    json.dump([[en, [[s, names.get(s, "?"), v[0], v[1], v[2]] for s, v in t.items()]] for en, t in lines.items()],
              open(voices.OUT / "narration_lines.json", "w", encoding="utf8"), ensure_ascii=False, indent=0)
    if not options.install:
        return
    index = []
    for en, takes in sorted(lines.items()):
        short = len(takes) > 1 or max(len(plain(v[2])) for v in takes.values()) <= SHORT
        index.append({"en": en, "check": short, "takes": [
            {"s": s, "c": [clip_name(k) for k in v[0]], "k": clip_name(v[1]) if v[1] else ""} for s, v in takes.items()]})
    INDEX.parent.mkdir(exist_ok=True)
    INDEX.write_text(json.dumps({"lines": index}, ensure_ascii=False, separators=(",", ":")).replace('},{"en"', '},\n{"en"') + "\n", encoding="utf8", newline="\n")
    AUDIO.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder, ThreadPoolExecutor(8) as pool:
        list(pool.map(encode, [(k, files, clips[k][0], folder) for k in sorted(used)]))
    wanted = {clip_name(k) + ".mp3" for k in used}
    extra = [f.name for f in AUDIO.glob("*.mp3") if f.name not in wanted]
    print(len(wanted), "arquivos,", round(sum((AUDIO / n).stat().st_size for n in wanted) / 1e6, 1), "MB;", "sobrando:", extra)


if __name__ == "__main__":
    main()
