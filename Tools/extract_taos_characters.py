"""Personagens de Tao's Adventure (DS): modelos com animacoes e spritesheets desenhadas a partir deles.

  python Tools/extract_taos_characters.py [Nome ...]        (sem nomes: todos os de CHARACTERS)

Saida em ../extracted_assets/taos_adventure/characters/<Nome>/:
  <codigo>.glb          modelo com esqueleto e animacoes
  <Nome>.png/.json      folha HD, 8 direcoes de verdade (linhas) x parado, andar e correr
  <Nome>_classic.png    a mesma folha em baixa resolucao, poucas cores
  <Nome>_gestures.png   as outras animacoes do modelo, de frente (uma por linha, lista em .json)

O jogo guarda os nomes (NPCName_Eng.xsr) e os modelos (chr_p_NN) sem uma tabela que ligue um ao outro;
a coluna `prova` diz de onde veio cada ligacao.
"""
import json
import math
import os
import re
import struct
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import build_taos_sprites as B
import extract_taos_monsters as X
import render_glb_sheet as G
import taos_pak as P
from inspect_taos_monster import UPSCAYL

OUT = X.OUT / "characters"
PAKS = ("GameData/TownFile.pak", "GameData/CharPack.pak")
SPOKEN, ORDER = "nome dito nas cenas", "ordem da lista de nomes e papel nas falas"
# nome: (modelo, parado, andar, correr, prova)
CHARACTERS = {
    "Gorsh": ("11", "_ntr", "_walk", "_004", SPOKEN),
    "Carl": ("08", "_ntr", "_walk", None, SPOKEN),
    "Min-Min": ("04", "_002", "_walk", "_004", SPOKEN),
    "Lot": ("03", "_ntr", "_walk", None, SPOKEN),
    "Jogh": ("31", "_002", "_003", None, ORDER),
    "Kusha": ("09", "_ntr", "_walk", None, ORDER),
    "C.K": ("32", "_002", "_003", None, ORDER),
    "Izam": ("19", "_002", "_003", "_004", SPOKEN),
    "Jarett": ("10", "_ntr", "_walk", "_004", SPOKEN),
    "Kanraka": ("33", "_002", "_003", None, SPOKEN),
    "Wooda": ("37", "_002", "_003", None, ORDER),
    "Porco": ("20", "_002", "_003", None, SPOKEN),
    "Chirco": ("21", "_002", "_003", None, SPOKEN),
    "Torco": ("22", "_002", "_003", None, SPOKEN),
    "Hausa": ("07", "_002", "_003", None, SPOKEN),
    "Pieth": ("06", "_002", "_003", None, SPOKEN),
}
EXTRA_BONE = {"08"}                   # Carl: parado e andar tem um osso extra no fim, que o apicula recusaria
# Linhas da folha: frente, frente-esquerda, esquerda, costas-esquerda, costas e o lado direito de verdade.
VIEWS = [0, 45, 90, 135, 180, 225, 270, 315]
# Ordem dos bancos de moradores do jogo; ele espelha as direcoes 3 a 5, por isso elas apontam para a esquerda.
BANK = [2, 1, 0, 1, 2, 3, 4, 3]
STEPS = {"idle": 4, "walk": 8, "run": 8}
TAO_PIXELS = 36                       # adultos com cerca de 40 px, perto do Koh classico (42); todos usam a mesma escala
HD, HD_CELL, HD_SS = 5, 324, 3
CLASSIC_CELL, CLASSIC_SS = 96, 6
PIVOT = 1 / 6
GESTURE, GESTURE_CELL, GESTURE_STEPS = 3, 240, 6


# ---------------------------------------------------------------- ROM
def collect(codes):
    files = X.rom_files(X.ROM.read_bytes())
    found = {c: {"anim": {}} for c in codes}
    for pak in PAKS:
        data = files[pak]
        for i in range(struct.unpack_from("<I", data, 16)[0]):
            at, size = struct.unpack_from("<II", data, 20 + 8 * i)
            if not size:
                continue
            try:
                raw = P.unpack(data[at:at + size])
            except Exception:
                continue
            m = re.search(rb"chr_[pP]_(\d\d)([A-Za-z0-9_]*)", raw[:900])
            if raw[:4] not in X.KINDS or not m or m[1].decode() not in found:
                continue
            slot, kind = found[m[1].decode()], X.KINDS[raw[:4]]
            if kind == "nsbca":
                slot["anim"].setdefault(m[2].decode() or "_x", raw)
            else:
                slot.setdefault(kind, raw)
    return found


