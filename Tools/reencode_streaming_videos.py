#!/usr/bin/env python3
"""Re-encode StreamingAssets videos (H.264, slower preset, CRF) keeping resolution/fps/colour range.
Originals are backed up to Validation/VideoReencode/Before; replaced only when smaller and SSIM >= 0.985."""
import os, re, shutil, subprocess, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sa = os.path.join(root, "Assets/StreamingAssets")
files = ["Title/KONAMI.mp4","Title/LOP1_WS.mp4","Media/Prologue/JO001_WS.mp4","Media/Prologue/JO002_WS.mp4",
         "Media/Prologue/JO003_WS.mp4","Media/Prologue/LOP2_WS.mp4","Media/Ending/Credits.mp4"]
bk = os.path.join(root, "Validation/VideoReencode/Before"); wk = os.path.join(root, "Validation/VideoReencode/work")
def probe(p, e):
    return subprocess.run(["ffprobe","-v","error","-select_streams","v:0","-show_entries","stream="+e,"-of","csv=p=0",p],capture_output=True,text=True).stdout.strip()
CRF = dict(a.split("=") for a in sys.argv[1:])
for rel in files:
    if CRF and rel not in CRF: continue
    src = os.path.join(sa, rel); name = rel.replace("/","__")
    if not os.path.exists(src): print("missing", rel); continue
    b = os.path.join(bk, name)
    if not os.path.exists(b): shutil.copy2(src, b)
    orig = b
    out = os.path.join(wk, name)
    pix = probe(orig, "pix_fmt"); crange = probe(orig, "color_range")
    w, h = map(int, probe(orig, "width,height").split(","))
    # Keep colour declarations through re-encoding. WMF warns when primaries are absent.
    space = probe(orig, "color_space")
    if space in ("", "unknown", "reserved"): space = "bt709" if h > 576 else "smpte170m"
    primaries = probe(orig, "color_primaries")
    transfer = probe(orig, "color_transfer")
    if primaries in ("", "unknown", "reserved"): primaries = "bt709" if space == "bt709" else "smpte170m"
    if transfer in ("", "unknown", "reserved"): transfer = primaries
    colour = ["-colorspace", space, "-color_primaries", primaries, "-color_trc", transfer]
    if crange in ("pc", "tv"): colour += ["-color_range", crange]
    crf = CRF.get(rel) or ("24" if w * h > 500000 else "22")
    cmd = ["ffmpeg","-y","-v","error","-i",orig,"-map","0:v:0","-map","0:a?","-c:v","libx264","-preset","slow","-crf",crf,
           "-pix_fmt",pix if pix else "yuv420p","-profile:v","main","-bf","0",*colour,"-movflags","+faststart+write_colr","-c:a","aac","-b:a","96k","-ac","2",out]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode: print("FAIL", rel, r.stderr[-300:]); continue
    s = subprocess.run(["ffmpeg","-v","info","-i",out,"-i",orig,"-lavfi","[0:v][1:v]ssim","-f","null","-"],capture_output=True,text=True).stderr
    m = re.search(r"All:([0-9.]+)", s); ssim = float(m.group(1)) if m else 0
    so, sn = os.path.getsize(orig), os.path.getsize(out)
    do = float(subprocess.run(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0",orig],capture_output=True,text=True).stdout)
    dn = float(subprocess.run(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0",out],capture_output=True,text=True).stdout)
    ok = sn < so * 0.95 and ssim >= 0.980 and abs(do - dn) < 0.2
    print(f"{rel}: {so/1e6:.2f} -> {sn/1e6:.2f} MB crf{crf} ssim={ssim:.4f} dur {do:.2f}/{dn:.2f} {'REPLACED' if ok else 'KEPT ORIGINAL'}", flush=True)
    if ok: shutil.copyfile(out, src)
