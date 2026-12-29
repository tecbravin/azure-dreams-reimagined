"""Subset Noto Sans SC (SIL OFL) for Simplified Chinese: symbols, GB 2312 level 1 and every character of
Chinese.json, as static Regular and Bold faces. The family is renamed so that no font installed on the
computer can stand in for it; the OpenDyslexic faces reference it as a fallback (GameLanguage orders them).

python Tools/build_chinese_font.py <folder with NotoSansSC.ttf (the variable font), OFL.txt>
(https://github.com/google/fonts/tree/main/ofl/notosanssc)
"""
import json, shutil, sys
from pathlib import Path
import build_language_fonts  # merges the result with OpenDyslexic
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

PROJECT = Path(__file__).resolve().parents[1]
UI = PROJECT / "Tools/fonts"
CATALOG = PROJECT / "Assets/AzureDreams/Resources/Localization/Chinese.json"
FAMILY = "Azure Sans SC"


def characters():
    rows = [0xA1, 0xA3, *range(0xB0, 0xD8)]  # punctuation, full width Latin, level 1
    chars = set()
    for lead in rows:
        for trail in range(0xA1, 0xFF):
            try:
                chars.add(bytes((lead, trail)).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    chars |= {c for entry in json.loads(CATALOG.read_text(encoding="utf8"))["entries"] for c in entry["zh"]}
    return {c for c in chars if ord(c) >= 0x20}


def main(source):
    wanted = characters()
    for face, weight in (("Regular", 400), ("Bold", 700)):
        font = TTFont(source / "NotoSansSC.ttf")
        missing = {c for c in wanted if ord(c) not in font.getBestCmap()}
        options = subset.Options(hinting=False, layout_features=[], name_IDs=[0, 1, 2, 3, 4, 5, 6, 13, 14], notdef_outline=True)
        cutter = subset.Subsetter(options)
        cutter.populate(unicodes=[ord(c) for c in wanted])
        cutter.subset(font)
        font = instancer.instantiateVariableFont(font, {"wght": weight})
        for record in font["name"].names:
            text = {1: FAMILY, 2: face, 3: f"{FAMILY} {face}", 4: f"{FAMILY} {face}", 6: f"AzureSansSC-{face}"}.get(record.nameID)
            if text:
                record.string = text
        font["OS/2"].usWeightClass = weight
        font["OS/2"].fsSelection = 0x20 if face == "Bold" else 0x40
        font["head"].macStyle = 1 if face == "Bold" else 0
        out = UI / f"AzureSansSC-{face}.ttf"
        font.save(out)
        print(out.name, len(wanted), "characters", out.stat().st_size, "bytes; missing:", "".join(sorted(missing)))
    shutil.copyfile(source / "OFL.txt", PROJECT / "Assets/AzureDreams/Resources/Localization/Fonts/zh" / "AzureSansSC-OFL.txt")
    build_language_fonts.main()


if __name__ == "__main__":
    main(Path(sys.argv[1]))
