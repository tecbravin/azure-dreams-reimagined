"""Converts the big Reimagined PNGs to streamed DXT5 blobs for StreamingAssets/HdArt.

Why: everything under Resources/ is packed into the WebGL data file and unpacked into the 2 GB heap
before the game starts. Atlases, interior objects and building exteriors are instead downloaded on
demand (StreamedTextures.cs). Each blob is `gzip(DXT5 mip chain)`; the manifest
Resources/Reimagined/hd_streamed.txt lists `path  width  height  mips  filter  wrap  linear`.

Sources (Assets/AzureDreams/Resources/Reimagined): Monsters/HD (atlases + *_VariantMask, masks are
halved; *_Lut_* stay in Resources), Town/InteriorObjects, Town/BuildingExteriors.
Sidecar infos live in Validation/HdMove/Info. Atlases get a colour bleed into transparent texels (what Unity's alphaIsTransparency did on import).

  python Tools/build_streamed_hd_art.py [--worker N --workers M] [--only substring] [--limit K]
  python Tools/build_streamed_hd_art.py --manifest        # (re)writes hd_streamed.txt from existing blobs
  python Tools/build_streamed_hd_art.py --verify PNG      # PSNR check of the encoder on one image
"""
import argparse, gzip, os, re, struct, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / "Assets/AzureDreams/Resources/Reimagined"
OUT = ROOT / "Assets/StreamingAssets/HdArt"
MANIFEST = RES / "hd_streamed.txt"
INFO = ROOT / "Validation/HdMove/Info"  # sidecar metadata kept out of StreamingAssets (it would ship in the build)
FOLDERS = ["Monsters/HD", "Town/InteriorObjects", "Town/BuildingExteriors", "Town/Residents", "Town/Minigames", "Town/AuraBike", "Town/Restaurant", "Town/InteriorProps"]
EXT = ".dxt5z"


def meta_settings(png):
    t = Path(str(png) + ".meta").read_text(encoding="utf-8", errors="ignore")
    def g(key, default):
        m = re.search(r"\n\s*" + key + r": (-?\d+)", t)
        return int(m.group(1)) if m else default
    return dict(mip=g("enableMipMap", 0), filter=g("filterMode", 1), wrap=g("wrapU", 1), srgb=g("sRGBTexture", 1),
                bleed=g("alphaIsTransparency", 0))