def convert(folder, code, files):
    raw = X.OUT / "raw/characters"
    raw.mkdir(parents=True, exist_ok=True)
    folder.mkdir(parents=True, exist_ok=True)
    paths = []
    for name, data in [(".nsbmd", files["nsbmd"]), (".nsbtx", files["nsbtx"]),
                       *((k + ".nsbca", v) for k, v in files["anim"].items())]:
        paths.append(raw / f"chr_p_{code}{name}")
        paths[-1].write_bytes(data)
    subprocess.run([str(X.APICULA), "convert", *map(str, paths), "-f", "glb", "-o", str(folder), "--overwrite",
                    *(["--all-animations"] if code in EXTRA_BONE else [])],
                   capture_output=True, check=True, timeout=60)
    glb = folder / f"chr_p_{code}.glb"
    big = folder / "texture_4x.png"
    if not big.exists():
        src = folder / "texture.png"
        Image.fromarray((image_of(G.Glb(str(glb))) * 255).round().astype("u1")).save(src)
        subprocess.run([str(UPSCAYL / "bin/upscayl-bin.exe"), "-i", str(src), "-o", str(big), "-m",
                        str(UPSCAYL / "models"), "-n", "digital-art-4x", "-s", "4"], capture_output=True, check=True)
    return glb


def image_of(g):
    return g.image(next(m for m in g.j["materials"] if g.image(m) is not None))


# ---------------------------------------------------------------- modelo e desenho
class Figure:
    armor = None

    def __init__(self, glb, level):
        self.g = G.Glb(str(glb))
        self.names = [a["name"] for a in self.g.j["animations"]]
        parts, at, tris, mats = self.g.meshes(None, 0), 0, [], []
        for k, p in enumerate(parts):
            tris.append(p[3] + at)
            mats += [k] * len(p[3])
            at += len(p[0])
        q = np.concatenate([p[0] for p in parts])
        self.tri = np.concatenate(tris)
        self.corner_uv = np.concatenate([p[1] for p in parts])[self.tri]
        self.weld = np.unique(np.round(q, 4), axis=0, return_inverse=True)[1].reshape(-1)
        B.Model.level(self, level)
        self.mat = np.repeat(mats, level * level)
        self.wraps = [self.g.wrap(p[4]) for p in parts]
        self.double = np.array([bool(p[4].get("doubleSided")) for p in parts])[self.mat]
        small = image_of(self.g)
        folder = Path(glb).parent
        big = np.asarray(Image.open(folder / "texture_4x.png").convert("RGB")) / 255.0
        self.cut = small[..., 3].min() < .5
        self.tex = small[..., :3], big
        self.alpha = small[..., 3]

    def clip(self, suffix):
        return next(i for i, n in enumerate(self.names) if n.endswith(suffix))

    def seconds(self, clip):
        return max(self.g.acc(s["input"]).max() for s in self.g.j["animations"][clip]["samplers"])

    def pose(self, clip, t):
        return np.concatenate([p[0] for p in self.g.meshes(clip, t)])

    def draw(self, q, yaw, scale, size, origin, smooth):
        pos, nor, uv = B.Model.surface(self, q, smooth)
        turn = B.rotation(yaw)
        p, n = pos @ turn.T, nor @ turn.T
        x, y, z = p[..., 0] * scale + origin[0], origin[1] - p[..., 1] * scale, p[..., 2]
        d = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0])
        depth, ids = np.full((size, size), -1e9), np.full((size, size), -1)
        bars = np.zeros((size, size, 2))
        for t in np.nonzero((np.abs(d) > 1e-9) & (self.double | (d < 0)))[0]:
            u, v = x[t], y[t]
            x0, x1 = max(int(u.min()), 0), min(int(u.max()) + 2, size)
            y0, y1 = max(int(v.min()), 0), min(int(v.max()) + 2, size)
            if x0 >= x1 or y0 >= y1:
                continue
            gx, gy = np.arange(x0, x1) + .5 - u[0], (np.arange(y0, y1) + .5 - v[0])[:, None]
            w1 = (gx * (v[2] - v[0]) - (u[2] - u[0]) * gy) / d[t]
            w2 = ((u[1] - u[0]) * gy - gx * (v[1] - v[0])) / d[t]
            zz = (1 - w1 - w2) * z[t, 0] + w1 * z[t, 1] + w2 * z[t, 2]
            near = depth[y0:y1, x0:x1]
            m = (w1 >= -1e-7) & (w2 >= -1e-7) & (w1 + w2 <= 1 + 1e-7) & (zz > near)
            if self.cut and m.any():                     # partes recortadas pela transparencia da textura
                w = np.stack([1 - w1[m] - w2[m], w1[m], w2[m]], 1) @ uv[t]
                h, wd = self.alpha.shape
                s, r = self.wraps[self.mat[t]]
                m[m] = self.alpha[G.texel(w[:, 1], h, r), G.texel(w[:, 0], wd, s)] > .5
            if m.any():
                near[m], ids[y0:y1, x0:x1][m] = zz[m], t
                bars[y0:y1, x0:x1][m] = np.stack([w1[m], w2[m]], 1)
        hit = ids >= 0
        k, w = ids[hit], bars[hit]
        w = np.c_[1 - w.sum(1), w]
        at, nn = np.einsum("nc,ncx->nx", w, uv[k]), np.einsum("nc,ncx->nx", w, n[k])
        nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
        nn *= np.where(nn[:, 2:] < 0, -1, 1)
        val = np.zeros((len(k), 3))
        for g, wrap in enumerate(self.wraps):
            m = self.mat[k] == g
            if smooth:
                val[m] = B.bilinear(self.tex[1], at[m, 0], at[m, 1], wrap)
            else:
                h, wd = self.tex[0].shape[:2]
                val[m] = self.tex[0][G.texel(at[m, 1], h, wrap[1]), G.texel(at[m, 0], wd, wrap[0])]
        attr, normal = np.ones((size, size, 4)), np.zeros((size, size, 3))
        attr[hit, :3], normal[hit] = val, nn
        return attr, normal, depth, hit


