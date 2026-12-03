"""U-Boat HD: paint the tail propeller the native sprite has on the back of the hull (end-on hub with a cross of blades).
Visible poses only: back (poses 60-74), back-diagonal (45-59) and side (30-44); front and front-diagonal poses hide it.
Frame rects are Unity-style (y from the bottom). The propeller is clipped to the hull silhouette; the variant mask is cleared
under it so it stays neutral metal in every palette.
Usage: add_uboat_tail_propeller.py <UBoat.png> <UBoat_VariantMask.png> <UBoat.json> <out.png> <out_mask.png>"""
import json, sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
src, msrc, js, out, mout = sys.argv[1:6]
atlas = Image.open(src).convert("RGBA"); mask = Image.open(msrc).convert("RGBA"); H = atlas.height
rects = json.load(open(js))["frameRects"]
S = 4; N = 400   # supersample, unit canvas size in px at 1x (radius 1 = N/2)

def render_propeller():
    """Front view of the propeller on a (N*S)^2 canvas, unit radius = N*S/2."""
    W = N * S; c = W / 2; U = W / 2
    layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    for k in range(4):
        ang = math.radians(45 + 90 * k)
        ux, uy = math.cos(ang), math.sin(ang); vx, vy = -uy, ux
        L0, L1, w0, w1 = 0.18, 0.98, 0.14, 0.25          # root/tip distance and half widths (blade widens to the tip)
        pts = [(L0, -w0), (L1, -w1 * 0.9), (L1 + 0.04, 0), (L1, w1 * 0.9), (L0, w0)]
        poly = [(c + (ux * a + vx * b) * U, c + (uy * a + vy * b) * U) for a, b in pts]
        blade = Image.new("RGBA", (W, W), (0, 0, 0, 0)); d = ImageDraw.Draw(blade)
        d.polygon(poly, fill=(92, 104, 124, 255))
        # lit half of the blade (twist): same polygon, shifted toward the light side
        lit = [(c + (ux * a + vx * max(b, 0) * 1.0) * U, c + (uy * a + vy * max(b, 0) * 1.0) * U) for a, b in [(L0, 0)] + pts[1:4] + [(L0, 0)]]
        d.polygon(lit, fill=(158, 172, 196, 255))
        edge = blade.split()[3].filter(ImageFilter.MaxFilter(2 * S + 1))
        rim = Image.new("RGBA", (W, W), (22, 30, 48, 255)); rim.putalpha(edge)
        rim.alpha_composite(blade); layer.alpha_composite(rim)
    # hub: dark ring, metal dome, highlight, bolt
    hub = Image.new("RGBA", (W, W), (0, 0, 0, 0)); d = ImageDraw.Draw(hub)
    r = 0.25 * U
    d.ellipse((c - r * 1.12, c - r * 1.12, c + r * 1.12, c + r * 1.12), fill=(20, 28, 44, 255))
    yy, xx = np.mgrid[0:W, 0:W]
    dist = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / r
    lightd = np.sqrt((xx - (c - 0.35 * r)) ** 2 + (yy - (c - 0.4 * r)) ** 2) / r
    t = np.clip(lightd / 1.5, 0, 1)[..., None]
    col = (np.array([225, 236, 250]) * (1 - t) + np.array([48, 62, 92]) * t)
    dome = np.dstack([col, (dist <= 1).astype(float) * 255]).astype(np.uint8)
    hub.alpha_composite(Image.fromarray(dome, "RGBA"))
    d.ellipse((c - r * 0.2, c - r * 0.2, c + r * 0.2, c + r * 0.2), fill=(36, 46, 70, 255))
    d.ellipse((c - r * 0.2, c - r * 0.2, c, c), fill=(150, 165, 195, 255))
    layer.alpha_composite(hub)
    return layer.resize((N * 2, N * 2), Image.Resampling.LANCZOS)   # 2x supersample kept for the final resize

PROP = render_propeller()   # unit radius = N px (canvas 2N)

def body_fit(arr_alpha):
    h, w = arr_alpha.shape; k = int(0.2 * min(w, h)) | 1
    m = Image.fromarray(((arr_alpha > 128) * 255).astype(np.uint8))
    m = m.filter(ImageFilter.MinFilter(k)).filter(ImageFilter.MaxFilter(k))
    a = np.asarray(m) > 0; ys, xs = np.where(a)
    return (xs.min() + xs.max() + 1) / 2, (ys.min() + ys.max() + 1) / 2, (xs.max() - xs.min() + 1) / 2, (ys.max() - ys.min() + 1) / 2

GROUPS = {4: (0.0, 1.0), 3: (0.42, 0.66), 2: (0.82, 0.22)}   # group -> (hub offset in hull radii, horizontal squash)
for pose in range(75):
    g = pose // 15
    if g not in GROUPS: continue
    dx_r, squash = GROUPS[g]
    r = rects[pose]; x, w, h = r["x"], r["width"], r["height"]; y = H - r["y"] - h
    box = (x, y, x + w, y + h)
    crop = atlas.crop(box); a = np.asarray(crop)[..., 3]
    cx, cy, rx, ry = body_fit(a)
    rad = float(0.6 * min(rx, ry))                               # blade tip radius in px
    px, py = cx + dx_r * rx, cy + 0.04 * ry
    sw, sh = max(2, int(round(2 * rad * squash))), max(2, int(round(2 * rad)))
    prop = PROP.resize((sw, sh), Image.Resampling.LANCZOS)
    layer = Image.new("RGBA", crop.size, (0, 0, 0, 0)); layer.alpha_composite(prop, (int(round(px - sw / 2)), int(round(py - sh / 2))))
    la = np.asarray(layer).astype(float); la[..., 3] = la[..., 3] * (a / 255.0)   # clip to the hull
    # soft contact shadow under the propeller so it sits on the hull
    sh_a = Image.fromarray(la[..., 3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(float(max(1.5, rad * 0.06))))
    shadow = np.asarray(sh_a).astype(float) * 0.35 * (a / 255.0)
    base = np.asarray(crop).astype(float)
    base_rgb = base[..., :3] * (1 - (shadow / 255.0)[..., None])
    crop_sh = Image.fromarray(np.dstack([np.clip(base_rgb, 0, 255), base[..., 3]]).astype(np.uint8), "RGBA")
    crop_sh.alpha_composite(Image.fromarray(la.astype(np.uint8), "RGBA"))
    atlas.paste(crop_sh, box[:2])
    # variant mask: neutral under the propeller
    mc = np.asarray(mask.crop(box)).copy(); mc[la[..., 3] > 40, 3] = 0
    mask.paste(Image.fromarray(mc, "RGBA"), box[:2])
    print(pose, "g", g, "hull", round(cx), round(cy), round(rx), round(ry), flush=True)
atlas.save(out); mask.save(mout)
