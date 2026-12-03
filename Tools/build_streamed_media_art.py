"""PNGs de StreamingAssets/Media/Reimagined/Portraits -> blobs DXT5 em StreamingAssets/HdArt/Media/...

Mesmo formato do build_streamed_hd_art.py (gzip de cadeia de mips DXT5, linhas de baixo para cima);
chave no manifesto = "Media/<caminho relativo a StreamingAssets/Media sem extensao>".
Os PNGs ficam onde estao (a Galeria baixa o arquivo original). Retomavel (pula blob existente).

  python Tools/build_streamed_media_art.py [--worker N --workers M]
  python Tools/build_streamed_media_art.py --manifest      # regenera hd_streamed.txt
"""
import argparse, gzip, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
import build_streamed_hd_art as B

MEDIA = ROOT / "Assets/StreamingAssets/Media"
# Os PNGs originais dos retratos Reimagined ficam fora do build (Validation/PortraitPngs); em StreamingAssets
# restam placeholders de 0 bytes que so mantem os nomes nos indices. A Galeria reconstroi o PNG a partir do blob.
SOURCE_ROOTS = [ROOT / "Validation/PortraitPngs", MEDIA]
FOLDERS = ["Reimagined/Portraits"]
LARGE = 512  # igual a LargeImageSize em TowerGameController.StreamedMedia.cs: pinturas = Trilinear, pixel art = Point


def sources():
    seen = set()
    for base in SOURCE_ROOTS:
        for f in FOLDERS:
            for png in sorted((base / f).rglob("*.png")):
                rel = png.relative_to(base)
                if rel in seen or png.stat().st_size == 0:
                    continue
                seen.add(rel)
                yield png


def convert(png):
    base = next(b for b in SOURCE_ROOTS if png.is_relative_to(b))
    rel = png.relative_to(base).with_suffix("")
    dest = B.OUT / "Media" / (rel.as_posix() + B.EXT)
    im = Image.open(png).convert("RGBA")
    # DXT5 exige largura e altura multiplas de 4: reamostra a imagem inteira para o multiplo de 4 seguinte.
    size = ((im.width + 3) // 4 * 4, (im.height + 3) // 4 * 4)
    if dest.exists() and size == im.size:
        return False
    if dest.exists():
        old = (B.INFO / "Media" / (rel.as_posix() + B.EXT + ".info")).read_text().split("\t")
        if (int(old[0]), int(old[1])) == size:
            return False
    if size != im.size:
        im = im.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA")
    arr = B.bleed(np.array(im))
    mips = 1
    filt = 2 if max(im.size) >= LARGE else 0
    blob = gzip.compress(B.encode_chain(np.ascontiguousarray(np.flipud(arr)), mips), 6)
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(".tmp")
    tmp.write_bytes(blob)
    tmp.replace(dest)
    info = B.INFO / "Media" / (rel.as_posix() + B.EXT + ".info")
    info.parent.mkdir(parents=True, exist_ok=True)
    info.write_text("%d\t%d\t%d\t%d\t%d\t%d" % (arr.shape[1], arr.shape[0], mips, filt, 1, 0))
    return True


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--worker", type=int, default=0)
    a.add_argument("--workers", type=int, default=1)
    a.add_argument("--manifest", action="store_true")
    o = a.parse_args()
    if o.manifest:
        return B.write_manifest()
    n = 0
    for i, p in enumerate(sources()):
        if i % o.workers == o.worker and convert(p):
            n += 1
    print("worker", o.worker, "novos", n)


if __name__ == "__main__":
    main()
