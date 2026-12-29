"""One complete font per language with its own characters: OpenDyslexic with the kanji inside the same file.

The interface text of the browser player ignores fallback fonts (Font.fallbackFontReferences): Japanese and Chinese were
boxes there, while in the Editor Windows filled the letters in. So nothing here relies on fallbacks:
  Resources/Localization/Fonts/ja/AzureJapanese-{Regular,Bold}.ttf   OpenDyslexic + BIZ UDPGothic
  Resources/Localization/Fonts/zh/AzureChinese-{Regular,Bold}.ttf    OpenDyslexic + Azure Sans SC (Noto Sans SC)
  Resources/UI/AzureNames-{ja,zh}.ttf                                only 日本語 / 简体中文, for the language list
OpenDyslexic letters, spacing and line height are kept; only characters it lacks come from the other font. OpenDyslexic is
a reserved name (OFL), so the merged fonts have another one. No italics: those languages do not slant their text.

python Tools/build_language_fonts.py    (run by build_japanese_font.py and build_chinese_font.py; input in Tools/fonts)
"""
import hashlib, re
from pathlib import Path
from fontTools import subset
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont, newTable

ROOT = Path(__file__).resolve().parents[1]
RES, SOURCE = ROOT / "Assets/AzureDreams/Resources", ROOT / "Tools/fonts"
UI, FONTS = RES / "UI", RES / "Localization/Fonts"
LANGUAGES = {"ja": ("BIZUDPGothic", "AzureJapanese", "Azure Japanese", "日本語"),
             "zh": ("AzureSansSC", "AzureChinese", "Azure Chinese", "简体中文")}


def rename(font, family, style):
    for record in font["name"].names:
        text = {1: family, 2: style, 3: f"{family} {style}", 4: f"{family} {style}", 6: family.replace(" ", "") + "-" + style,
                16: family, 17: style}.get(record.nameID)
        if text:
            record.string = text


def write_meta(target, name):
    """Import settings of the OpenDyslexic faces, without fallbacks. A font that already has a .meta keeps its guid."""
    old = Path(f"{target}.meta")
    guid = re.search(r"^guid: (\w+)", old.read_text(encoding="utf8"), re.M)[1] if old.exists() else hashlib.md5(target.name.encode()).hexdigest()
    text = Path(f"{UI / 'OpenDyslexic-Regular.otf'}.meta").read_text(encoding="utf8").replace("\r\n", "\n")
    text = re.sub(r"^guid: \w+", "guid: " + guid, text, flags=re.M)
    text = re.sub(r"  fontNames:\n(  - .*\n)+", f"  fontNames:\n  - {name}\n", text)
    text = re.sub(r"  fallbackFontReferences:(\n(  - .*\n)+| \[\]\n)", "  fallbackFontReferences: []\n", text)
    old.write_text(text, encoding="utf8", newline="\n")


def merge(latin_path, kanji_path, target, family, style):
    font, kanji = TTFont(latin_path), TTFont(kanji_path)
    scale = font["head"].unitsPerEm / kanji["head"].unitsPerEm
    glyphs, order, cmap = {}, list(font.getGlyphOrder()), font.getBestCmap()
    latin = font.getGlyphSet()
    for name in order:  # cubic outlines to TrueType ones
        pen = TTGlyphPen(None)
        latin[name].draw(Cu2QuPen(pen, 0.5, reverse_direction=True))
        glyphs[name] = pen.glyph()
    metrics, added = font["hmtx"].metrics, {}
    source, taken = kanji.getGlyphSet(), set(order)
    for code, name in sorted(kanji.getBestCmap().items()):
        if code in cmap:
            continue
        new = f"k{code:04X}"
        assert new not in taken
        outline = DecomposingRecordingPen(source)
        source[name].draw(outline)
        pen = TTGlyphPen(None)
        outline.replay(TransformPen(pen, (scale, 0, 0, scale, 0, 0)))
        glyphs[new] = pen.glyph()
        metrics[new] = (round(kanji["hmtx"][name][0] * scale), 0)
        added[code] = new
        order.append(new)
    for tag in ("CFF ", "VORG", "GSUB", "GDEF"):
        if tag in font:
            del font[tag]
    font.setGlyphOrder(order)
    font["loca"], glyf = newTable("loca"), newTable("glyf")
    font["glyf"] = glyf
    glyf.glyphOrder, glyf.glyphs = order, glyphs
    for name in order:
        if hasattr(glyphs[name], "coordinates"):
            glyphs[name].coordinates.toInt()
        glyphs[name].recalcBounds(glyf)
        metrics[name] = (metrics[name][0], getattr(glyphs[name], "xMin", 0) or 0)
    maxp = font["maxp"]
    maxp.tableVersion = 0x00010000
    for field in ("maxTwilightPoints", "maxStorage", "maxFunctionDefs", "maxInstructionDefs", "maxStackElements",
                  "maxSizeOfInstructions", "maxPoints", "maxContours", "maxCompositePoints", "maxCompositeContours",
                  "maxComponentElements", "maxComponentDepth"):
        setattr(maxp, field, 0)
    maxp.maxZones = 1
    for table in font["cmap"].tables:
        if table.isUnicode():
            table.cmap.update({c: n for c, n in added.items() if table.format == 12 or c < 0x10000})
    font["post"].formatType = 3.0  # no glyph names
    font["head"].glyphDataFormat = 0
    font.sfntVersion = "\0\1\0\0"
    rename(font, family, style)
    target.parent.mkdir(parents=True, exist_ok=True)
    font.save(target)
    write_meta(target, family if style == "Regular" else f"{family} {style}")
    print(target.name, len(added), "characters added,", target.stat().st_size, "bytes")


def main():
    for code, (kanji, name, family, label) in LANGUAGES.items():
        for style in ("Regular", "Bold"):
            merge(UI / f"OpenDyslexic-{style}.otf", SOURCE / f"{kanji}-{style}.ttf", FONTS / code / f"{name}-{style}.ttf", family, style)
        cut = TTFont(SOURCE / f"{kanji}-Bold.ttf")
        cutter = subset.Subsetter(subset.Options(hinting=False, layout_features=[], name_IDs=[1, 2, 3, 4, 6, 13, 14], notdef_outline=True))
        cutter.populate(text=label)
        cutter.subset(cut)
        rename(cut, f"Azure Names {code}", "Regular")
        out = UI / f"AzureNames-{code}.ttf"
        cut.save(out)
        write_meta(out, f"Azure Names {code}")
        print(out.name, out.stat().st_size, "bytes")


if __name__ == "__main__":
    main()
