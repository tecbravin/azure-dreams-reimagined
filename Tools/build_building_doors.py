"""Draw one town door per building, coloured from that building's own exterior texture.

Palette = area-weighted colours of the wall faces (y > 0.6, no terrain) of the building mesh: Monsbaiya.obj
around the original doorway, or the construction .bytes mesh for lots built by the player.
Output: Resources/Town/Retail/Doors/<Style>.png (128x256, same UV use as the old video-cropped doors).
"""
import colorsys, collections, re, struct, uuid, sys
from pathlib import Path
from PIL import Image, ImageDraw

project = Path(__file__).resolve().parents[1]
assets = project / "Assets/AzureDreams"
doors = assets / "Resources/Town/Retail/Doors"
tex_dir = assets / "Resources/Town/Retail/Construction/Textures"
cons = assets / "Resources/Town/Retail/Construction"
obj = assets / "Models/Town/CapturedScenes/ad_model_town_min/Monsbaiya.obj"
TERRAIN = ("page_44_", "page_10_", "page_11_")
_tex = {}

def texture(name):
    if name not in _tex:
        p = tex_dir / (name + ".png")
        if not p.exists():
            p = assets / "Textures/Town/CapturedScenes/ad_model_town_min/textures" / (name + ".png")
        _tex[name] = Image.open(p).convert("RGBA") if p.exists() else None
    return _tex[name]

def sample(samples, name, uvs, weight=1.0):
    t = texture(name)
    if t is None:
        return
    u = sum(a for a, _ in uvs) / len(uvs); v = sum(b for _, b in uvs) / len(uvs)
    x = min(t.width - 1, max(0, int((u % 1.0) * t.width)))
    y = min(t.height - 1, max(0, int((1 - (v % 1.0)) * t.height)))
    r, g, b, a = t.getpixel((x, y))
    if a > 200:
        samples[(r >> 3, g >> 3, b >> 3)] += weight

def obj_samples(cx, cz, radius=3.2):
    V, VT, mat, s = [], [], None, collections.Counter()
    for line in obj.read_text().splitlines():
        if line.startswith("v "):
            x, y, z = map(float, line.split()[1:4]); V.append((64 - 64 * x, 64 * y, 64 - 64 * z))
        elif line.startswith("vt "):
            VT.append(tuple(map(float, line.split()[1:3])))
        elif line.startswith("usemtl "):
            mat = line.split()[1]
        elif line.startswith("f ") and mat and mat != "page_12_clut_29443" and not mat.startswith(TERRAIN):
            r = [t.split("/") for t in line.split()[1:]]
            vs = [V[int(a[0]) - 1] for a in r]
            fx = sum(v[0] for v in vs) / len(vs); fz = sum(v[2] for v in vs) / len(vs); fy = sum(v[1] for v in vs) / len(vs)
            if abs(fx - cx) < radius and -2.5 <= fz - cz <= 1.5 and 0.6 < fy < 6:
                sample(s, mat, [VT[int(a[1]) - 1] for a in r])
    return s

def bytes_samples(name):
    s = collections.Counter()
    d = (cons / (name + ".bytes")).read_bytes(); o = 0
    n = struct.unpack_from("<i", d, o)[0]; o += 4
    for _ in range(n):
        ln = d[o]; o += 1
        tex = d[o:o + ln].decode(); o += ln
        count = struct.unpack_from("<i", d, o)[0]; o += 4
        tris = []
        for i in range(count):
            x, y, z, u, v = struct.unpack_from("<5f", d, o); o += 20
            tris.append((y, (u, v)))
            if len(tris) == 3:
                if not tex.startswith(TERRAIN) and tex != "page_12_clut_29443" and 0.6 < sum(t[0] for t in tris) / 3 < 6:
                    sample(s, tex, [t[1] for t in tris])
                tris = []
    return s

