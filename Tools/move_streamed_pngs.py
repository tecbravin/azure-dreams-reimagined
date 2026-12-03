"""Moves the source PNGs (and .meta files) of every streamed texture out of Resources.

Streamed textures (Resources/Reimagined/hd_streamed.txt) are loaded from StreamingAssets/HdArt, so the
PNGs must leave Resources or they would still be packed into the WebGL data file.
Files go to Validation/HdMove/Originals (png) and Validation/HdMove/Metas (meta), mirroring their path.
  python Tools/move_streamed_pngs.py            # move
  python Tools/move_streamed_pngs.py --revert   # put them back
"""
import shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / "Assets/AzureDreams/Resources/Reimagined"
ORIG = ROOT / "Validation/HdMove/Originals"
METAS = ROOT / "Validation/HdMove/Metas"
MANIFEST = RES / "hd_streamed.txt"


def main():
    revert = "--revert" in sys.argv
    n = 0
    for line in MANIFEST.read_text(encoding="utf-8").splitlines():
        rel = line.split("\t")[0]
        if not rel:
            continue
        png, meta = RES / (rel + ".png"), RES / (rel + ".png.meta")
        opng, ometa = ORIG / (rel + ".png"), METAS / (rel + ".png.meta")
        pairs = ((opng, png), (ometa, meta)) if revert else ((png, opng), (meta, ometa))
        for src, dst in pairs:
            if src.exists() and not dst.exists():
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(src), str(dst))
                n += 1
    print(("restored" if revert else "moved"), n, "files")


main()
