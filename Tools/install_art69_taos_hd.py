"""Render Art69 UV-review textures onto the existing DS models, preserving UV class masks.

Run from the project directory with the same Python dependencies as build_taos_sprites.py.
Only HD monster atlases and their associated masks/layout/LUTs are installed.
"""
import argparse
import gzip
import shutil
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image
import build_taos_sprites as B

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "ArtExperiments/Art69/Output/UV-review"
STAGE = ROOT / "ArtExperiments/Art69/Rendered-HD"
ORIGINAL_SETUP = B.setup
ORIGINAL_FIT = B.fit


def padded_fit(dog, drop):
    # Some DS animations extend beyond the original estimate after surface
    # smoothing and outline growth. Reserve extra room on the new renders.
    ppu, below = ORIGINAL_FIT(dog, drop)
    return ppu * .94, below


def initialize(name):
    B.configure(name)
    B._DOG = B._TEX = None
    setup.applied = False
    B.setup = setup
    # Preserve the original framing for the first batch. The second batch
    # includes Leostar, whose sixth animation sample clips at the bottom.
    if name in {"Leostar", "Heelan", "Gonphanto", "Louie", "Agoil", "Unigon", "Metalbee", "Holip", "Dynamon", "Hootkun", "TiWu", "Meturtle", "DoguraChaos"}:
        B.fit = padded_fit
        B.CFG["floor"] = max(10, B.CFG.get("floor", 4))
    else:
        B.fit = ORIGINAL_FIT


def setup():
    # Keep class/genus masks from the original UVs. Generated colors are not
    # reliable for identifying eyes, body and accessories by color alone.
    dog, textures = ORIGINAL_SETUP()
    small, big = textures
    if not getattr(setup, "applied", False):
        art = np.asarray(Image.open(SOURCE / f"{B.NAME}HD/texture_4x.png").convert("RGB"), dtype=float) / 255
        h, w = art.shape[:2]
        if big.shape[0] != h or big.shape[1] not in (w, 2 * w):
            raise ValueError(f"{B.NAME}: incompatible UV texture {art.shape} / {big.shape}")
        big[..., :3] = np.tile(art, (1, big.shape[1] // w, 1))
        setup.applied = True
    return dog, (small, big)


def render(name, workers):
    initialize(name)
    stage = STAGE / name
    stage.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(workers, initializer=initialize, initargs=(name,)) as pool:
        sheet, mask, layout, _ = B.build(pool)
    B.to_image(sheet).save(stage / f"{name}.png")
    B.to_image(np.dstack([mask, mask * 0, mask * 0, sheet[..., 3]])).save(stage / f"{name}_VariantMask.png")
    import json
    (stage / f"{name}.json").write_text(json.dumps(layout, separators=(",", ":")), encoding="utf-8")
    curve = B.enemy_curve(sheet, mask)
    for genus in B.GENUS:
        Image.fromarray(B.lut(genus, curve).clip(0, 255).astype(np.uint8), "RGB").save(stage / f"{name}_Lut_{genus}.png")
    print(f"Rendered {name}", flush=True)


def pack(name):
    import pack_monster_atlases as P
    from transcode_mask_blobs_dxt1 import convert
    stage = STAGE / name
    P.J = stage
    P.blob_path = lambda n: stage / (n + ".dxt5z")
    rows = []
    for n in (name, name + "_VariantMask"):
        img = Image.open(stage / (n + ".png")).convert("RGBA")
        mask = n != name
        if mask:
            img = img.resize((img.width // 2, img.height // 2), Image.Resampling.BOX)
        data = np.array(img)
        if not mask:
            data = P.E.bleed(data)
        raw = P.E.encode_chain(np.ascontiguousarray(np.flipud(data)), 1)
        if mask:
            raw = convert(raw)
        P.blob_path(n).write_bytes(gzip.compress(raw, 2, mtime=0))
        rows.append([f"Monsters/HD/{n}", str(img.width), str(img.height), "1", "2", "1", str(int(mask)), str(int(mask))])
    _, result = P.work((name, *rows, True))
    for row in rows:
        row[1:3] = map(str, result[row[0].split("/")[-1]][:2])
    (stage / "packed.tsv").write_text("\n".join("\t".join(r) for r in rows))
    return name


def install(names):
    import build_streamed_hd_art as E
    from datetime import datetime
    hd = B.RES / "Reimagined/Monsters/HD"
    keep = ROOT / "Validation/HdMove/Originals/Monsters/HD"
    backup = Path.home() / "edits/orig" / ("Art69-DS-" + datetime.now().strftime("%Y%m%d-%H%M%S"))
    copies, lines = {}, {}
    for name in names:
        stage = STAGE / name
        for row in (stage / "packed.tsv").read_text().splitlines():
            lines[row.split("\t")[0]] = row
        for f in [f"{name}.json", f"{name}_Pack.txt", *(f"{name}_Lut_{g}.png" for g in B.MONSTERS[name]["genus"])]:
            copies[hd / f] = stage / f
        for n in (name, name + "_VariantMask"):
            copies[keep / (n + ".png")] = stage / (n + ".png")
            copies[E.OUT / f"Monsters/HD/{n}.dxt5z"] = stage / (n + ".dxt5z")
    assert all(f.is_file() for f in copies.values())
    nl = "\r\n" if b"\r\n" in E.MANIFEST.read_bytes() else "\n"
    rows = E.MANIFEST.read_text().split("\n")
    assert lines.keys() <= {r.split("\t")[0] for r in rows}
    for target in [E.MANIFEST, *copies]:
        if target.exists():
            dest = backup / target.relative_to(ROOT)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(target, dest)
    print(backup, flush=True)
    for target, src in copies.items():
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
    E.MANIFEST.write_bytes(nl.join(lines.get(r.split("\t")[0], r) for r in rows).encode())


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("names", nargs="*", default=[])
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--install", action="store_true")
    parser.add_argument("--install-only", action="store_true")
    parser.add_argument("--pack-only", action="store_true")
    args = parser.parse_args()
    names = args.names or list(B.MONSTERS)
    if not args.install_only and not args.pack_only:
        for name in names:
            render(name, args.workers)
    if args.pack_only or args.install:
        with ProcessPoolExecutor(min(args.workers, 3)) as pool:
            for name in pool.map(pack, names):
                print("Packed", name, flush=True)
    if args.install or args.install_only:
        install(names)

