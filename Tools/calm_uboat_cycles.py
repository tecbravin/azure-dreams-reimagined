"""U-Boat HD: reduce morphing in the idle/walk loops. The 4 AI-drawn poses per direction differ a lot (fins, outline), so for each
direction keep only the largest subset of its 4 poses whose consecutive silhouette steps stay under a limit, in the order that
minimises the biggest step, and hold each pose longer. Usage: <UBoat.png> <UBoat.json> [limit=5500] [ticks=14]"""
import itertools, json, sys
import numpy as np
from PIL import Image
png, js = sys.argv[1:3]; LIMIT = float(sys.argv[3]) if len(sys.argv) > 3 else 5500; TICKS = int(sys.argv[4]) if len(sys.argv) > 4 else 14
j = json.load(open(js)); im = Image.open(png).convert("RGBA"); H = im.height; cache = {}
def fr(f, S=400):
    if f in cache: return cache[f]
    r = j["frameRects"][f]; y = H - r["y"] - r["height"]; c = im.crop((r["x"], y, r["x"] + r["width"], y + r["height"]))
    out = Image.new("RGBA", (S, S)); out.paste(c, (int(S / 2 - r["pivotX"] * r["width"]), S - r["height"] - int(r["pivotY"] * r["height"]) - 10))
    cache[f] = np.asarray(out).astype(float)[..., 3] / 255; return cache[f]
def dist(a, b): return float(np.abs(fr(a) - fr(b)).sum())
def best_cycle(frames):
    for k in (4, 3, 2):
        best = None
        for subset in itertools.combinations(frames, k):
            first, rest = subset[0], subset[1:]
            for perm in itertools.permutations(rest):
                order = (first,) + perm
                step = max(dist(order[i], order[(i + 1) % k]) for i in range(k))
                if best is None or step < best[0]: best = (step, order)
        if best[0] <= LIMIT or k == 2: return list(best[1]), best[0]
for name in ("idle", "walk"):
    action = next(a for a in j["actions"] if a["name"] == name); cycles = {}
    for d in action["directions"]:
        key = tuple(d["frames"])
        if key not in cycles: cycles[key] = best_cycle(list(dict.fromkeys(d["frames"])))
        order, step = cycles[key]
        if len(order) == 2: order = order + order[:0]            # ping-pong between the two closest poses
        d["frames"] = order; d["ticks"] = [TICKS] * len(order)
    for key, (order, step) in cycles.items(): print(name, key, "->", order, round(step))
json.dump(j, open(js, "w"), separators=(", ", ": "))