def palette(samples):
    cols = [((r << 3) | 4, (g << 3) | 4, (b << 3) | 4, w) for (r, g, b), w in samples.items()]
    if not cols:
        return dict(wall=(190, 170, 130), accent=(120, 70, 40), dark=(50, 30, 20), trim=(220, 200, 150))
    def hsv(c): return colorsys.rgb_to_hsv(*(x / 255 for x in c[:3]))
    mid = [c for c in cols if 0.18 < hsv(c)[2] < 0.97]
    wall = max(mid or cols, key=lambda c: c[3])
    sat = [c for c in mid if hsv(c)[1] > 0.3 and c[3] > 0.02 * sum(k[3] for k in cols)]
    accent = max(sat, key=lambda c: c[3]) if sat else wall
    dark = min((c for c in cols if c[3] > 0.01 * sum(k[3] for k in cols)), key=lambda c: hsv(c)[2])
    light = max((c for c in cols if c[3] > 0.01 * sum(k[3] for k in cols)), key=lambda c: hsv(c)[2])
    return dict(wall=wall[:3], accent=accent[:3], dark=dark[:3], trim=light[:3])

def mix(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def shade(c, f): return tuple(max(0, min(255, int(x * f))) for x in c)

def leaf(pal, motif):
    W, H, S = 128, 256, 4
    im = Image.new("RGBA", (W * S, H * S)); d = ImageDraw.Draw(im)
    body = pal["accent"]
    h, sat, v = colorsys.rgb_to_hsv(*(x / 255 for x in body))
    body = tuple(int(x * 255) for x in colorsys.hsv_to_rgb(h, min(1.0, sat * 1.15), min(0.85, max(0.5, v))))
    frame = mix(pal["trim"], pal["wall"], 0.5)
    edge = shade(pal["dark"], 0.7)
    def R(x0, y0, x1, y1, f, o=None, w=2):
        d.rectangle([x0 * S, y0 * S, x1 * S, y1 * S], fill=f + (255,), outline=(o + (255,)) if o else None, width=w * S)
    R(0, 0, W - 1, H - 1, frame, edge, 3)                       # frame
    R(8, 8, W - 9, H - 1, body, edge, 2)                        # leaf
    if motif == "arch":                                          # rounded top
        d.pieslice([8 * S, -40 * S, (W - 9) * S, 90 * S], 180, 360, fill=frame + (255,))
        d.pieslice([14 * S, -30 * S, (W - 15) * S, 84 * S], 180, 360, fill=body + (255,), outline=edge + (255,), width=2 * S)
    pane = shade(body, 0.8); hi = shade(body, 1.18)
    def panel(x0, y0, x1, y1):
        R(x0, y0, x1, y1, pane, edge, 2); d.line([(x0 + 2) * S, (y0 + 2) * S, (x1 - 2) * S, (y0 + 2) * S], fill=hi + (255,), width=2 * S)
    gold = (230, 190, 70)
    if motif in ("round", "arch"):                               # restaurant / Rhodes: window above, panels below
        cx, cy, r = 64, 70, 28
        d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], fill=frame + (255,), outline=edge + (255,), width=3 * S)
        d.ellipse([(cx - r + 7) * S, (cy - r + 7) * S, (cx + r - 7) * S, (cy + r - 7) * S], fill=(150, 200, 225, 255), outline=edge + (255,), width=2 * S)
        d.line([cx * S, (cy - r + 7) * S, cx * S, (cy + r - 7) * S], fill=edge + (255,), width=2 * S)
        d.line([(cx - r + 7) * S, cy * S, (cx + r - 7) * S, cy * S], fill=edge + (255,), width=2 * S)
        panel(22, 118, 106, 232)
    elif motif == "star":                                        # fortune teller
        import math
        cx, cy = 64, 76
        pts = [(cx + (30 if i % 2 == 0 else 13) * math.sin(i * math.pi / 5), cy - (30 if i % 2 == 0 else 13) * math.cos(i * math.pi / 5)) for i in range(10)]
        d.polygon([(x * S, y * S) for x, y in pts], fill=gold + (255,), outline=edge + (255,))
        panel(22, 124, 106, 232)
    elif motif == "cross":                                       # clinic
        body_l = mix(pal["wall"], (255, 255, 255), 0.5)
        R(10, 10, W - 11, H - 2, body_l, edge, 2)
        R(54, 44, 74, 112, (210, 40, 50), edge, 1); R(30, 66, 98, 90, (210, 40, 50), edge, 1)
        panel(22, 130, 106, 232)
    elif motif == "sun":                                         # temple
        d.ellipse([34 * S, 40 * S, 94 * S, 100 * S], fill=gold + (255,), outline=edge + (255,), width=3 * S)
        d.ellipse([46 * S, 52 * S, 82 * S, 88 * S], fill=shade(gold, 0.8) + (255,))
        panel(22, 116, 106, 232)
    elif motif == "double":                                      # casino: double doors with studs
        d.line([64 * S, 8 * S, 64 * S, (H - 1) * S], fill=edge + (255,), width=4 * S)
        panel(16, 30, 58, 232); panel(70, 30, 112, 232)
        for yy in range(48, 224, 24):
            for xx in (24, 50, 78, 104): d.ellipse([(xx - 3) * S, (yy - 3) * S, (xx + 3) * S, (yy + 3) * S], fill=gold + (255,))
    elif motif == "books":                                       # library
        R(24, 30, 104, 100, pane, edge, 2)
        for i, bx in enumerate(range(30, 98, 12)):
            R(bx, 40 + (i % 3) * 4, bx + 9, 94, mix(pal["accent"], (240, 230, 200), 0.15 * (i % 4)), edge, 1)
        panel(22, 120, 106, 232)
    elif motif == "neon":                                        # arcade
        for i, c in enumerate(((255, 80, 160), (80, 220, 255), (255, 230, 90))):
            R(16, 36 + i * 22, 112, 48 + i * 22, c, edge, 1)
        panel(22, 124, 106, 232)
    else:
        panel(22, 30, 106, 232)
    if motif != "double":
        d.ellipse([88 * S, 150 * S, 100 * S, 162 * S], fill=gold + (255,), outline=edge + (255,), width=S)   # handle
    else:
        d.ellipse([54 * S, 150 * S, 60 * S, 162 * S], fill=gold + (255,)); d.ellipse([68 * S, 150 * S, 74 * S, 162 * S], fill=gold + (255,))
    return im.resize((W, H), Image.Resampling.LANCZOS)

