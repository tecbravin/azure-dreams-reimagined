"""Monster variant masks (StreamingAssets/HdArt/Monsters/HD/*_VariantMask.dxt5z) from DXT5 to DXT1, without loss.

The shader reads only the mask's red, green and blue (ActorSpriteDepth.shader), never its alpha, so the alpha half of
every DXT5 block was dead weight in the file and in memory. The colour half of a DXT5 block is already a DXT1 block,
except that DXT1 changes meaning when c0 <= c1: the endpoints are swapped and the indices remapped, which gives the
same four colours. The result is decoded and compared with the original before anything is written.

Usage: python Tools/transcode_mask_blobs_dxt1.py [--apply]
Run it again after rebuilding masks with the DXT5 encoder (already converted files are skipped).
"""
import gzip
import shutil
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Assets/StreamingAssets/HdArt"
MANIFEST = ROOT / "Assets/AzureDreams/Resources/Reimagined/hd_streamed.txt"
BACKUP = ROOT / "Validation/MobileMemory/Before"


def colours(blocks, dxt1):
    """(n, 16, 3) decoded with the game's own arithmetic (DxtSoftwareDecoder)."""
    c = blocks[:, :4].copy().view("<u2").astype(int)
    index = blocks[:, 4:].copy().view("<u4").reshape(-1)
    rgb = np.stack([(c >> 11 & 31) << 3 | (c >> 11 & 31) >> 2, (c >> 5 & 63) << 2 | (c >> 5 & 63) >> 4,
                    (c & 31) << 3 | (c & 31) >> 2], -1)
    a, b = rgb[:, 0], rgb[:, 1]
    four = np.stack([a, b, (2 * a + b) // 3, (a + 2 * b) // 3], 1)
    if dxt1:
        three = np.stack([a, b, (a + b) // 2, np.zeros_like(a)], 1)
        four = np.where((c[:, 0] > c[:, 1])[:, None, None], four, three)
    picks = (index[:, None] >> (2 * np.arange(16, dtype=np.uint32))) & 3
    return np.take_along_axis(four, picks[..., None].repeat(3, -1).astype(int), 1)


def convert(raw):
    blocks = np.frombuffer(raw, np.uint8).reshape(-1, 16)[:, 8:].copy()
    ends = blocks[:, :4].copy().view("<u2")
    index = blocks[:, 4:].copy().view("<u4").reshape(-1)
    swap, same = ends[:, 0] < ends[:, 1], ends[:, 0] == ends[:, 1]
    ends[swap] = ends[swap][:, ::-1]
    index = np.where(swap, index ^ np.uint32(0x55555555), index)
    index = np.where(same, np.uint32(0), index).astype("<u4")
    out = np.concatenate([ends.view(np.uint8).reshape(-1, 4), index.reshape(-1, 1).view(np.uint8).reshape(-1, 4)], 1)
    assert np.array_equal(colours(blocks, False), colours(out, True)), "not identical"
    return out.tobytes()


def main():
    apply = "--apply" in sys.argv
    text = MANIFEST.read_bytes().decode("utf-8")
    newline = "\r\n" if "\r\n" in text else "\n"
    rows, before, after, done = text.split(newline), 0, 0, 0
    for i, row in enumerate(rows):
        f = row.split("\t")
        if not f[0].startswith("Monsters/HD/") or not f[0].endswith("_VariantMask") or len(f) < 8 or f[7] == "1":
            continue
        path = ART / (f[0] + ".dxt5z")
        blob = path.read_bytes()
        packed = gzip.compress(convert(gzip.decompress(blob)), 9, mtime=0)
        before += len(blob); after += len(packed); done += 1
        f[7] = "1"
        rows[i] = "\t".join(f)
        if apply:
            keep = BACKUP / path.relative_to(ROOT)
            keep.parent.mkdir(parents=True, exist_ok=True)
            if not keep.exists():
                shutil.copyfile(path, keep)
            path.write_bytes(packed)
            info = ROOT / "Validation/HdMove/Info" / (f[0] + ".dxt5z.info")  # build_streamed_hd_art.py --manifest reads these
            if info.exists():
                side = info.read_text().rstrip("\n").split("\t")
                info.write_text("\t".join((side + ["0"] * 8)[:max(len(side), 7)][:7] + ["1"]))
    if apply and done:
        keep = BACKUP / MANIFEST.name
        if not keep.exists():
            shutil.copyfile(MANIFEST, keep)
        MANIFEST.write_bytes(newline.join(rows).encode("utf-8"))
    print("%s %d masks, identical colours, %.1f -> %.1f MB" % ("converted" if apply else "dry run", done, before / 1e6, after / 1e6))


if __name__ == "__main__":
    main()
