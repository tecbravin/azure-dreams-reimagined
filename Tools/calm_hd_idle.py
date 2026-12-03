"""HD monsters: calmer idle. Per direction keep the 2-3 idle poses that differ least (silhouette difference), ping-pong them and hold
each longer. 3 poses (a,b,c,b) when both steps stay under LIMIT, otherwise the closest pair (a,b).
Usage: <species> [<species>...] [--limit=3500] [--ticks=16]"""
import itertools, json, sys
from pathlib import Path
import numpy as np
from PIL import Image
P = Path(__file__).resolve().parents[1]
RES = P / "Assets/AzureDreams/Resources/Reimagined/Monsters/HD"; ORIG = P / "Validation/HdMove/Originals/Monsters/HD"
opts = dict(a.lstrip("-").split("=") for a in sys.argv[1:] if a.startswith("--"))
LIMIT = float(opts.get("limit", 3500)); TICKS = int(opts.get("ticks", 16))
for name in [a for a in sys.argv[1:] if not a.startswith("--")]:
    js = RES / (name + ".json"); png = ORIG / (name + ".png")
    if not png.exists(): png = RES / (name + ".png")
    j = json.load(open(js)); im = Image.open(png).convert("RGBA"); H = im.height; cache = {}
    def fr(f, S=450):
        if f not in cache:
            r = j["frameRects"][f]; y = H - r["y"] - r["height"]; c = im.crop((r["x"], y, r["x"] + r["width"], y + r["height"]))
            out = Image.new("RGBA", (S, S)); out.paste(c, (int(S / 2 - r["pivotX"] * r["width"]), S - r["height"] - 10))
            cache[f] = np.asarray(out).astype(float)[..., 3] / 255
        return cache[f]
    dist = lambda a, b: float(np.abs(fr(a) - fr(b)).sum())
    idle = next(a for a in j["actions"] if a["name"] == "idle"); done = {}
    for d in idle["directions"]:
        key = tuple(d["frames"])
        if key not in done:
            fs = list(dict.fromkeys(d["frames"])); best3 = None
            for a, b, c in itertools.permutations(fs, 3):
                if a > c: continue
                s = max(dist(a, b), dist(b, c))
                if best3 is None or s < best3[0]: best3 = (s, [a, b, c, b])
            if best3 and best3[0] <= LIMIT: done[key] = (best3[1], best3[0])
            else:
                s, a, b = min((dist(a, b), a, b) for a, b in itertools.combinations(fs, 2)); done[key] = ([a, b], s)
            print(name, list(key), "->", done[key][0], round(done[key][1]))
        seq = done[key][0]; d["frames"] = seq; d["ticks"] = [TICKS if len(seq) == 4 else TICKS + 8] * len(seq)
    json.dump(j, open(js, "w"), separators=(", ", ": "))