def bleed(img, iters=4):
    filled = img[..., 3] > 0
    rgb = img[..., :3].astype(np.float32)
    for _ in range(iters):
        if filled.all():
            break
        f = filled.astype(np.float32)
        wr = rgb * f[..., None]
        s = np.zeros_like(rgb)
        c = np.zeros(filled.shape, np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
            s += np.roll(wr, (dy, dx), (0, 1))
            c += np.roll(f, (dy, dx), (0, 1))
        new = (~filled) & (c > 0)
        rgb[new] = s[new] / c[new][:, None]
        filled |= new
    out = img.copy()
    out[..., :3] = np.clip(rgb + 0.5, 0, 255).astype(np.uint8)
    return out


def downsample(img):
    """Alpha-weighted box filter to floor(w/2) x floor(h/2)."""
    h, w = img.shape[:2]
    nw, nh = max(1, w // 2), max(1, h // 2)
    a = img[..., 3].astype(np.float32)
    chans = [img[..., c].astype(np.float32) * a / 255.0 for c in range(3)] + [a]
    res = [np.array(Image.fromarray(c).resize((nw, nh), Image.BOX)) for c in chans]
    ra = res[3]
    out = np.zeros((nh, nw, 4), np.uint8)
    safe = np.maximum(ra, 1e-3)
    for c in range(3):
        out[..., c] = np.clip(res[c] / safe * 255.0 + 0.5, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(ra + 0.5, 0, 255).astype(np.uint8)
    return out


def expand565(v):
    r = (v >> 11) & 31
    g = (v >> 5) & 63
    b = v & 31
    return np.stack([(r << 3) | (r >> 2), (g << 2) | (g >> 4), (b << 3) | (b >> 2)], -1).astype(np.float32)


def encode_blocks(blk):
    """blk: (n,16,4) uint8 -> (n,16) uint8 DXT5 blocks."""
    n = blk.shape[0]
    a = blk[..., 3].astype(np.float32)
    a0 = a.max(1)
    a1 = a.min(1)
    pal = np.empty((n, 8), np.float32)
    pal[:, 0] = a0
    pal[:, 1] = a1
    for i in range(6):
        pal[:, 2 + i] = ((6 - i) * a0 + (1 + i) * a1) / 7.0
    aidx = np.abs(a[:, :, None] - pal[:, None, :]).argmin(2).astype(np.uint64)
    abits = np.zeros(n, np.uint64)
    for t in range(16):
        abits |= aidx[:, t] << np.uint64(3 * t)

    rgb = blk[..., :3].astype(np.float32)
    opaque = a >= 16
    any_op = opaque.any(1)
    w3 = opaque[..., None]
    wf = opaque.astype(np.float32)
    cnt = np.maximum(wf.sum(1), 1.0)[:, None]
    mean = (rgb * wf[..., None]).sum(1) / cnt
    cen = (rgb - mean[:, None, :]) * wf[..., None]
    cov = np.einsum("npi,npj->nij", cen, cen)
    axis = np.tile(np.array([0.57735, 0.57735, 0.57735], np.float32), (n, 1))
    for _ in range(5):
        axis = np.einsum("nij,nj->ni", cov, axis)
        axis /= np.maximum(np.linalg.norm(axis, axis=1, keepdims=True), 1e-6)
    t = np.einsum("npi,ni->np", rgb - mean[:, None, :], axis)
    tmin = np.where(opaque, t, 1e9).min(1)
    tmax = np.where(opaque, t, -1e9).max(1)
    tmin[~any_op] = 0
    tmax[~any_op] = 0
    mn = np.clip(mean + axis * tmin[:, None], 0, 255)
    mx = np.clip(mean + axis * tmax[:, None], 0, 255)
    span = mx - mn
    mn = mn + span / 32.0
    mx = mx - span / 32.0

    def q565(c):
        r = np.clip(np.rint(c[:, 0] * 31 / 255), 0, 31).astype(np.uint32)
        g = np.clip(np.rint(c[:, 1] * 63 / 255), 0, 63).astype(np.uint32)
        b = np.clip(np.rint(c[:, 2] * 31 / 255), 0, 31).astype(np.uint32)
        return (r << 11) | (g << 5) | b

    c0 = q565(mx)
    c1 = q565(mn)
    swap = c0 < c1
    c0, c1 = np.where(swap, c1, c0), np.where(swap, c0, c1)
    p0 = expand565(c0)
    p1 = expand565(c1)
    pal = np.stack([p0, p1, (2 * p0 + p1) / 3.0, (p0 + 2 * p1) / 3.0], 1)  # (n,4,3)
    d = ((rgb[:, :, None, :] - pal[:, None, :, :]) ** 2).sum(3)
    cidx = d.argmin(2).astype(np.uint32)
    cbits = np.zeros(n, np.uint32)
    for t in range(16):
        cbits |= cidx[:, t] << np.uint32(2 * t)

    out = np.zeros((n, 16), np.uint8)
    out[:, 0] = a0.astype(np.uint8)
    out[:, 1] = a1.astype(np.uint8)
    for k in range(6):
        out[:, 2 + k] = ((abits >> np.uint64(8 * k)) & np.uint64(255)).astype(np.uint8)
    out[:, 8] = c0 & 255
    out[:, 9] = (c0 >> 8) & 255
    out[:, 10] = c1 & 255
    out[:, 11] = (c1 >> 8) & 255
    for k in range(4):
        out[:, 12 + k] = (cbits >> np.uint32(8 * k)) & 255
    return out


def encode_level(img):
    h, w = img.shape[:2]
    bh, bw = (h + 3) // 4, (w + 3) // 4
    if h % 4 or w % 4:
        img = np.pad(img, ((0, bh * 4 - h), (0, bw * 4 - w), (0, 0)), mode="edge")
    blocks = img.reshape(bh, 4, bw, 4, 4).transpose(0, 2, 1, 3, 4).reshape(bh * bw, 16, 4)
    out = []
    for i in range(0, blocks.shape[0], 50000):
        out.append(encode_blocks(blocks[i:i + 50000]))
    return np.concatenate(out).tobytes()


def encode_chain(img, mips):
    data = [encode_level(img)]
    if mips:
        cur = img
        while cur.shape[0] > 1 or cur.shape[1] > 1:
            cur = downsample(cur)
            data.append(encode_level(cur))
    return b"".join(data)


def load_source(png, st):
    im = Image.open(png).convert("RGBA")
    if png.name.endswith("_VariantMask.png"):
        im = im.resize((max(4, im.width // 2), max(4, im.height // 2)), Image.BOX)
    arr = np.array(im)
    if st["bleed"] and not png.name.endswith("_VariantMask.png"):
        arr = bleed(arr)
    return arr


def sources():
    for folder in FOLDERS:
        for png in sorted((RES / folder).rglob("*.png")):
            if "_Lut_" in png.name:
                continue
            yield png


def dest_for(png):
    key = png.relative_to(RES).with_suffix("").as_posix()
    embedded = ROOT / "Assets/AzureDreams/Resources/BaseGameData" / (key + ".bytes")
    # Preserve the packaging decision when running the generic art exporter again.
    return embedded if embedded.exists() else OUT / (key + EXT)


def convert(png):
    dest = dest_for(png)
    if dest.exists():
        return False
    st = meta_settings(png)
    arr = load_source(png, st)
    # Unity raw texture data is bottom-up: encode the rows flipped (Codex scoped scripts flip on their own).
    blob = gzip.compress(encode_chain(np.ascontiguousarray(np.flipud(arr)), st["mip"]), 6)
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(".tmp")
    tmp.write_bytes(blob)
    tmp.replace(dest)
    info = INFO / (png.relative_to(RES).with_suffix("").as_posix() + EXT + ".info")
    info.parent.mkdir(parents=True, exist_ok=True)
    info.write_text(
        "%d\t%d\t%d\t%d\t%d\t%d" % (arr.shape[1], arr.shape[0], st["mip"], st["filter"], st["wrap"], 0 if st["srgb"] else 1))
    return True


def write_manifest():
    lines = []
    for info in sorted(INFO.rglob("*.info")):
        rel = info.relative_to(INFO).as_posix()[:-len(EXT + ".info")]
        lines.append(rel + "\t" + info.read_text())
    MANIFEST.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("manifest", len(lines))


def verify(png_path):
    png = Path(png_path)
    st = meta_settings(png)
    arr = load_source(png, st)
    arr = arr[:1024, :1024] if arr.shape[0] > 1024 else arr
    h, w = arr.shape[:2]
    blob = encode_level(np.ascontiguousarray(arr))
    hdr = b"DDS " + struct.pack("<7I", 124, 0x81007, h, w, len(blob), 0, 0) + b"\0" * 44 + \
        struct.pack("<II4s5I", 32, 4, b"DXT5", 0, 0, 0, 0, 0) + struct.pack("<5I", 0x1000, 0, 0, 0, 0)
    tmp = Path("/tmp/enc_test.dds")
    tmp.write_bytes(hdr + blob)
    dec = np.array(Image.open(tmp).convert("RGBA")).astype(np.float32)
    ref = arr.astype(np.float32)
    mask = ref[..., 3] > 250
    mse = ((dec - ref)[mask][:, :3] ** 2).mean() if mask.any() else 0
    amse = ((dec[..., 3] - ref[..., 3]) ** 2).mean()
    print(png.name, "RGB PSNR %.1f dB (opaque texels), alpha MSE %.2f" % (10 * np.log10(255 ** 2 / max(mse, 1e-9)), amse))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--worker", type=int, default=0)
    p.add_argument("--workers", type=int, default=1)
    p.add_argument("--only", default="")
    p.add_argument("--limit", type=int, default=0)
    p.add_argument("--manifest", action="store_true")
    p.add_argument("--verify")
    a = p.parse_args()
    if a.verify:
        return verify(a.verify)
    if a.manifest:
        return write_manifest()
    done = 0
    for i, png in enumerate(sources()):
        if i % a.workers != a.worker or a.only not in png.as_posix():
            continue
        if convert(png):
            done += 1
            if done % 50 == 0:
                print("worker", a.worker, "converted", done, flush=True)
        if a.limit and done >= a.limit:
            break
    print("worker", a.worker, "finished,", done, "new blobs", flush=True)


if __name__ == "__main__":
    main()
