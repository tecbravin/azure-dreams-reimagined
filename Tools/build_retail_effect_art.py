"""Redraws the last effects that were still PS1 pixels in the Redesigned style, by calculation from the originals:
  python Tools/build_retail_effect_art.py
HotRock (DeaRock's fire, 8 frames), HolyScrollCenter and HolyScrollBeam (the emblem on the floor and its light), Title Flare0-9 (lens flares), JordaImpactStar.
Needs numpy and Pillow. The originals are only read; the results go to the same path under Reimagined/.
"""
import re
import shutil
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / 'Assets/AzureDreams/Resources'
MEDIA = ROOT / 'Assets/StreamingAssets/Media'


def blur(a, r):
    n = int(r * 3) * 2 + 1
    k = np.exp(-((np.arange(n) - n // 2) ** 2) / (2 * r * r))
    k /= k.sum()
    for ax in (0, 1):
        q = np.pad(a, [(n // 2, n // 2) if i == ax else (0, 0) for i in range(a.ndim)], 'edge')
        a = sum(w * (q[i:i + a.shape[0]] if ax == 0 else q[:, i:i + a.shape[1]]) for i, w in enumerate(k))
    return a


def big(a, k):
    return np.asarray(Image.fromarray(a.astype(np.float32)).resize((a.shape[1] * k, a.shape[0] * k), Image.BICUBIC))


def sample(a, y, x):
    y, x = np.clip(y, 0, a.shape[0] - 1.001), np.clip(x, 0, a.shape[1] - 1.001)
    i, j = y.astype(int), x.astype(int)
    v, u = y - i, x - j
    return (a[i, j] * (1 - v) * (1 - u) + a[i, j + 1] * (1 - v) * u + a[i + 1, j] * v * (1 - u) + a[i + 1, j + 1] * v * u)


def fire():
    k, w, h = 8, 16, 32
    src = np.asarray(Image.open(RES / 'Tower/Retail/Obstacles/HotRock.png').convert('RGBA')).astype(np.float32)
    rng = np.random.default_rng(5)
    noise = [blur(rng.normal(size=(h * k * 2, w * k)), s) for s in (9, 4)]
    noise = [n / n.std() for n in noise]
    out = np.zeros((h * k, 8 * w * k, 4), np.float32)
    y, x = np.mgrid[0:h * k, 0:w * k].astype(np.float32)
    for f in range(8):
        a = src[:, f * w:(f + 1) * w]
        heat = (a[..., :3] @ np.array([.42, .42, .16], np.float32)) / 255 * (a[..., 3] > 0) + .14 * (a[..., 3] > 0)
        heat = blur(big(heat, k), 4.5)
        rise = f * h * k // 8                                    # the noise climbs once per loop
        a1, a2 = (np.roll(n, -rise, 0)[:h * k] for n in noise)
        up = 1 - y / (h * k)
        t = sample(heat, y + a2 * 5, x + a1 * (3 + 11 * up)) * (1 + .22 * a2 * (.35 + up))
        t = t * 1.02 - .02
        ramp = np.array([[0, 0, 0], [96, 10, 0], [196, 52, 4], [246, 128, 18], [255, 206, 84], [255, 248, 206]], np.float32)
        at = [.03, .13, .30, .50, .74, 1]
        rgb = np.stack([np.interp(t, at, ramp[:, c]) for c in range(3)], -1)
        edge = np.clip(np.minimum(x, w * k - 1 - x) / 6, 0, 1) * np.clip(np.minimum(y, h * k - 1 - y) / 4 + .4, 0, 1)
        o = out[:, f * w * k:(f + 1) * w * k]
        o[..., :3] = rgb * edge[..., None]
        o[..., 3] = np.clip((t - .03) * 9, 0, 1) * edge * 255
    return out


def shade(h, strength):
    gy, gx = np.gradient(h)
    n = np.stack([-gx * strength, -gy * strength, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    light = np.array([-.5, -.6, .62])
    light = light / np.linalg.norm(light)
    d = n @ light
    r = 2 * d[..., None] * n - light
    return np.clip(d, 0, 1), np.clip(r[..., 2], 0, 1)


def emblem():
    s, k = 512, 512 / 16
    y, x = (np.mgrid[0:s, 0:s] + .5) / k
    corner = np.array([[8, 3.0], [3.2, 12.2], [12.8, 12.2]])       # red, green and blue jewel, in the original's pixels
    side = []
    for i in range(3):
        a, b = corner[i], corner[(i + 1) % 3]
        d = (b - a) / np.hypot(*(b - a))
        side.append((x - a[0]) * d[1] - (y - a[1]) * d[0])
    inside = np.minimum.reduce(side)
    if inside[int(9 * k), int(8 * k)] < 0:
        inside = np.minimum.reduce([-v for v in side])
    out = np.zeros((s, s, 4), np.float32)

    def lay(rgb, a):
        out[..., :3] = out[..., :3] * (1 - a[..., None]) + rgb * a[..., None]
        out[..., 3] = np.maximum(out[..., 3], a * 255)
    aa = lambda d: np.clip(d * k + .5, 0, 1)
    frame = aa(inside + 1.0)
    prof = np.clip(1 - np.abs(inside - .1) / 1.1, 0, 1) ** .6 * 26
    d, sp = shade(prof, 1.0)
    lay(np.array([196, 158, 84]) * (.35 + .95 * d[..., None]) + 190 * (sp ** 24)[..., None], frame)
    glass = aa(inside - 1.15)
    glow = np.exp(-(np.hypot(x - 8, y - 8.8) / 3.2) ** 2)
    lay(np.array([206, 210, 226]) + (np.array([255, 255, 255]) - np.array([206, 210, 226])) * glow[..., None], glass)
    for (cx, cy), c in zip(corner, ([205, 16, 30], [16, 138, 22], [24, 52, 196])):
        r = np.hypot(x - cx, y - cy)
        ring = np.clip(1 - np.abs(r - 2.3) / .5, 0, 1) ** .6 * 14
        d, sp = shade(ring, 1.0)
        lay(np.array([188, 150, 78]) * (.35 + .95 * d[..., None]) + 190 * (sp ** 20)[..., None], aa(2.8 - r))
        dome = np.sqrt(np.clip(1 - (r / 2.25) ** 2, 0, 1))
        c = np.array(c, np.float32)
        inner = np.exp(-(np.hypot(x - cx - .7, y - cy - .8) / 1.3) ** 2)
        rgb = c * (.28 + .75 * dome[..., None]) + (c * .5 + 70) * inner[..., None]
        shine = np.exp(-(((x - cx + .75) / .55) ** 2 + ((y - cy + .85) / .38) ** 2))
        lay(np.clip(rgb + 235 * shine[..., None], 0, 255), aa(2.25 - r))
    return np.asarray(Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8)).resize((256, 256), Image.LANCZOS)).astype(np.float32)


def flare(i):
    k = 4
    src = np.asarray(Image.open(RES / f'Title/RetailEffects/Flare{i}.png').convert('RGBA')).astype(np.float32)
    rgb = src[..., :3] * (src[..., 3:] > 0)
    n = 64
    w = rgb.sum(-1)
    yy, xx = np.mgrid[0:n, 0:n] + .5
    cy, cx = ((yy * (w > 0)).sum() / (w > 0).sum(), (xx * (w > 0)).sum() / (w > 0).sum())
    r = np.hypot(yy - cy, xx - cx)
    edges = np.arange(0, 34, 1.0)
    prof = np.array([[rgb[(r >= e) & (r < e + 1)][:, c].mean() if ((r >= e) & (r < e + 1)).any() else 0 for c in range(3)] for e in edges])
    y, x = (np.mgrid[0:n * k, 0:n * k] + .5) / k
    R, A = np.hypot(y - cy, x - cx), np.arctan2(y - cy, x - cx)
    if i < 2:                                                      # burst: long and short needles
        rng = np.random.default_rng(3)
        rays = np.zeros(1440)
        for _ in range(110):
            rays += rng.uniform(.3, 1) * np.exp(-((np.arange(1440) - rng.integers(1440) + 720) % 1440 - 720) ** 2 / (2 * rng.uniform(1.6, 5) ** 2))
        rays = np.interp(A, np.linspace(-np.pi, np.pi, 1440), rays / rays.max())
        reach = 1 + (rays - .30) * .62 * np.clip(R / 16, 0, 1)
        R = R / reach
    out = np.zeros((n * k, n * k, 4), np.float32)
    for c in range(3):
        out[..., c] = np.interp(R, np.r_[0, edges + .5], np.r_[prof[0, c], prof[:, c]])
    out[..., :3] = blur(out[..., :3], 1.2) * np.clip((31.5 - np.maximum(abs(y - 32), abs(x - 32))) / 3, 0, 1)[..., None]
    out[..., 3] = np.where(out[..., :3].max(-1) > .5, 255, 0)
    return out


def beams():
    """The sheet of light strips: same layout (a strip reads 16 rows of it, sliding), redrawn 4x as fine light threads."""
    a = np.asarray(Image.open(RES / 'Tower/Retail/Obstacles/HolyScrollBeam.png').convert('RGBA')).astype(float)
    g = a[..., :3].mean(-1) * (a[..., 3] > 0)
    rnd = np.random.default_rng(28)
    out = np.zeros((832, 256))
    # rows 128..191: one 32 x 32 drawing, repeated
    tile = g[128:160, :32]
    wide = big(blur(np.tile(tile, (3, 3)), 1.1), 4)[128:256, 128:256]
    threads = np.zeros((128, 128))
    fx, fy = np.fft.fftfreq(128)[None], np.fft.fftfreq(128)[:, None]
    for width, weight in ((.7, .5), (1.6, .32), (4., .18)):  # the transform wraps round, so the tile does too
        n = np.fft.fft2(rnd.standard_normal((128, 128))) * np.exp(-2 * np.pi ** 2 * width ** 2 * (fx ** 2 + 196 * fy ** 2))
        n = np.fft.ifft2(n).real
        threads += weight * (n - n.mean()) / n.std()
    lit = wide / 255
    drawn = np.clip(lit * (1 + .42 * threads * (1 - lit * .55)), 0, 1)
    drawn = np.clip(drawn * tile.mean() / 255 / drawn.mean(), 0, 1)
    out[512:768] = np.tile(drawn * 255, (2, 2))
    # the rest is only crossed in the first moments: soft shapes without the dither
    for y0, y1 in ((0, 128), (192, 208)):
        out[y0 * 4:y1 * 4] = big(blur(g[y0:y1], .8), 4)
    return np.dstack([out] * 3 + [np.full(out.shape, 255.)])


def star():
    s = 512
    y, x = (np.mgrid[0:s, 0:s] + .5) / s * 2 - 1
    y = y - .05
    r, a = np.hypot(x, y), np.arctan2(x, -y)
    p = np.pi / 5
    f = np.abs((a + p) % (2 * p) - p)
    tip, dent = .93, .43
    # distance to the edge between a tip and the dent beside it
    X, Y = r * np.cos(f), r * np.sin(f)
    dx, dy = dent * np.cos(p) - tip, dent * np.sin(p)
    d = -((X - tip) * dy - Y * dx) / np.hypot(dx, dy)
    h = np.clip(d / .34, 0, 1)
    lit = np.cos(a - np.where((a + p) % (2 * p) > p, 1, -1) * .9 + .75) * .5 + .5   # every arm folded along its middle
    c = np.array([214, 158, 0]) * (1 - lit[..., None]) + np.array([255, 238, 92]) * lit[..., None]
    c = c + (255 - c) * np.exp(-(np.hypot(x + .12, y + .16) / .26) ** 2)[..., None] * .95
    c = np.where((d < .055)[..., None], np.array([150, 96, 0]), c) * (.9 + .1 * h[..., None])
    al = np.clip(d * s / 2 + .5, 0, 1) * 255
    q = np.dstack([c, al]).clip(0, 255).round().astype(np.uint8)
    return np.asarray(Image.fromarray(q).resize((64, 64), Image.LANCZOS)).astype(np.float32)


def put(a, path, meta=None, filter_mode=1, mips=False):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(path, optimize=True)
    m = path.with_name(path.name + '.meta')
    if meta and not m.exists():
        t = meta.read_text()
        t = re.sub(r'guid: \w+', 'guid: ' + uuid.uuid4().hex, t, count=1)
        t = re.sub(r'filterMode: \d', f'filterMode: {filter_mode}', t)
        t = re.sub(r'enableMipMap: \d', f'enableMipMap: {int(mips)}', t)
        m.write_text(t, newline='\n')


if __name__ == '__main__':
    HD = RES / 'Reimagined'
    O = 'Tower/Retail/Obstacles/'
    put(fire(), HD / (O + 'HotRock.png'), RES / (O + 'HotRock.png.meta'))
    put(emblem(), HD / (O + 'HolyScrollCenter.png'), RES / (O + 'HolyScrollCenter.png.meta'), 2, True)
    put(beams(), HD / (O + 'HolyScrollBeam.png'), RES / (O + 'HolyScrollBeam.png.meta'))
    for i in range(10):
        put(flare(i), HD / f'Title/RetailEffects/Flare{i}.png', RES / f'Title/RetailEffects/Flare{i}.png.meta')
    put(star(), MEDIA / 'Reimagined/Title/JordaImpactStar.png')
