"""Converte blobs DXT5z totalmente opacos (StreamingAssets/HdArt) para DXT1 sem reencodar.

Um bloco DXT5 de 16 bytes = 8 de alfa + 8 de cor (formato DXT1). Se o alfa de todos os blocos e 255, basta
guardar so a metade de cor. A diferenca de modo: DXT5 sempre decodifica a cor em 4 cores; DXT1 so quando c0 > c1.
  c0 < c1  -> troca os extremos e inverte o bit baixo de cada indice (0<->1, 2<->3)
  c0 == c1 -> todas as cores iguais; indice 3 (transparente em DXT1) vira 0
O blob mantem a extensao .dxt5z; o manifesto ganha a coluna 8 = "1" (DXT1). Retomavel (marca no .info).
Originais vao para Validation/Dxt1/Before/HdArt/<caminho>.

  python Tools/convert_opaque_dxt1.py [--budget SEGUNDOS] [--folder Town]
  python Tools/convert_opaque_dxt1.py --manifest
"""
import argparse, gzip, shutil, sys, time
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
import build_streamed_hd_art as B

BACKUP = ROOT / "Validation/Dxt1/Before/HdArt"


def to_dxt1(raw):
    blocks = np.frombuffer(raw, dtype=np.uint8).reshape(-1, 16)
    # alfa 255 em todos os blocos: a0 = a1 = 255 e os 6 bytes de indice zerados (indice 6 daria alfa 0).
    if not ((blocks[:, 0] == 255).all() and (blocks[:, 1] == 255).all() and not blocks[:, 2:8].any()):
        return None
    color = blocks[:, 8:].copy().view("<u2", ) if False else blocks[:, 8:].copy()
    c0 = color[:, 0].astype(np.uint16) | (color[:, 1].astype(np.uint16) << 8)
    c1 = color[:, 2].astype(np.uint16) | (color[:, 3].astype(np.uint16) << 8)
    idx = (color[:, 4].astype(np.uint32) | (color[:, 5].astype(np.uint32) << 8) |
           (color[:, 6].astype(np.uint32) << 16) | (color[:, 7].astype(np.uint32) << 24))
    swap = c0 < c1
    same = c0 == c1
    idx = np.where(swap, idx ^ np.uint32(0x55555555), idx)
    n0 = np.where(swap, c1, c0)
    n1 = np.where(swap, c0, c1)
    three = idx & (idx >> 1) & np.uint32(0x55555555)           # campos de indice == 3
    idx = np.where(same, idx & ~(three * np.uint32(3)), idx)
    out = np.empty((len(blocks), 8), dtype=np.uint8)
    out[:, 0] = n0 & 0xFF; out[:, 1] = n0 >> 8
    out[:, 2] = n1 & 0xFF; out[:, 3] = n1 >> 8
    out[:, 4] = idx & 0xFF; out[:, 5] = (idx >> 8) & 0xFF
    out[:, 6] = (idx >> 16) & 0xFF; out[:, 7] = (idx >> 24) & 0xFF
    return out.tobytes()


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--budget", type=float, default=150)
    a.add_argument("--folder", default="")
    a.add_argument("--manifest", action="store_true")
    o = a.parse_args()
    if o.manifest:
        return B.write_manifest()
    t0 = time.time()
    done = skipped = opaque_no = 0
    saved = 0
    for info in sorted((B.INFO / o.folder).rglob("*.info")) if o.folder else sorted(B.INFO.rglob("*.info")):
        if time.time() - t0 > o.budget:
            print("tempo esgotado; rode de novo"); break
        text = info.read_text()
        if len(text.split("\t")) > 6:
            continue                      # ja convertido
        rel = info.relative_to(B.INFO).as_posix()[:-len(".info")]
        blob = B.OUT / rel
        if not blob.exists():
            continue
        raw = gzip.decompress(blob.read_bytes())
        out = to_dxt1(raw)
        if out is None:
            info.write_text(text + "\t0")  # marca: tem alfa, fica em DXT5
            opaque_no += 1
            continue
        new = gzip.compress(out, 9)
        dest = BACKUP / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        if not dest.exists():
            shutil.copy2(blob, dest)
        saved += blob.stat().st_size - len(new)
        tmp = blob.with_suffix(".tmp")
        tmp.write_bytes(new)
        tmp.replace(blob)
        info.write_text(text + "\t1")
        done += 1
    print("convertidos", done, "com alfa", opaque_no, "economia MB %.1f" % (saved / 1e6))


if __name__ == "__main__":
    main()
