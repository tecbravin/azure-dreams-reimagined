"""Reduz os atlas HD grandes (Monsters/HD e Town/Residents) para 75% e atualiza os JSON.

Fases (rodar nesta ordem):
  python Tools/downscale_hd_atlases.py --backup          # copia PNG originais + JSON para Validation/AtlasDownscale/Before
  python Tools/downscale_hd_atlases.py --json            # escala JSON (cellSize, frameRects, pixelsPerUnit / groundingPixels, pixelsPerUnitScale)
  python Tools/downscale_hd_atlases.py --png [--worker N --workers M]   # reduz PNG em Originals e regrava .dxt5z + .info
  python Tools/downscale_hd_atlases.py --manifest        # regenera hd_streamed.txt
  python Tools/downscale_hd_atlases.py --verify          # confere dimensoes PNG x JSON x info
Retomavel: cada PNG processado deixa um marcador em Validation/AtlasDownscale/done.
"""
import argparse, gzip, json, math, shutil, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
import build_streamed_hd_art as B

F = 0.75
RES = B.RES
ORIG = ROOT / "Validation/HdMove/Originals"
METAS = ROOT / "Validation/HdMove/Metas"
WORK = ROOT / "Validation/AtlasDownscale"
BEFORE = WORK / "Before"
DONE = WORK / "done"
JDONE = WORK / "json_done"
GROUPS = ["Monsters/HD", "Town/Residents"]


def pngs():
    for g in GROUPS:
        for p in sorted((ORIG / g).rglob("*.png")):
            if "_Lut_" in p.name or p.name.startswith("~"):
                continue
            yield p


def json_for(png):
    """JSON de layout que acompanha o atlas (None para a mascara de variante, que usa o JSON do atlas)."""
    rel = png.relative_to(ORIG)
    name = rel.name[:-len("_VariantMask.png")] if rel.name.endswith("_VariantMask.png") else rel.stem
    return RES / rel.parent / (name + ".json")


def backup():
    for p in pngs():
        d = BEFORE / "Originals" / p.relative_to(ORIG)
        if not d.exists():
            d.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(p, d)
    for p in pngs():
        j = json_for(p)
        d = BEFORE / "Json" / j.relative_to(RES)
        if j.exists() and not d.exists():
            d.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(j, d)
    for p in (B.MANIFEST,):
        d = BEFORE / p.name
        if not d.exists():
            shutil.copy2(p, d)
    print("backup ok")


def rect_scale(r):
    x0 = math.floor(r["x"] * F + 1e-6)
    y0 = math.floor(r["y"] * F + 1e-6)
    x1 = math.ceil((r["x"] + r["width"]) * F - 1e-6)
    y1 = math.ceil((r["y"] + r["height"]) * F - 1e-6)
    px = r["x"] + r["pivotX"] * r["width"]
    py = r["y"] + r["pivotY"] * r["height"]
    w, h = x1 - x0, y1 - y0
    r2 = dict(r)
    r2.update(x=x0, y=y0, width=w, height=h,
              pivotX=(px * F - x0) / w, pivotY=(py * F - y0) / h)
    return r2


def scale_json():
    seen = set()
    for p in pngs():
        j = json_for(p)
        if not j.exists() or j in seen:
            continue
        seen.add(j)
        marker = JDONE / j.relative_to(RES)
        if marker.exists():
            continue
        text = j.read_text(encoding="utf-8")
        d = json.loads(text)
        if "cellSize" not in d:
            continue
        cell = d["cellSize"]
        if (cell * F) != int(cell * F):
            print("cellSize nao divisivel:", j.name, cell)
            continue
        d["cellSize"] = int(cell * F)
        if "frameRects" in d:  # monstros
            d["pixelsPerUnit"] = d["pixelsPerUnit"] * F
            d["frameRects"] = [rect_scale(r) for r in d["frameRects"]]
        else:  # moradores
            d["pixelsPerUnitScale"] = d["pixelsPerUnitScale"] * F
            if "groundingPixels" in d:
                d["groundingPixels"] = d["groundingPixels"] * F
        indent = 2 if "\n  " in text else (1 if "\n " in text else None)
        j.write_text(json.dumps(d, indent=indent, ensure_ascii=False), encoding="utf-8")
        marker.parent.mkdir(parents=True, exist_ok=True)
        marker.write_text("ok")
    print("json ok", len(seen))


def resize(im, mask):
    w, h = im.size
    nw, nh = int(round(w * F)), int(round(h * F))
    arr = np.array(im.convert("RGBA")).astype(np.float32)
    if mask:
        return Image.fromarray(arr.astype(np.uint8)).resize((nw, nh), Image.BOX)
    a = arr[..., 3] / 255.0
    pm = arr.copy()
    pm[..., :3] *= a[..., None]
    chans = [Image.fromarray(pm[..., c]).resize((nw, nh), Image.LANCZOS) for c in range(4)]
    o = np.stack([np.array(c) for c in chans], -1)
    na = np.clip(o[..., 3], 0, 255)
    out = np.zeros_like(o)
    safe = np.maximum(na / 255.0, 1e-3)
    out[..., :3] = np.clip(o[..., :3] / safe[..., None], 0, 255)
    out[..., 3] = na
    return Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8), "RGBA")


