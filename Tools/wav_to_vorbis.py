#!/usr/bin/env python3
"""Convert Assets/**/*.wav to Vorbis (.ogg, libvorbis q6), keeping the .meta/GUID (renamed to .ogg.meta).
If an .ogg twin of the same length already exists the WAV is just retired. WAVs are moved to
../Old Files/Reimagined wav originals 2026-12-02/<path under Assets> (backup). Resumable; log in Validation/WavToVorbis/log.json."""
import os, sys, json, shutil, subprocess, time
from concurrent.futures import ThreadPoolExecutor
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); os.chdir(root)
OLD = os.path.join("..", "Old Files", "Reimagined wav originals 2026-12-02")
os.makedirs("Validation/WavToVorbis", exist_ok=True)
wavs = []
for r, d, fs in os.walk("Assets"):
    for f in fs:
        if f.lower().endswith(".wav"): wavs.append(os.path.join(r, f).replace("\\", "/"))
def dur(p):
    o = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p], capture_output=True, text=True).stdout.strip()
    try: return float(o)
    except: return -1
def retire(p):
    dst = os.path.join(OLD, os.path.relpath(p, "Assets")); os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.move(p, dst)
    if os.path.exists(p + ".meta"): shutil.move(p + ".meta", dst + ".meta")
def work(p):
    ogg = p[:-4] + ".ogg"; t = time.time()
    dw = dur(p)
    if dw <= 0: return (p, "bad-wav", 0, 0)
    if os.path.exists(ogg):
        if abs(dur(ogg) - dw) <= 0.15:
            so = os.path.getsize(p); retire(p); return (p, "twin-retired", so, os.path.getsize(ogg))
        return (p, "twin-length-mismatch", 0, 0)
    tmp = "Validation/WavToVorbis/" + str(abs(hash(p))) + ".ogg"
    r = subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", p, "-vn", "-c:a", "libvorbis", "-q:a", "6", tmp], capture_output=True, text=True)
    if r.returncode or abs(dur(tmp) - dw) > 0.15:
        if os.path.exists(tmp): os.remove(tmp)
        return (p, "encode-failed", 0, 0)
    so = os.path.getsize(p); shutil.move(tmp, ogg)
    if os.path.exists(p + ".meta"):
        meta = p + ".meta"; shutil.copyfile(meta, ogg + ".meta")
    retire(p)
    return (p, "converted", so, os.path.getsize(ogg))
t0 = time.time(); res = []
with ThreadPoolExecutor(6) as ex:
    for x in ex.map(work, wavs):
        res.append(x)
json.dump(res, open("Validation/WavToVorbis/log.json", "w"))
import collections
c = collections.Counter(x[1] for x in res); print(dict(c), "secs", round(time.time() - t0))
print("MB before", round(sum(x[2] for x in res) / 1e6, 1), "after", round(sum(x[3] for x in res) / 1e6, 1))
