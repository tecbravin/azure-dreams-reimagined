#!/usr/bin/env python3
"""Repoint GUID references of byte-identical PNGs (same importer settings, outside Resources/StreamingAssets) to one canonical copy.
Duplicates stay on disk (mtl/paths untouched); unreferenced non-Resources textures are not built.
Backups: Validation/DedupePng/Before/<relpath>; plan: Validation/DedupePng/plan.json. Revert: --revert."""
import os, re, sys, json, hashlib, shutil, collections, time
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(root)
BK = "Validation/DedupePng/Before"; PLAN = "Validation/DedupePng/plan.json"
if "--revert" in sys.argv:
    n = 0
    for r, d, fs in os.walk(BK):
        for f in fs:
            src = os.path.join(r, f); dst = os.path.relpath(src, BK); shutil.copyfile(src, dst); n += 1
    print("restored", n); sys.exit()
SKIP = ("/Resources/", "/StreamingAssets/", "/Editor/", "/Tests/", "/_Recovery/")
def norm(p):
    t = open(p + ".meta", errors="ignore").read().splitlines()
    return "\n".join(l for l in t if not re.match(r"\s*(guid|timeCreated|licenseType|userData|assetBundleName|assetBundleVariant):", l))
CACHE = "Validation/DedupePng/groups.json"
by = collections.defaultdict(list)
for r, d, fs in (os.walk("Assets") if not os.path.exists(CACHE) else []):
    for f in fs:
        if f.lower().endswith(".png"):
            p = os.path.join(r, f).replace("\\", "/")
            try: s = os.path.getsize(p)
            except: continue
            if s > 2048 and os.path.exists(p + ".meta") and not any(x in "/" + p for x in SKIP): by[s].append(p)
mapping = {}; groups = []
if os.path.exists(CACHE):
    groups = json.load(open(CACHE))
    for g in groups:
        for p in g["dups"]: mapping[g["gid"][p]] = g["gid"][g["canon"]]
for s, ps in by.items():
    if len(ps) < 2: continue
    h = collections.defaultdict(list)
    for p in ps: h[(hashlib.md5(open(p, "rb").read()).hexdigest(), hashlib.md5(norm(p).encode()).hexdigest())].append(p)
    for v in h.values():
        if len(v) < 2: continue
        gid = {}
        for p in v:
            m = re.search(r"guid: ([0-9a-f]{32})", open(p + ".meta").read())
            if m: gid[p] = m.group(1)
        if len(gid) < 2: continue
        canon = min(gid, key=lambda p: (len(p), p))
        groups.append({"canon": canon, "dups": [p for p in gid if p != canon], "bytes": s, "gid": gid})
        for p, g in gid.items():
            if p != canon: mapping[g] = gid[canon]
if not os.path.exists(CACHE): json.dump(groups, open(CACHE, "w"))
print("groups", len(groups), "dup guids", len(mapping), "bytes freed in build (if all were shipped) MB", round(sum(g["bytes"] * len(g["dups"]) for g in groups) / 1e6, 1))
EXTS = (".unity", ".prefab", ".mat", ".asset", ".anim", ".controller", ".overrideController", ".spriteatlas", ".playable", ".mixer", ".lighting", ".renderTexture", ".flare")
rx = re.compile(r"guid: ([0-9a-f]{32})"); t0 = time.time(); skipped_bin = 0
DONE = "Validation/DedupePng/done.json"
state = json.load(open(DONE)) if os.path.exists(DONE) else {"scanned": [], "changed": {}}
scanned = set(state["scanned"]); changed = state["changed"]; finished = True
for r, d, fs in os.walk("Assets"):
    for f in fs:
        if not f.endswith(EXTS): continue
        p = os.path.join(r, f).replace("\\", "/")
        if p in scanned: continue
        if time.time() - t0 > 140: finished = False; break
        b = open(p, "rb").read()
        if not b.startswith(b"%YAML"):
            skipped_bin += 1; continue
        txt = b.decode("latin1")
        cnt = [0]
        def sub(m):
            g = m.group(1)
            if g in mapping: cnt[0] += 1; return "guid: " + mapping[g]
            return m.group(0)
        new = rx.sub(sub, txt)
        if cnt[0]:
            bp = os.path.join(BK, p); os.makedirs(os.path.dirname(bp), exist_ok=True)
            if not os.path.exists(bp): shutil.copyfile(p, bp)
            open(p, "wb").write(new.encode("latin1")); changed[p] = cnt[0]
        scanned.add(p)
json.dump({"scanned": sorted(scanned), "changed": changed}, open(DONE, "w"))
if not finished: print("PARTIAL - rerun", len(scanned), "files scanned so far"); sys.exit()
meta_hits = []; hx = re.compile(r"[0-9a-f]{32}")
for r, d, fs in os.walk("Assets"):
    for f in fs:
        if f.endswith(".meta") and not f.lower().endswith(".png.meta") and not f.endswith((".cs.meta", ".dll.meta", ".json.meta", ".txt.meta", ".bytes.meta")):
            p = os.path.join(r, f)
            try:
                if mapping.keys() & set(hx.findall(open(p, errors="ignore").read())): meta_hits.append(p)
            except: pass
json.dump({"groups": [{k: v for k, v in g.items() if k != "gid"} for g in groups], "changed_files": changed, "meta_refs_not_rewritten": meta_hits}, open(PLAN, "w"), indent=1)
print("files rewritten", len(changed), "refs replaced", sum(changed.values()), "binary assets skipped", skipped_bin, "meta refs", len(meta_hits), "secs", round(time.time() - t0))