def do_png(p):
    marker = DONE / p.relative_to(ORIG).with_suffix(".ok")
    if marker.exists():
        return False
    j = json_for(p)
    if not (JDONE / j.relative_to(RES)).exists():
        print("sem JSON escalado, pulando", p.name)
        return False
    mask = p.name.endswith("_VariantMask.png")
    src = Image.open(p)
    w, h = src.size
    cell = json.loads(j.read_text(encoding="utf-8"))["cellSize"]
    nw, nh = int(round(w * F)), int(round(h * F))
    if nw % cell and not mask:
        print("AVISO largura nao multipla da celula:", p.name, nw, cell)
    im = resize(src, mask)
    if "Hikewne" in p.name and not mask:
        rgb = im.convert("RGB").filter(ImageFilter.UnsharpMask(radius=1.5, percent=80, threshold=0))
        rgb.putalpha(im.getchannel("A"))
        im = rgb
    tmpng = p.with_name("~" + p.name)
    im.save(tmpng, optimize=False)
    rel = p.relative_to(ORIG)
    meta = METAS / (rel.as_posix() + ".meta")
    st = B.meta_settings(_MetaPath(meta))
    arr = B.load_source(tmpng, st)
    blob = gzip.compress(B.encode_chain(np.ascontiguousarray(np.flipud(arr)), st["mip"]), 6)
    dest = B.OUT / (rel.with_suffix("").as_posix() + B.EXT)
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(".tmp")
    tmp.write_bytes(blob)
    tmp.replace(dest)
    info = B.INFO / dest.relative_to(B.OUT).with_name(dest.name + ".info")
    info.parent.mkdir(parents=True, exist_ok=True)
    info.write_text("%d\t%d\t%d\t%d\t%d\t%d" % (arr.shape[1], arr.shape[0], st["mip"], st["filter"], st["wrap"],
                                              0 if st["srgb"] else 1))
    tmpng.replace(p)
    marker.parent.mkdir(parents=True, exist_ok=True)
    marker.write_text("ok")
    return True


class _MetaPath:
    """meta_settings le Path(str(png)+'.meta'); aqui o .meta ja esta pronto."""
    def __init__(self, meta): self.meta = meta
    def __str__(self): return str(self.meta)[:-5]


def verify():
    bad = 0
    for p in pngs():
        if not (DONE / p.relative_to(ORIG).with_suffix(".ok")).exists():
            print("pendente", p.name); bad += 1; continue
        w, h = Image.open(p).size
        rel = p.relative_to(ORIG).with_suffix("").as_posix()
        info = (B.INFO / (rel + B.EXT + ".info")).read_text().split("\t")
        iw, ih = int(info[0]), int(info[1])
        if p.name.endswith("_VariantMask.png"):
            ew, eh = max(4, w // 2), max(4, h // 2)
        else:
            ew, eh = w, h
        if (iw, ih) != (ew, eh):
            print("info diverge", p.name, (iw, ih), (ew, eh)); bad += 1
        j = json_for(p)
        if not p.name.endswith("_VariantMask.png") and j.exists():
            d = json.loads(j.read_text(encoding="utf-8"))
            if "frameRects" in d:
                if w != d["columns"] * d["cellSize"] or h != d["rows"] * d["cellSize"]:
                    print("JSON x PNG", p.name, (w, h), d["columns"], d["rows"], d["cellSize"]); bad += 1
                for r in d["frameRects"]:
                    if r["x"] < 0 or r["y"] < 0 or r["x"] + r["width"] > w or r["y"] + r["height"] > h or not (0 <= r["pivotX"] <= 1) or not (-0.5 <= r["pivotY"] <= 1):
                        print("rect fora", p.name, r); bad += 1; break
            else:
                rows = (d["frameCount"] + d["columns"] - 1) // d["columns"]
                if w < d["columns"] * d["cellSize"] or h < rows * d["cellSize"]:
                    print("JSON x PNG (morador)", p.name, (w, h), d["columns"], rows, d["cellSize"]); bad += 1
    print("verify: problemas =", bad)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--backup", action="store_true")
    a.add_argument("--json", action="store_true")
    a.add_argument("--png", action="store_true")
    a.add_argument("--manifest", action="store_true")
    a.add_argument("--verify", action="store_true")
    a.add_argument("--worker", type=int, default=0)
    a.add_argument("--workers", type=int, default=1)
    a.add_argument("--limit", type=int, default=0)
    o = a.parse_args()
    if o.backup: backup()
    if o.json: scale_json()
    if o.png:
        n = 0
        for i, p in enumerate(pngs()):
            if i % o.workers != o.worker:
                continue
            if do_png(p):
                n += 1
                print("ok", p.name, flush=True)
                if o.limit and n >= o.limit: break
        print("worker", o.worker, "fim", n)
    if o.manifest: B.write_manifest()
    if o.verify: verify()


if __name__ == "__main__":
    main()