def light(col, nor, depth, hit, height):
    """Luz leve, para manter as cores pintadas na textura, e contorno fino da propria cor."""
    lit = B.smooth_step(-.1, .9, (nor * [-.45, .72, .53]).sum(-1))
    col = col * (.8 + .26 * lit)[..., None] * (.78 + .22 * B.smooth_step(0, .5, nor[..., 2]))[..., None]
    deep = np.where(hit, depth, np.nan)
    step = np.zeros(hit.shape, bool)
    for ax in (0, 1):
        for s in (-1, 1):
            step |= np.nan_to_num(np.roll(deep, s, ax) - deep, nan=0) > .05 * height
    col = np.where((step & hit)[..., None], col * .5, col)
    out = B.grow(hit, 3) & ~hit
    col[out] = [.06, .05, .08]
    return col.clip(0, 1), (hit | out).astype(float)


_FIG = {}


def figure(glb, level):
    key = str(glb), level
    if key not in _FIG:
        _FIG[key] = Figure(glb, level)
    return _FIG[key]


def cel(args):
    glb, level, clip, t, yaw, scale, cell, ss, origin, smooth = args
    f = figure(glb, level)
    size = cell * ss
    a, n, d, h = f.draw(f.pose(clip, t), yaw, scale * ss, size, (origin[0] * ss, origin[1] * ss), smooth)
    if not smooth:                                       # classico: tres tons, sem brilho
        lit = np.clip((n * [-.45, .72, .53]).sum(-1), 0, 1)
        col = np.clip(a[..., :3] * np.where(lit > .55, 1.08, np.where(lit > .2, .88, .68))[..., None], 0, 1)
        s = B.shrink(np.dstack([col * h[..., None], h]), ss)
        alpha = s[..., 3:] >= .5
        out = np.where(alpha, s[..., :3] / np.maximum(s[..., 3:], 1e-6), 0)
        return np.dstack([out, alpha])
    col, alpha = light(a[..., :3], n, d, h, TAO_PIXELS * HD / scale)
    s = B.shrink(np.dstack([col * alpha[..., None], alpha]), ss)
    return np.dstack([s[..., :3] / np.maximum(s[..., 3:], 1e-6), s[..., 3]])


def picture(a):
    return Image.fromarray((a.clip(0, 1) * 255).round().astype("u1"), "RGBA")


def few_colours(img, n=31):
    a = np.asarray(img)
    solid = a[..., 3] > 0
    strip = Image.fromarray(a[solid][None, :, :3])
    out = a.copy()
    out[solid, :3] = np.asarray(strip.quantize(n, Image.Quantize.MEDIANCUT, dither=0).convert("RGB"))[0]
    return Image.fromarray(out)


