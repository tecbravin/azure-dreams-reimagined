"""HD monsters: idle with a single still frame per direction (no breathing). Picks the frame closest (silhouette) to the others.
Usage: <species>..."""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image
P = Path(__file__).resolve().parents[1]
RES = P / "Assets/AzureDreams/Resources/Reimagined/Monsters/HD"; ORIG = P / "Validation/HdMove/Originals/Monsters/HD"
for name in sys.argv[1:]:
    js = RES / (name + ".json"); png = ORIG / (name + ".png")
    j = json.load(open(js)); im = Image.open(png).convert("RGBA"); H = im.height; cache = {}
    def fr(f, S=450):
        if f not in cache:
            r = j["frameRects"][f]; y = H - r["y"] - r["height"]; c = im.crop((r["x"], y, r["x"] + r["width"], y + r["height"]))
            out = Image.new("RGBA", (S, S)); out.paste(c, (int(S / 2 - r["pivotX"] * r["width"]), S - r["height"] - 10))
            cache[f] = np.asarray(out).astype(float)[..., 3] / 255
        return cache[f]
    idle = next(a for a in j["actions"] if a["name"] == "idle")
    for d in idle["directions"]:
        fs = list(dict.fromkeys(d["frames"]))
        best = min(fs, key=lambda a: sum(float(np.abs(fr(a) - fr(b)).sum()) for b in fs))
        print(name, d["frames"], "->", best); d["frames"] = [best]; d["ticks"] = [60]
    json.dump(j, open(js, "w"), separators=(", ", ": "))
