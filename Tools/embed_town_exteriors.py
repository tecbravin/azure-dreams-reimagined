"""Move streamed exterior atlases into the initial web package (Resources/BaseGameData).

Usage: python Tools/embed_town_exteriors.py <listing>   (output of Validation/SceneDraws/ExteriorKeys.cs)
Moves every "WANT" atlas that is still streamed, keeps its GUID and registers its key in StreamedTextures.
"""
import gzip, os, re, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/StreamingAssets/HdArt/Town/BuildingExteriors"
TARGET = ROOT / "Assets/AzureDreams/Resources/BaseGameData/Town/BuildingExteriors"
CODE = ROOT / "Assets/AzureDreams/Scripts/StreamedTextures.cs"
ALWAYS = {"fc01af22"}  # block road: raised kerb tiles of the same paving
MARK = '            "Town/BuildingExteriors/987dc8c228c39dc90fbeaba4fd47c60ee789b7516b0c8a460d7eaf4d26c41e22",'

listing = Path(sys.argv[1]).read_text(encoding="utf8", errors="replace")
wanted = {m[1] for m in re.finditer(r"^WANT (?:base )?([0-9a-f]{8})", listing, re.M)} | ALWAYS
moves = sorted(p for p in SOURCE.glob("*.dxt5z") if p.name[:8] in wanted)
sample = next(TARGET.glob("*.bytes.meta")).read_text(encoding="utf8")
importer = sample[sample.index("TextScriptImporter:"):]

keys, total = [], 0
for path in moves:
    gzip.decompress(path.read_bytes())  # refuses a damaged blob
    meta = Path(str(path) + ".meta")
    guid = re.search(r"^guid: ([0-9a-f]{32})", meta.read_text(encoding="utf8"), re.M)[1]
    destination = TARGET / (path.stem + ".bytes")
    assert not destination.exists(), destination
    total += path.stat().st_size
    shutil.move(path, destination)
    Path(str(destination) + ".meta").write_text(f"fileFormatVersion: 2\nguid: {guid}\n{importer}", encoding="utf8", newline="\n")
    os.remove(meta)
    keys.append(f'            "Town/BuildingExteriors/{path.stem}",')

if keys:
    code = CODE.read_bytes().decode("utf8")
    newline = "\r\n" if "\r\n" in code else "\n"
    assert code.count(MARK) == 1
    note = "            // Block road and the outside of the temple, restaurant, Rhodes house, blacksmith and generic houses."
    CODE.write_bytes(code.replace(MARK, newline.join([MARK, note, *keys])).encode("utf8"))
print(f"{len(moves)} atlases, {total / 1048576:.1f} MB moved into the initial package")
