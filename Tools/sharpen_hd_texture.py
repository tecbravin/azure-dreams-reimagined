"""Unsharp-mask an HD monster atlas (RGB only, alpha untouched) and rewrite its streamed blob in place.
Usage: <species> [--radius=1.6] [--percent=140]  (source = Validation/HdMove/Originals, never modified)"""
import gzip, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
sys.path.insert(0, str(Path(__file__).resolve().parent))
_argv = sys.argv; sys.argv = sys.argv[:1]
import build_streamed_hd_art as B
sys.argv = _argv
P = Path(__file__).resolve().parents[1]
opts = dict(a.lstrip("-").split("=") for a in sys.argv[1:] if a.startswith("--"))
radius = float(opts.get("radius", 1.6)); percent = int(opts.get("percent", 140))
for name in [a for a in sys.argv[1:] if not a.startswith("--")]:
    png = P / f"Validation/HdMove/Originals/Monsters/HD/{name}.png"
    meta = P / f"Validation/HdMove/Metas/Monsters/HD/{name}.png.meta"
    t = meta.read_text(encoding="utf-8", errors="ignore")
    import re
    g = lambda k, d: int(m.group(1)) if (m := re.search(r"\n\s*" + k + r": (-?\d+)", t)) else d
    st = dict(mip=g("enableMipMap", 0), bleed=g("alphaIsTransparency", 0))
    im = Image.open(png).convert("RGBA"); a = im.getchannel("A")
    # fill transparent pixels with nearby colour first so the blur does not pull in dark fringe
    rgb = B.bleed(np.array(im)) if True else np.array(im)
    rgb = Image.fromarray(rgb[..., :3]).filter(ImageFilter.UnsharpMask(radius=radius, percent=percent, threshold=1))
    out = np.array(Image.merge("RGBA", (*rgb.split(), a)))
    if st["bleed"]: out = B.bleed(out)
    blob = gzip.compress(B.encode_chain(np.ascontiguousarray(np.flipud(out)), st["mip"]), 6)
    dest = P / f"Assets/StreamingAssets/HdArt/Monsters/HD/{name}.dxt5z"
    with open(dest, "r+b") as f:
        f.write(blob); f.truncate()
    print(name, "blob", len(blob))
