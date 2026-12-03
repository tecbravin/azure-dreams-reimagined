"""Sets the WebGL texture override of large smooth-art Reimagined PNGs to DXT5.

Only the `buildTarget: WebGL` block of each .png.meta is touched. Dimensions are kept
(HD atlas layouts validate texture.width against the JSON), exact-colour data
(*_VariantMask, *_Lut_*) and pixel-art/tower tiles are skipped.
Usage: python Tools/compress_webgl_textures.py [--apply] [--revert]
Backups: Validation/WebMemory/Before/<relative path>.before
"""
import re, struct, sys, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / "Assets/AzureDreams/Resources/Reimagined"
BACKUP = ROOT / "Validation/WebMemory/Before"
FOLDERS = ["Monsters/HD", "Town/InteriorObjects", "Town/BuildingExteriors", "Town/Residents",
           "Town/Restaurant", "Town/InteriorProps", "Town/Minigames", "Town/AuraBike"]
DXT5 = 12
BLOCK = re.compile(r"(buildTarget: WebGL\r?\n(?:    .*\r?\n)*?    textureFormat: )(-?\d+)")


def main():
    apply = "--apply" in sys.argv
    if "--revert" in sys.argv:
        n = 0
        for b in BACKUP.rglob("*.before"):
            dst = RES / b.relative_to(BACKUP).with_suffix("")
            shutil.copyfile(b, dst); n += 1
        print("reverted", n); return
    changed = skipped = 0
    saved = 0.0
    for folder in FOLDERS:
        for png in (RES / folder).rglob("*.png"):
            if "_VariantMask" in png.name or "_Lut_" in png.name:
                continue
            with open(png, "rb") as fh:
                head = fh.read(24)
            w, h = struct.unpack(">II", head[16:24])
            if w % 4 or h % 4 or max(w, h) < 256:
                skipped += 1; continue
            meta = png.with_name(png.name + ".meta")
            if not meta.exists():
                continue
            raw = meta.read_bytes().decode("utf-8")
            m = BLOCK.search(raw)
            if not m or m.group(2) != "4":
                skipped += 1; continue
            saved += w * h * 3 / 1048576
            changed += 1
            if apply:
                dst = BACKUP / meta.relative_to(RES).with_name(meta.name + ".before")
                dst.parent.mkdir(parents=True, exist_ok=True)
                if not dst.exists():
                    shutil.copyfile(meta, dst)
                meta.write_bytes((raw[:m.start(2)] + str(DXT5) + raw[m.end(2):]).encode("utf-8"))
    print(("applied" if apply else "dry-run"), changed, "textures, skipped", skipped, "~%.0f MB RAM saved if all loaded" % saved)


main()
