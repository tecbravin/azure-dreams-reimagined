"""Build the Manoeva boss colour LUT: crimson body, gold eyes (remake colours, not a disc CLUT).

Same method as build_garuda_extra9_palette.py, with the three regions of Manoeva_VariantMask:
body 1-8, eyes 9-13, accents 14-15 (install_manoeva_hd.py).
"""
import json
import uuid
from pathlib import Path

import build_garuda_extra9_palette as base

OUTPUT = base.OUTPUT.with_name("Manoeva_Lut_boss.png")
RAMPS = (tuple(range(1, 9)), tuple(range(9, 14)), (14, 15))

COLOURS = ["#000000",
           "#ffc8a8", "#f88870", "#e84c48", "#b82038", "#881030", "#580a24", "#3c061a", "#1e0410",  # body
           "#fff4c0", "#f8d860", "#d8a030", "#7a4c18", "#3a2410",  # eyes
           "#f0b040", "#ff6020"]  # accents


def main():
    entries = json.loads(base.PALETTE_FILE.read_text(encoding="utf-8-sig"))["entries"]
    native = next(entry["enemy"] for entry in entries if entry["species"] == 30)
    rows = [base.build_row(native, COLOURS, ramp) for ramp in RAMPS]
    rows.append([channel for value in range(256) for channel in (value, value, value)])
    base.write_rgb_png(OUTPUT, rows)
    meta = Path(str(OUTPUT) + ".meta")
    if not meta.exists():
        template = Path(str(OUTPUT.with_name("Manoeva_Lut_enemy.png")) + ".meta").read_text(encoding="utf-8")
        old = template.split("guid: ", 1)[1].splitlines()[0]
        meta.write_text(template.replace(old, uuid.uuid5(uuid.NAMESPACE_URL, "azure/Manoeva_Lut_boss").hex, 1), encoding="utf-8")
    print(OUTPUT)


if __name__ == "__main__":
    main()
