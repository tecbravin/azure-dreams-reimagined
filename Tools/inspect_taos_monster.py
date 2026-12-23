"""Ficha de um monstro de Tao's Adventure, para preparar as folhas de sprites.

  python Tools/inspect_taos_monster.py 57

Mostra malhas, texturas e clipes, e grava em ArtExperiments/<Nome>HD: clips.png (cada clipe em 9 instantes),
texture.png (ampliada sem filtro) e texture_4x.png (upscayl digital-art, usada no Redesigned).
"""
import glob
import json
import os
import subprocess
import sys
from pathlib import Path

os.environ.setdefault("CELL", "130")
os.environ.setdefault("COLS", "18")
sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_glb_sheet as G
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
TAO = PROJECT.parent / "extracted_assets/taos_adventure"
UPSCAYL = PROJECT.parent / "Tools/upscayl-2.15.0-win/resources"


def main():
    index = int(sys.argv[1])
    info = json.loads((TAO / "monsters.json").read_text(encoding="utf-8"))[index]
    folder = TAO / "monsters" / info["folder"]
    out = PROJECT / "ArtExperiments" / (info["folder"][3:].replace("_", "") + "HD")
    out.mkdir(parents=True, exist_ok=True)
    glb = folder / info["glb"]
    g = G.Glb(str(glb))
    print(info["name"], "|", info.get("description"), "|", info.get("rawStats"))
    for q, uv, col, tri, mat in g.meshes(0, 0):
        print(mat["name"], "duas faces" if mat.get("doubleSided") else "uma face", mat["pbrMetallicRoughness"], len(tri),
              "tri", q.min(0).round(2), q.max(0).round(2), "uv", uv.min(0).round(2), uv.max(0).round(2), "wrap",
              g.wrap(mat) if "baseColorTexture" in mat["pbrMetallicRoughness"] else None, "cor", col.min().round(2))
    clips = [(a["name"][-3:], round(max(g.acc(s["input"]).max() for s in a["samplers"]) * 60)) for a in g.j["animations"]]
    print("clipes (numero, ticks a 60/s):", clips)
    png = next(iter(glob.glob(str(folder / "*.png"))))
    im = Image.open(png)
    print("textura", im.size, im.mode, "alfa minimo", im.convert("RGBA").getchannel("A").getextrema()[0])
    im.convert("RGBA").resize((im.width * 640 // im.height, 640), 0).save(out / "texture.png")
    subprocess.run([str(UPSCAYL / "bin/upscayl-bin.exe"), "-i", png, "-o", str(out / "texture_4x.png"),
                    "-m", str(UPSCAYL / "models"), "-n", "digital-art-4x", "-s", "4"], capture_output=True, check=True)
    specs = [f"{glb}@{c}@{t}" for c, _ in clips for t in (0, .12, .25, .37, .5, .62, .75, .87, 1)]
    sys.argv = ["", str(out / "clips.png"), *specs]
    G.main()


if __name__ == "__main__":
    main()
