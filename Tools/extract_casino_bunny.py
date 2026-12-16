"""Extract person slot 81, the second casino bunny attendant (blue hair; the original never places her).

Her textures are only in the slot room's VRAM, taken from the capture ad_model_building_2b_casino_1.3dm (last 1 MB).
Writes Resources/Town/Residents/Retail/slot81.png/.json in the same format as extract_retail_town_residents.py.
Run from the workspace root (Azure/): python "Azure Dreams Reimagined/Tools/extract_casino_bunny.py"
"""
import json
from pathlib import Path

from PIL import Image

import extract_retail_town_residents as X

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / "Azure Dreams Reimagined/Assets/AzureDreams/Resources/Town/Residents/Retail"
SLOT = 81

town = X.Town((ROOT / "TOWN/TOWN.BIN").read_bytes())
record = next(r for r in town.registrations() if r["slot"] == SLOT)
capture = (ROOT / "AzureDreams_3D_models/ad_model_building_2b_casino_1.3dm").read_bytes()
vram, written = bytearray(capture[-0x100000:]), bytearray(b"\1" * (1024 * 512))
clips = town.clips(record["s16"], record["s20"])
pointers = sorted({c for d in clips for p in d for _, c in town.sequence(p)["entries"]})
xs, ys = [], []
for pointer in pointers:
    for p in town.chain(pointer):
        x = -p["x"] - p["width"] if p["flags"] & 1 else p["x"]
        y = -p["y"] - p["height"] if p["flags"] & 2 else p["y"]
        xs += [x, x + p["width"]]
        ys += [y, y + p["height"]]
cell = max(64, ((max(max(xs) - min(xs), max(ys) - min(ys)) + 15) // 16) * 16)
ox, oy = cell // 2, -min(ys)
atlas = Image.new("RGBA", (8 * cell, (len(pointers) + 7) // 8 * cell))
tops = []
for i, pointer in enumerate(pointers):
    parts = [dict(q, clut=q["clut"] + record["clut_offset"]) for q in town.chain(pointer)]
    frame = X.render(parts, vram, written, cell, ox, oy)
    tops.append(cell - frame.getbbox()[1])
    atlas.paste(frame, (i % 8 * cell, i // 8 * cell))
# Feet on the pivot: lowest opaque row of the front standing cel (the others reach at most as low).
foot = atlas.crop((2 * cell, 0, 3 * cell, cell)).getbbox()[3]
ids = {p: i for i, p in enumerate(pointers)}
out = []
for k, directions in enumerate(clips):
    entries = []
    for d in (directions * 4)[:4]:
        s = town.sequence(d)
        entries.append(dict(frames=[ids[c] for _, c in s["entries"]], ticks=[t for t, _ in s["entries"]], loop=s["loop"]))
    out.append(dict(key=["idle", "walk"][k] if k < 2 else f"action_{k - 2:02d}", directions=entries))
atlas.save(DEST / "slot81.png")
(DEST / "slot81.json").write_text(json.dumps(dict(
    cellSize=cell, columns=8, frameCount=len(pointers), pivotX=ox / cell, pivotY=(cell - foot) / cell, ticksPerSecond=60,
    clips=out, frameOpaqueTopPixels=tops, source=dict(slot=SLOT, initializer_file_offset=hex(record["file_offset"]),
    tables=[hex(record["s16"]), hex(record["s20"])], clut_offset=record["clut_offset"],
    vram="capture ad_model_building_2b_casino_1.3dm")), indent=1), encoding="utf-8")
print(len(pointers), "frames, cell", cell, "pivotY", (cell - foot) / cell, [c["key"] for c in out])