def paste(cels, cell, columns):
    sheet = np.zeros((-(-len(cels) // columns) * cell, columns * cell, 4))
    for k, c in enumerate(cels):
        assert not c[[0, -1]][..., 3].any() and not c[:, [0, -1], 3].any(), f"celula {k} cortada"
        y, x = k // columns * cell, k % columns * cell
        sheet[y:y + cell, x:x + cell] = c
    return picture(sheet)


def tops(cels):
    """Linha opaca mais alta de cada quadro, contada de baixo (campo frameOpaqueTopPixels dos bancos)."""
    return [int(len(c) - np.nonzero((c[..., 3] > 16 / 255).any(1))[0][0]) for c in cels]


# ---------------------------------------------------------------- folhas
def build(name, glb, unit, pool):
    code, idle, walk, run, proof = CHARACTERS[name]
    f, folder = figure(glb, 1), glb.parent
    clips = [("idle", f.clip(idle)), ("walk", f.clip(walk))] + ([("run", f.clip(run))] if run else [])
    order = [(key, c, i / STEPS[key]) for key, c in clips for i in range(STEPS[key])]
    columns, feet = len(order), {"hd": HD_CELL * PIVOT, "classic": CLASSIC_CELL * PIVOT}
    jobs, small = [], []
    for yaw in VIEWS:
        turn = B.rotation(yaw)
        # Chao unico por vista: o pe mais baixo de parado e andar; o passo mantem o balanco do modelo.
        low = min((f.pose(c, t) @ turn.T)[:, 1].min() for key, c, t in order if key != "run")
        for key, c, t in order:
            jobs.append((str(glb), 2, c, t, yaw, unit * HD, HD_CELL, HD_SS,
                         (HD_CELL / 2, HD_CELL - feet["hd"] + low * unit * HD), True))
            small.append((str(glb), 1, c, t, yaw, unit, CLASSIC_CELL, CLASSIC_SS,
                          (CLASSIC_CELL / 2, CLASSIC_CELL - feet["classic"] + low * unit), False))
    hd, classic = list(pool.map(cel, jobs, chunksize=4)), list(pool.map(cel, small, chunksize=8))
    paste(hd, HD_CELL, columns).save(folder / f"{name}.png")
    few_colours(paste(classic, CLASSIC_CELL, columns)).save(folder / f"{name}_classic.png")
    bank, first = [], 0
    for key, c in clips:
        n = STEPS[key]
        tick = max(1, round(f.seconds(c) * 120 / n))     # o apicula exporta a 60 quadros/s; o passo so fica natural a 30
        bank.append({"key": key, "directions": [
            {"frames": [BANK[o] * columns + first + i for i in range(n)], "ticks": [tick] * n, "loop": True} for o in range(8)]})
        first += n
    others = [n for n in range(len(f.names)) if n not in [c for _, c in clips]]
    meta = {"cellSize": HD_CELL, "columns": columns, "frameCount": len(hd), "pivotX": .5, "pivotY": PIVOT, "ticksPerSecond": 60,
            "clips": bank, "frameOpaqueTopPixels": tops(hd),
            "source": {"game": "Tao's Adventure: Curse of the Demon Seal", "model": f"chr_p_{code}", "name_from": proof,
                       "rows": ["frente", "frente-esquerda", "esquerda", "costas-esquerda", "costas",
                                "costas-direita", "direita", "frente-direita"],
                       "animations": {k: f.names[c] for k, c in clips},
                       "gestures": [f.names[n] for n in others]}}
    (folder / f"{name}.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    meta["cellSize"], meta["frameOpaqueTopPixels"] = CLASSIC_CELL, tops(classic)
    (folder / f"{name}_classic.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    jobs, turn = [], B.rotation(0)
    for n in others:                                     # gestos: cada linha centrada no proprio movimento
        poses = [f.pose(n, i / GESTURE_STEPS) @ turn.T for i in range(GESTURE_STEPS)]
        lo, hi = np.min([p.min(0) for p in poses], 0), np.max([p.max(0) for p in poses], 0)
        s = min(unit * GESTURE, (GESTURE_CELL - 16) / (hi - lo)[:2].max())
        origin = GESTURE_CELL / 2 - (lo + hi)[0] / 2 * s, GESTURE_CELL - 8 + lo[1] * s
        jobs += [(str(glb), 2, n, i / GESTURE_STEPS, 0, s, GESTURE_CELL, 2, origin, True) for i in range(GESTURE_STEPS)]
    if jobs:
        # Duas animacoes por linha, para a folha nao ficar comprida demais.
        paste(list(pool.map(cel, jobs, chunksize=4)), GESTURE_CELL, GESTURE_STEPS * 2).save(folder / f"{name}_gestures.png")
    return len(hd), len(others)


def main():
    names = sys.argv[1:] or list(CHARACTERS)
    found = collect({CHARACTERS[n][0] for n in names} | {"00"})
    tao = X.OUT / "characters/chr_p_00"
    g = G.Glb(str(next(tao.glob("*.glb"))))
    q = np.concatenate([p[0] for p in g.meshes(None, 0)])
    unit = TAO_PIXELS / (q[:, 1].max() - q[:, 1].min())
    glbs = {}
    for n in names:
        code = CHARACTERS[n][0]
        glbs[n] = convert(OUT / n, code, found[code])
        lost = set(found[code]["anim"]) - {a["name"].split(code, 1)[1] for a in G.Glb(str(glbs[n])).j["animations"]}
        if lost:
            print(n, "animacoes de outro esqueleto, fora do modelo:", sorted(lost))
    with ProcessPoolExecutor(max(2, os.cpu_count() // 2)) as pool:
        for n in names:
            print(n, *build(n, glbs[n], unit, pool), flush=True)


if __name__ == "__main__":
    main()
