"""Reduz a 75% os blobs HD de interiores escolhidos (academia, fliperama, pista, cassino, biblioteca, predios genericos).

Fonte: PNGs originais em Validation/HdMove/Originals/Town/InteriorObjects/<interior>/. Reencoda a partir do PNG
(nao do blob), no mesmo formato do pipeline (DXT5, ou DXT1 quando 100% opaco), e atualiza o .info.
Texturas page_134* (atlas das roletas/slots do cassino, lido em pixels por CasinoHdArt) ficam intactas.
Retomavel (marcas em Validation/TownDownscale/done). Originais dos blobs em Validation/TownDownscale/Before.

  python Tools/downscale_town_blobs.py [--budget SEGUNDOS]
  python Tools/downscale_town_blobs.py --manifest
"""
import argparse, gzip, shutil, sys, time
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
import build_streamed_hd_art as B
import convert_opaque_dxt1 as C

SCALE = 0.75
INTERIORS = ["06_casino_2", "2b_casino_1", "07_library", "08_gym", "09_arcade_1", "2a_arcade_2",
             "0a_racetrack_entrance", "37_racetrack_course",
             "19_generic_building", "1a_generic_building", "1b_generic_building", "1c_generic_building", "1d_generic_building"]
ORIGINALS = ROOT / "Validation/HdMove/Originals"
DONE = ROOT / "Validation/TownDownscale/done"
BEFORE = ROOT / "Validation/TownDownscale/Before/HdArt"
SKIP_PREFIX = ("page_134",)


def targets():
    for name in INTERIORS:
        folder = B.OUT / "Town/InteriorObjects" / ("Interior_" + name)
        for blob in sorted(folder.glob("*" + B.EXT)):
            if blob.name.startswith(SKIP_PREFIX):
                continue
            yield blob


def scaled(n):
    return max(4, int(round(n * SCALE / 4.0)) * 4)


def process(blob):
    rel = blob.relative_to(B.OUT).as_posix()
    marker = DONE / (rel + ".done")
    if marker.exists():
        return None
    png = ORIGINALS / (rel[:-len(B.EXT)] + ".png")
    info_path = B.INFO / (rel + ".info")
    if not png.exists() or not info_path.exists():
        print("sem original/info:", rel)
        return None
    fields = info_path.read_text().split("\t")
    mips, filt, wrap, linear = int(fields[2]), fields[3], fields[4], fields[5]
    im = Image.open(png).convert("RGBA")
    size = (scaled(im.width), scaled(im.height))
    im = im.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA")
    arr = np.array(im)
    if (arr[..., 3] < 255).any():
        arr = B.bleed(arr)
    raw = B.encode_chain(np.ascontiguousarray(np.flipud(arr)), mips)
    dxt1 = C.to_dxt1(raw)
    data = dxt1 if dxt1 is not None else raw
    new = gzip.compress(data, 9)
    dest = BEFORE / rel
    dest.parent.mkdir(parents=True, exist_ok=True)
    if not dest.exists():
        shutil.copy2(blob, dest)
        shutil.copy2(info_path, dest.with_name(dest.name + ".info"))
    saved = blob.stat().st_size - len(new)
    tmp = blob.with_suffix(".tmp")
    tmp.write_bytes(new)
    tmp.replace(blob)
    info_path.write_text("%d\t%d\t%d\t%s\t%s\t%s\t%d" % (size[0], size[1], mips, filt, wrap, linear, 1 if dxt1 is not None else 0))
    marker.parent.mkdir(parents=True, exist_ok=True)
    marker.write_text("1")
    return saved


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--budget", type=float, default=150)
    a.add_argument("--manifest", action="store_true")
    o = a.parse_args()
    if o.manifest:
        return B.write_manifest()
    t0 = time.time()
    n = saved = 0
    for blob in targets():
        if time.time() - t0 > o.budget:
            print("tempo esgotado; rode de novo")
            break
        s = process(blob)
        if s is not None:
            n += 1
            saved += s
    print("reduzidos", n, "economia MB %.1f" % (saved / 1e6))


if __name__ == "__main__":
    main()
