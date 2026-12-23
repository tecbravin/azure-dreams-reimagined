"""Folha de contato dos GLB do Nitro, sem GPU.

  python Tools/render_glb_sheet.py saida.png modelo.glb[@animacao[@0..1]] ...

`animacao` e o final do nome (ex.: 000). Ambiente: YAW, PITCH (graus), CELL, COLS.
"""
import io
import json
import math
import os
import struct
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image, ImageDraw

YAW, PITCH = float(os.environ.get("YAW", 35)), float(os.environ.get("PITCH", 15))
CELL, COLS = int(os.environ.get("CELL", 200)), int(os.environ.get("COLS", 10))
TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
SIZES = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, path):
        raw = open(path, "rb").read()
        n = struct.unpack_from("<I", raw, 12)[0]
        self.j = json.loads(raw[20:20 + n])
        self.bin = raw[28 + n:]
        self.dir = os.path.dirname(path)

    def acc(self, i):
        a = self.j["accessors"][i]
        v = self.j["bufferViews"][a["bufferView"]]
        t, c = np.dtype(TYPES[a["componentType"]]), SIZES[a["type"]]
        off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        step = v.get("byteStride") or t.itemsize * c
        idx = np.arange(a["count"])[:, None] * step + np.arange(t.itemsize * c)[None]
        out = np.frombuffer(self.bin, "u1")[off + idx].copy().view(t).reshape(a["count"], c)
        return out / float(np.iinfo(t).max) if a.get("normalized") else out.astype(float)

    def image(self, mat):
        t = mat.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if not t:
            return None
        im = self.j["images"][self.j["textures"][t["index"]]["source"]]
        if "uri" in im:
            src = os.path.join(self.dir, im["uri"])
        else:
            v = self.j["bufferViews"][im["bufferView"]]
            o = v.get("byteOffset", 0)
            src = io.BytesIO(self.bin[o:o + v["byteLength"]])
        return np.asarray(Image.open(src).convert("RGBA")) / 255.0

    def wrap(self, mat):
        t = self.j["textures"][mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]]
        s = self.j["samplers"][t["sampler"]] if "sampler" in t else {}
        return s.get("wrapS", 10497), s.get("wrapT", 10497)

    def world(self, anim, frac):
        trs = {}
        if anim is not None:
            a = self.j["animations"][anim]
            end = max(self.acc(s["input"]).max() for s in a["samplers"])
            for ch in a["channels"]:
                s = a["samplers"][ch["sampler"]]
                k, v = self.acc(s["input"])[:, 0], self.acc(s["output"])
                i = min(max(np.searchsorted(k, end * frac, "right") - 1, 0), len(k) - 1)
                trs[ch["target"]["node"], ch["target"]["path"]] = v[i]
        nodes = self.j["nodes"]
        out = [None] * len(nodes)

        def visit(i, parent):
            nd = nodes[i]
            if "matrix" in nd and not any((i, p) in trs for p in ("translation", "rotation", "scale")):
                m = np.array(nd["matrix"]).reshape(4, 4).T
            else:
                t = trs.get((i, "translation"), nd.get("translation", (0, 0, 0)))
                x, y, z, w = trs.get((i, "rotation"), nd.get("rotation", (0, 0, 0, 1)))
                s = trs.get((i, "scale"), nd.get("scale", (1, 1, 1)))
                m = np.eye(4)
                m[:3, :3] = np.array([
                    [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                    [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                    [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(s)
                m[:3, 3] = t
            out[i] = parent @ m
            for c in nd.get("children", ()):
                visit(c, out[i])

        for r in self.j["scenes"][0]["nodes"]:
            visit(r, np.eye(4))
        return out

    def meshes(self, anim=None, frac=0.0):
        """[(posicoes, uv, cor, indices, material)] ja na pose."""
        w, out = self.world(anim, frac), []
        for i, nd in enumerate(self.j["nodes"]):
            if "mesh" not in nd:
                continue
            for p in self.j["meshes"][nd["mesh"]]["primitives"]:
                at = p["attributes"]
                pos = self.acc(at["POSITION"])
                pos = np.c_[pos, np.ones(len(pos))]
                if "skin" in nd:
                    sk = self.j["skins"][nd["skin"]]
                    if "inverseBindMatrices" in sk:
                        inv = self.acc(sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
                    else:
                        inv = np.tile(np.eye(4), (len(sk["joints"]), 1, 1))
                    mats = np.array([w[j] @ inv[k] for k, j in enumerate(sk["joints"])])
                    q, s = np.zeros((len(pos), 3)), 0
                    while f"JOINTS_{s}" in at:
                        jo, we = self.acc(at[f"JOINTS_{s}"]).astype(int), self.acc(at[f"WEIGHTS_{s}"])
                        for c in range(4):
                            q += np.einsum("nij,nj->ni", mats[jo[:, c]], pos)[:, :3] * we[:, c:c + 1]
                        s += 1
                else:
                    q = (pos @ w[i].T)[:, :3]
                uv = self.acc(at["TEXCOORD_0"]) if "TEXCOORD_0" in at else np.zeros((len(pos), 2))
                col = self.acc(at["COLOR_0"])[:, :3] if "COLOR_0" in at else np.ones((len(pos), 3))
                mat = self.j["materials"][p["material"]] if "material" in p else {}
                out.append((q, uv, col, self.acc(p["indices"]).astype(int).reshape(-1, 3), mat))
        return out


def texel(u, dim, wrap):
    q = np.floor(u * dim).astype(int)
    if wrap == 33071:
        return np.clip(q, 0, dim - 1)
    if wrap == 33648:
        q %= 2 * dim
        return np.where(q >= dim, 2 * dim - 1 - q, q)
    return q % dim


def render(path, anim, frac):
    g = Glb(path)
    k = None
    if anim:
        k = next((i for i, a in enumerate(g.j.get("animations", [])) if a["name"].endswith(anim)), None)
    parts = g.meshes(k, frac)
    a, b = math.radians(-YAW), math.radians(PITCH)
    turn = np.array([[1, 0, 0], [0, math.cos(b), -math.sin(b)], [0, math.sin(b), math.cos(b)]]) @ \
        np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
    view = [t[0] @ turn.T for t in parts]
    used = np.concatenate([p[t[3]].reshape(-1, 3) for p, t in zip(view, parts)])
    lo, hi = used.min(0), used.max(0)
    n = CELL * 2
    scale = n * .92 / max((hi - lo)[:2].max(), 1e-6)
    mid = (lo + hi) / 2
    img = np.zeros((n, n, 3))
    img[:] = (.42, .45, .5)
    depth = np.full((n, n), -1e9)
    for p, (_, uv, col, ind, mat) in zip(view, parts):
        tex = g.image(mat)
        ws, wt = g.wrap(mat) if tex is not None else (0, 0)
        s = np.c_[(p[:, 0] - mid[0]) * scale + n / 2, n / 2 - (p[:, 1] - mid[1]) * scale, p[:, 2]]
        for tri in ind:
            v = s[tri]
            e1, e2 = v[1] - v[0], v[2] - v[0]
            d = e1[0] * e2[1] - e2[0] * e1[1]
            if abs(d) < 1e-9 or (d > 0 and not mat.get("doubleSided")):
                continue
            x0, y0 = np.maximum(np.floor(v[:, :2].min(0)).astype(int), 0)
            x1, y1 = np.minimum(np.ceil(v[:, :2].max(0)).astype(int) + 1, n)
            if x0 >= x1 or y0 >= y1:
                continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5 - v[0, 0], np.arange(y0, y1) + .5 - v[0, 1])
            w1, w2 = (X * e2[1] - e2[0] * Y) / d, (e1[0] * Y - X * e1[1]) / d
            w0 = 1 - w1 - w2
            z = w0 * v[0, 2] + w1 * v[1, 2] + w2 * v[2, 2]
            m = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (z > depth[y0:y1, x0:x1])
            if not m.any():
                continue
            bar = np.stack([w0[m], w1[m], w2[m]], 1)
            c = np.c_[bar @ col[tri], np.ones(len(bar))]
            if tex is not None:
                t = bar @ uv[tri]
                c = c * tex[texel(t[:, 1], tex.shape[0], wt), texel(t[:, 0], tex.shape[1], ws)]
            yy, xx = np.nonzero(m)
            keep = c[:, 3] > .1
            yy, xx, c = yy[keep] + y0, xx[keep] + x0, c[keep]
            img[yy, xx] = c[:, :3] * c[:, 3:] + img[yy, xx] * (1 - c[:, 3:])
            depth[yy, xx] = z[m][keep]
    out = Image.fromarray((img.clip(0, 1) * 255).astype("u1"))
    return out.resize((CELL, CELL), Image.LANCZOS)


def job(spec):
    p = spec.split("@")
    try:
        im = render(p[0], p[1] if len(p) > 1 else None, float(p[2]) if len(p) > 2 else 0.0)
    except Exception as ex:  # celula vermelha: o erro aparece na folha
        im = Image.new("RGB", (CELL, CELL), (160, 0, 0))
        ImageDraw.Draw(im).text((4, 60), f"{type(ex).__name__}\n{str(ex)[:60]}")
    label = os.path.basename(p[0])[:-4] + ("" if len(p) < 2 else " " + "@".join(p[1:]))
    ImageDraw.Draw(im).text((4, 3), label, fill=(255, 255, 0))
    return im


def main():
    specs = sys.argv[2:]
    with ProcessPoolExecutor(min(8, os.cpu_count())) as pool:
        cells = list(pool.map(job, specs))
    sheet = Image.new("RGB", (min(COLS, len(cells)) * CELL, -(-len(cells) // COLS) * CELL))
    for i, c in enumerate(cells):
        sheet.paste(c, (i % COLS * CELL, i // COLS * CELL))
    sheet.save(sys.argv[1])
    print(sys.argv[1], sheet.size)


if __name__ == "__main__":
    main()