# style -> (source, motif)
STYLES = {
    "Restaurant": (("obj", 84, 80), "round"),
    "Rhodes": (("obj", 85, 51), "round"),
    "Fortune": (("obj", 29, 80), "star"),
    "Hospital": (("obj", 16, 68), "cross"),
    "Temple": (("obj", 72, 38), "sun"),
    "Casino": (("bytes", "casino"), "double"),
    "Library": (("bytes", "library"), "books"),
    "Arcade": (("bytes", "arcade"), "neon"),
}

def write_meta(path):
    meta = path.with_suffix(path.suffix + ".meta")
    if not meta.exists():
        t = (doors / "Residence.png.meta").read_text(encoding="utf-8")
        meta.write_text(re.sub(r"(?m)^guid: \w+", f"guid: {uuid.uuid4().hex}", t), encoding="utf-8")

if __name__ == "__main__":
    only = set(sys.argv[1:])
    for style, (src, motif) in STYLES.items():
        if only and style not in only:
            continue
        s = obj_samples(src[1], src[2]) if src[0] == "obj" else bytes_samples(src[1])
        pal = palette(s)
        out = doors / f"{style}.png"
        leaf(pal, motif).save(out); write_meta(out)
        print(style, {k: "#%02x%02x%02x" % v for k, v in pal.items()}, sum(s.values()))
