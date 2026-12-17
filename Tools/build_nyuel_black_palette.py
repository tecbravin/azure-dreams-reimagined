"""Build the black Nyuel palette (remake colours, not a disc CLUT): the floor-50 boss of the second tower.

HD: Nyuel_Lut_black.png, three regions of Nyuel_VariantMask (install_nyuel_hd.py): coat 2-6, mane/harness 8-12,
greys 1/13-15. Classic uses the same 15 colours by palette index (MonsterPalettes.NyuelBlack); keep both in step.
"""
import json
import uuid
from pathlib import Path

import build_garuda_extra9_palette as base

OUTPUT = base.OUTPUT.with_name("Nyuel_Lut_black.png")
RAMPS = (tuple(range(2, 7)), tuple(range(8, 13)), (1, 13, 14, 15))
COLOURS = ["#000000", "#a8a8b4",
           "#7c7e8c", "#4a4c58", "#2c2d36", "#191a20", "#0c0c10", "#040406",  # coat
           "#c8404c", "#962232", "#641422", "#3c0a14", "#20060c",  # mane and harness
           "#8c8c98", "#62626e", "#2e2e36"]


def main():
    entries = json.loads(base.PALETTE_FILE.read_text(encoding="utf-8-sig"))["entries"]
    native = next(entry["enemy"] for entry in entries if entry["species"] == 14)
    rows = [base.build_row(native, COLOURS, ramp) for ramp in RAMPS]
    rows.append([channel for value in range(256) for channel in (value, value, value)])
    base.write_rgb_png(OUTPUT, rows)
    meta = Path(str(OUTPUT) + ".meta")
    if not meta.exists():
        template = Path(str(OUTPUT.with_name("NyuelMounted_Lut_enemy.png")) + ".meta").read_text(encoding="utf-8")
        old = template.split("guid: ", 1)[1].splitlines()[0]
        meta.write_text(template.replace(old, uuid.uuid5(uuid.NAMESPACE_URL, "azure/Nyuel_Lut_black").hex, 1), encoding="utf-8")
    print(OUTPUT)


if __name__ == "__main__":
    main()
