"""HD monsters: the atlas rects keep ~20-50 px of empty rows under the feet, so with pivotY 0 the monster hovers above its tile.
Set every rect's pivotY to G/height, where G = median empty rows under the feet in the species' idle poses (alpha > 40), so the
feet land on the actor's ground point in all poses (hops and jumps keep their authored height). Usage: <species>... [--dry]"""
import json, shutil, sys
from pathlib import Path
import numpy as np
from PIL import Image
P = Path(__file__).resolve().parents[1]
RES = P / "Assets/AzureDreams/Resources/Reimagined/Monsters/HD"
ORIG = P / "Validation/HdMove/Originals/Monsters/HD"
BK = P / "Validation/MonsterGround/Before"
dry = "--dry" in sys.argv
opts = dict(a.lstrip("-").split("=") for a in sys.argv[1:] if a.startswith("--") and "=" in a)
EXTRA = float(opts.get("extra", 0))  # px: >0 sinks the sprite (feet-centre vs sole), <0 raises it
for name in [a for a in sys.argv[1:] if not a.startswith("--")]:
    js = RES / (name + ".json"); png = ORIG / (name + ".png")
    if not png.exists(): png = RES / (name + ".png")
    j = json.load(open(js)); im = Image.open(png).convert("RGBA"); a = np.asarray(im)[..., 3]; H = im.height
    idle = next(x for x in j["actions"] if x["name"] == "idle")
    frames = sorted({f for d in idle["directions"] for f in d["frames"]})
    gaps = []
    for f in frames:
        r = j["frameRects"][f]; y = H - r["y"] - r["height"]
        sub = a[y:y + r["height"], r["x"]:r["x"] + r["width"]]; rows = np.where((sub > 40).any(1))[0]
        if len(rows): gaps.append(r["height"] - 1 - rows.max())
    G = int(np.median(gaps))
    print(name, "idle gap rows", G, "(min/max %d/%d)" % (min(gaps), max(gaps)), "pivotY before", round(j["frameRects"][frames[0]]["pivotY"], 4))
    if dry: continue
    if not (BK / (name + ".json")).exists(): shutil.copy(js, BK / (name + ".json"))
    for r in j["frameRects"]:
        if r["height"] > 0: r["pivotY"] = min(0.9, (G + EXTRA) / r["height"])
    json.dump(j, open(js, "w"), separators=(", ", ": "))
