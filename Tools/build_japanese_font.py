"""Subset BIZ UDPGothic (SIL OFL) for the Japanese language: kana, symbols, JIS level 1 kanji and every
character the Japanese catalogs use. build_language_fonts.py merges the result with OpenDyslexic.

python Tools/build_japanese_font.py <folder with BIZUDPGothic-Regular.ttf, -Bold.ttf, OFL.txt>
(https://github.com/google/fonts/tree/main/ofl/bizudpgothic)
"""
import json, shutil, sys
from pathlib import Path
import build_language_fonts  # merges the result with OpenDyslexic
from fontTools import subset
from fontTools.ttLib import TTFont

PROJECT = Path(__file__).resolve().parents[1]
UI = PROJECT / "Tools/fonts"
LOCAL = PROJECT / "Assets/AzureDreams/Resources/Localization"


def characters():
    chars = set()
    for lead in list(range(0x81, 0x85)) + list(range(0x88, 0x99)):  # JIS rows 1-8 and level 1 (to 0x9872)
        for trail in range(0x40, 0xFD):
            if lead == 0x98 and trail > 0x72:
                break
            try:
                chars.add(bytes((lead, trail)).decode("cp932"))
            except UnicodeDecodeError:
                pass
    chars = {c for c in chars if not 0x400 <= ord(c) < 0x500 and not 0x2500 <= ord(c) < 0x2580}  # no Cyrillic, no box lines
    for path in LOCAL.glob("Japanese*.json"):
        chars |= {c for entry in json.loads(path.read_text(encoding="utf8"))["entries"] for c in entry["ja"]}
    return {c for c in chars if ord(c) >= 0x20}


def main(source):
    wanted = characters()
    for face in ("Regular", "Bold"):
        font = TTFont(source / f"BIZUDPGothic-{face}.ttf")
        missing = {c for c in wanted if ord(c) not in font.getBestCmap()}
        options = subset.Options(hinting=False, layout_features=[], name_IDs=[0, 1, 2, 3, 4, 5, 6, 13, 14], notdef_outline=True)
        cutter = subset.Subsetter(options)
        cutter.populate(unicodes=[ord(c) for c in wanted])
        cutter.subset(font)
        out = UI / f"BIZUDPGothic-{face}.ttf"
        font.save(out)
        print(out.name, len(wanted), "characters", out.stat().st_size, "bytes; missing:", "".join(sorted(missing)))
    shutil.copyfile(source / "OFL.txt", PROJECT / "Assets/AzureDreams/Resources/Localization/Fonts/ja" / "BIZUDPGothic-OFL.txt")
    build_language_fonts.main()


if __name__ == "__main__":
    main(Path(sys.argv[1]))
