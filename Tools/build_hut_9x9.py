"""Monster Hut 9x9 (pedido do dono; o original para na 8x8): estica a malha capturada da 8x8 em uma vaga por lado.

As vagas da 8x8 repetem a cada 3 tiles (x 10..33, z 10..33). A sala cresce para x menor e z maior: o que fica
alem do corte anda 3 tiles e a faixa vizinha e repetida no espaco aberto. A porta e as vagas antigas nao mudam de
lugar. Materiais e texturas (inclusive HD) sao os da 8x8. Uso: python Tools/build_hut_9x9.py
"""
import json
import re
import uuid
from pathlib import Path

import numpy as np

PROJECT = Path(__file__).resolve().parents[1]
ROOMS = PROJECT / "Assets/AzureDreams/Resources/Town/Interiors"
SCENES = PROJECT / "Assets/AzureDreams/Scenes/Interiors"
OLD, NEW = "Interior_29_monster_hut_8x8", "Interior_2d_monster_hut_9x9"
STEP = 3


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, "azure-dreams-reimagined/" + NEW + "/" + name).hex


def stretch(points, uv, tris, axis, cut, grow_up):
    """Abre STEP tiles no corte. grow_up: a sala cresce para o lado maior do eixo."""
    centre = points[tris].mean(1)[:, axis]
    beyond = centre > cut if grow_up else centre < cut
    band = (centre > cut - STEP) & (centre <= cut) if grow_up else (centre < cut + STEP) & (centre >= cut)
    # Cada triangulo com os proprios vertices, para poder andar sozinho.
    p, t = points[tris].copy(), uv[tris].copy()
    move = np.zeros(3)
    move[axis] = STEP if grow_up else -STEP
    copy = p[band] + move
    p[beyond] += move
    return np.concatenate([p, copy]), np.concatenate([t, t[band]])


def main():
    source, target = ROOMS / OLD, ROOMS / NEW
    target.mkdir(exist_ok=True)
    data = json.loads((source / "geometry.json").read_text(encoding="utf-8"))
    points = np.array([[v["x"], v["y"], v["z"]] for v in data["vertices"]], float)
    uv = np.array([[v["x"], v["y"]] for v in data["uv"]], float)
    out = {"vertices": [], "uv": [], "surfaces": []}
    for surface in data["surfaces"]:
        p, t = points, uv
        tris = np.array(surface["triangles"]).reshape(-1, 3)
        for axis, cut, up in ((0, 13, False), (2, 31, True)):
            p, t = stretch(p, t, tris, axis, cut, up)
            tris = np.arange(len(p) * 3).reshape(-1, 3)
            p, t = p.reshape(-1, 3), t.reshape(-1, 2)
        rows, index = np.unique(np.round(np.hstack([p, t]), 6), axis=0, return_inverse=True)
        start = len(out["vertices"])
        out["vertices"] += [{"x": r[0], "y": r[1], "z": r[2]} for r in rows.tolist()]
        out["uv"] += [{"x": r[3], "y": r[4]} for r in rows.tolist()]
        out["surfaces"].append({"triangles": (index.reshape(-1) + start).tolist()})
    (target / "geometry.json").write_text(json.dumps(out, separators=(",", ":")), encoding="utf-8")

    grid = np.frombuffer((source / "heights.bytes").read_bytes(), "<i2").reshape(128, 128)      # [z, x], 1/256
    void = grid[0, 0]
    wide = np.full_like(grid, void)
    wide[:, 13 - STEP:] = grid[:, 13 - STEP:]
    wide[:, :13 - STEP] = grid[:, STEP:13]
    wide[:, 13 - STEP:13] = grid[:, 13:13 + STEP]
    tall = np.full_like(grid, void)
    tall[:31] = wide[:31]
    tall[31:31 + STEP] = wide[31 - STEP:31]
    tall[31 + STEP:] = wide[31:-STEP]
    (target / "heights.bytes").write_bytes(tall.tobytes())

    ids = {}
    for name in ("geometry.json", "heights.bytes"):
        meta = (source / (name + ".meta")).read_text(encoding="utf-8")
        ids[re.search(r"guid: (\w+)", meta)[1]] = guid(name)
        (target / (name + ".meta")).write_text(re.sub(r"guid: \w+", "guid: " + guid(name), meta), encoding="utf-8")
    folder = (ROOMS / (OLD + ".meta")).read_text(encoding="utf-8")
    (ROOMS / (NEW + ".meta")).write_text(re.sub(r"guid: \w+", "guid: " + guid("folder"), folder), encoding="utf-8")

    scene = (SCENES / (OLD + ".unity")).read_text(encoding="utf-8")
    for old, new in ids.items():
        assert old in scene
        scene = scene.replace(old, new)
    scene = scene.replace(OLD, NEW).replace("8X8", "9X9")
    (SCENES / (NEW + ".unity")).write_text(scene, encoding="utf-8", newline="\n")
    meta = (SCENES / (OLD + ".unity.meta")).read_text(encoding="utf-8")
    old_scene = re.search(r"guid: (\w+)", meta)[1]
    (SCENES / (NEW + ".unity.meta")).write_text(meta.replace(old_scene, guid("scene")), encoding="utf-8")

    path = PROJECT / "ProjectSettings/EditorBuildSettings.asset"
    text = path.read_bytes().decode("utf-8")
    if NEW not in text:
        found = re.search(r"  - enabled: 1\r?\n    path: [^\n]*" + OLD + r"\.unity\r?\n    guid: \w+\r?\n", text)
        text = text[:found.end()] + found[0].replace(OLD, NEW).replace(old_scene, guid("scene")) + text[found.end():]
        path.write_bytes(text.encode("utf-8"))
    path = ROOMS / "catalog.json"
    text = path.read_bytes().decode("utf-8")
    if NEW not in text:
        found = re.search(r"    \{\s*\"id\": \"" + OLD + r"\".*?\},\r?\n", text, re.S)
        text = text[:found.end()] + found[0].replace(OLD, NEW).replace("8X8", "9X9").replace("8x8", "9x9") + text[found.end():]
        json.loads(text)
        path.write_bytes(text.encode("utf-8"))
    p = np.array([[v["x"], v["y"], v["z"]] for v in out["vertices"]])
    print(NEW, "vertices", len(p), "x", p[:, 0].min(), p[:, 0].max(), "z", p[:, 2].min(), p[:, 2].max(),
          "triangulos", [len(s["triangles"]) // 3 for s in out["surfaces"]])


if __name__ == "__main__":
    main()
