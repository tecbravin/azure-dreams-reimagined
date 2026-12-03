"""Vertically flip already-built DXT5 streamed blobs (Unity raw texture data is bottom-up; the first encoder wrote top-down).

Works on the compressed blocks, no re-encode: reverse the block rows of every mip level and the 4 texel rows inside each
DXT5 block (colour indices: 4 bytes, one per row; alpha indices: 4 x 12 bits).  Lossless; flipping twice restores the file.
Only blobs NOT built by the Codex scoped pipeline (ArtExperiments/*/streamed-installed-manifest.json, already bottom-up) are
touched; flipped resources are recorded in Validation/BlobFlip/flipped.json so a re-run never flips twice.

  python Tools/flip_streamed_blobs.py [--workers 2] [--limit N] [--check PATH]   (PATH = resource like Town/BuildingExteriors/x)
Backups of every original blob: Validation/BlobFlip/Before/.
"""
import argparse, concurrent.futures, glob, gzip, json, shutil
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/StreamingAssets/HdArt'
INFO = ROOT / 'Validation/HdMove/Info'
BEFORE = ROOT / 'Validation/BlobFlip/Before'
STATE = ROOT / 'Validation/BlobFlip/flipped.json'
MARK = ROOT / 'Validation/BlobFlip/done'  # one empty file per flipped resource (written right after the blob is replaced)
EXT = '.dxt5z'


def codex_resources():
    s = set()
    for f in glob.glob(str(ROOT / 'ArtExperiments/*/streamed-installed-manifest.json')):
        s |= {r['resource'] for r in json.loads(Path(f).read_text())['blobs']}
    return s


def levels(w, h, mips):
    out = [(w, h)]
    while mips and (w > 1 or h > 1):
        w, h = max(1, w // 2), max(1, h // 2)
        out.append((w, h))
    return out


def flip_level(buf, w, h):
    bw, bh = (w + 3) // 4, (h + 3) // 4
    b = np.frombuffer(buf, np.uint8).reshape(bh, bw, 16)[::-1].copy()
    b[..., 12:16] = b[..., 12:16][..., ::-1]  # colour index rows
    v = np.zeros(b.shape[:2], np.uint64)
    for k in range(6):
        v |= b[..., 2 + k].astype(np.uint64) << np.uint64(8 * k)
    m = np.uint64(0xFFF)
    r = [(v >> np.uint64(12 * i)) & m for i in range(4)]
    n = r[3] | (r[2] << np.uint64(12)) | (r[1] << np.uint64(24)) | (r[0] << np.uint64(36))
    for k in range(6):
        b[..., 2 + k] = ((n >> np.uint64(8 * k)) & np.uint64(255)).astype(np.uint8)
    return b.tobytes()


def flip_raw(raw, w, h, mips):
    out, pos = [], 0
    for lw, lh in levels(w, h, mips):
        size = ((lw + 3) // 4) * ((lh + 3) // 4) * 16
        out.append(flip_level(raw[pos:pos + size], lw, lh)); pos += size
    assert pos == len(raw), (pos, len(raw))
    return b''.join(out)


def info_for(rel):
    f = INFO / (rel + EXT + '.info')
    w, h, mips = [int(x) for x in f.read_text().split('\t')[:3]]
    return w, h, bool(mips)


def work(rel):
    src = OUT / (rel + EXT)
    backup = BEFORE / (rel + EXT)
    backup.parent.mkdir(parents=True, exist_ok=True)
    if not backup.exists(): shutil.copy2(src, backup)
    w, h, mips = info_for(rel)
    raw = gzip.decompress(backup.read_bytes())
    data = gzip.compress(flip_raw(raw, w, h, mips), 6)
    tmp = src.with_suffix('.flip.tmp'); tmp.write_bytes(data); tmp.replace(src)
    m = MARK / (rel + '.ok'); m.parent.mkdir(parents=True, exist_ok=True); m.write_bytes(b'')
    return rel


def is_flipped(rel):
    if (MARK / (rel + '.ok')).exists(): return True
    b = BEFORE / (rel + EXT)  # interrupted between replace and marker: the blob differs from its backup
    return b.exists() and b.read_bytes() != (OUT / (rel + EXT)).read_bytes()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--workers', type=int, default=2); ap.add_argument('--limit', type=int, default=0)
    ap.add_argument('--check'); ap.add_argument('--seconds', type=float, default=0)
    a = ap.parse_args()
    done = set()
    if a.check:  # verify against Pillow: flipped data decoded and flipped back must equal the original data decoded
        from PIL import Image
        import struct, io
        w, h, mips = info_for(a.check)
        for name, path in (('before', BEFORE / (a.check + EXT)), ('now', OUT / (a.check + EXT))):
            raw = gzip.decompress(path.read_bytes())[:((w + 3) // 4) * ((h + 3) // 4) * 16]
            hdr = b'DDS ' + struct.pack('<7I', 124, 0x81007, h, w, len(raw), 0, 0) + b'\0' * 44 + \
                struct.pack('<II4s5I', 32, 4, b'DXT5', 0, 0, 0, 0, 0) + struct.pack('<5I', 0x1000, 0, 0, 0, 0)
            im = np.array(Image.open(io.BytesIO(hdr + raw)).convert('RGBA'))
            if name == 'before': ref = im
            else: print('flip-back identical:', bool((np.flipud(im) == ref).all()))
        return
    codex = codex_resources()
    todo, total_flipped = [], 0
    for p in sorted(OUT.rglob('*' + EXT)):
        rel = p.relative_to(OUT).as_posix()[:-len(EXT)]
        if rel in codex: continue
        if rel == 'Monsters/HD/Arachne' or is_flipped(rel): total_flipped += 1  # Arachne was flipped by the first test run
        else: todo.append(rel)
    if a.limit: todo = todo[:a.limit]
    print('to flip', len(todo), 'already flipped', total_flipped, 'codex-skipped', len(codex), flush=True)
    import time
    deadline = time.time() + a.seconds if a.seconds else None
    n = 0
    with concurrent.futures.ProcessPoolExecutor(max_workers=a.workers) as pool:
        pending, it = set(), iter(todo)
        while True:
            while len(pending) < a.workers and not (deadline and time.time() > deadline):
                rel = next(it, None)
                if rel is None: break
                pending.add(pool.submit(work, rel))
            if not pending: break
            finished, pending = concurrent.futures.wait(pending, return_when=concurrent.futures.FIRST_COMPLETED)
            n += len(finished)
    print('flipped this run', n, 'remaining', len(todo) - n, flush=True)

if __name__ == '__main__':
    main()
