"""Where the Redesigned town's small meadow plants grow: only on open lawn, away from paths, walls, soil and other plants.

  python Tools/build_town_meadow.py      (scipy: PYTHONPATH=.agent-python)
Reads the captured town (Monsbaiya.obj and its textures), writes Resources/Reimagined/Town/Details/MeadowPlaces.bytes:
per plant int16 x, y, z (1/200 unit), byte kind (order of KINDS), byte size (1/128). Fixed seed: always the same lawn.
"""
import struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

PROJECT = Path(__file__).parents[1]
MODEL = PROJECT / 'Assets/AzureDreams/Models/Town/CapturedScenes/ad_model_town_min/Monsbaiya.obj'
TEXTURES = PROJECT / 'Assets/AzureDreams/Textures/Town/CapturedScenes/ad_model_town_min/textures'
OUT = PROJECT / 'Assets/AzureDreams/Resources/Reimagined/Town/Details/MeadowPlaces.bytes'
KINDS = ['GrassShort', 'GrassLeft', 'GrassSeed', 'Clover', 'GrassDense', 'Herb', 'Daisy', 'Buttercup', 'PinkFlower']
CELL = 0.1
N = int(128 / CELL)


def load():
    v, t, faces, mat = [], [], [], None
    for line in open(MODEL):
        s = line.split()
        if not s:
            continue
        if s[0] == 'v':
            x, y, z = map(float, s[1:4])
            v.append(((1 - x) * 64, y * 64, (1 - z) * 64))
        elif s[0] == 'vt':
            t.append((float(s[1]), float(s[2])))
        elif s[0] == 'usemtl':
            mat = s[1]
        elif s[0] == 'f':
            q = [c.split('/') for c in s[1:]]
            for k in range(1, len(q) - 1):
                faces.append((mat, [int(c[0]) - 1 for c in (q[0], q[k], q[k + 1])], [int(c[1]) - 1 for c in (q[0], q[k], q[k + 1])]))
    return np.array(v), np.array(t), faces


def maps():
    v, t, faces = load()
    top = np.full((N, N), -99.0)
    lawn = np.zeros((N, N), bool)
    art = {}
    for mat, a, b in faces:
        p, uv = v[a], t[b]
        lo = np.maximum(np.floor(p.min(0) / CELL - .5).astype(int), 0)
        hi = np.minimum(np.ceil(p.max(0) / CELL + .5).astype(int), N)
        d = (p[1, 0] - p[0, 0]) * (p[2, 2] - p[0, 2]) - (p[2, 0] - p[0, 0]) * (p[1, 2] - p[0, 2])
        if abs(d) < 1e-6:  # a wall: no lawn on its line
            n = max(2, int(np.ptp(p, 0).max() / CELL) + 1)
            for i, j in ((0, 1), (1, 2), (2, 0)):
                w = p[i] + (p[j] - p[i]) * np.linspace(0, 1, n)[:, None]
                x, z = np.clip((w[:, 0] / CELL).astype(int), 0, N - 1), np.clip((w[:, 2] / CELL).astype(int), 0, N - 1)
                if p[:, 1].max() > .08:
                    top[z, x] = np.maximum(top[z, x], p[:, 1].max())
                    lawn[z, x] = False
            continue
        x, z = np.meshgrid((np.arange(lo[0], hi[0]) + .5) * CELL, (np.arange(lo[2], hi[2]) + .5) * CELL)
        s = ((x - p[0, 0]) * (p[2, 2] - p[0, 2]) - (p[2, 0] - p[0, 0]) * (z - p[0, 2])) / d
        r = ((p[1, 0] - p[0, 0]) * (z - p[0, 2]) - (x - p[0, 0]) * (p[1, 2] - p[0, 2])) / d
        y = p[0, 1] + s * (p[1, 1] - p[0, 1]) + r * (p[2, 1] - p[0, 1])
        here = top[lo[2]:hi[2], lo[0]:hi[0]]
        inside = (s >= -1e-4) & (r >= -1e-4) & (s + r <= 1.0001) & (y > here - .004)
        if not inside.any():
            continue
        if mat not in art:
            f = TEXTURES / f'{mat}.png'
            art[mat] = np.array(Image.open(f).convert('RGBA')).astype(int) if f.exists() else None
        im = art[mat]
        green = np.zeros(inside.shape, bool)
        ground = any(mat.startswith(q) for q in ('page_13_clut_3014', 'page_10_clut_3014', 'page_11_clut_3014', 'page_12_clut_3014'))
        if im is not None:
            u = uv[0, 0] + s * (uv[1, 0] - uv[0, 0]) + r * (uv[2, 0] - uv[0, 0])
            w = uv[0, 1] + s * (uv[1, 1] - uv[0, 1]) + r * (uv[2, 1] - uv[0, 1])
            c = im[np.clip(((1 - w) * im.shape[0]).astype(int), 0, im.shape[0] - 1), np.clip((u * im.shape[1]).astype(int), 0, im.shape[1] - 1)]
            inside &= c[..., 3] > 8
            green = (c[..., 1] > c[..., 0] * 1.12) & (c[..., 1] > c[..., 2] * 1.3) & (np.ptp(p[:, 1]) < .02)
        here[inside] = y[inside]
        lawn[lo[2]:hi[2], lo[0]:hi[0]][inside] = (green & ground)[inside]
    return top, lawn


def main():
    top, lawn = maps()
    lawn = ndimage.binary_closing(lawn, iterations=2) & (top > -.3) & (top < 1.2)
    step = ndimage.maximum_filter(top, 5) - ndimage.minimum_filter(top, 5) < .03
    room = ndimage.distance_transform_edt(lawn & step) * CELL
    rng = np.random.default_rng(1997)
    noise = ndimage.gaussian_filter(rng.standard_normal((N, N)), 8)
    noise /= noise.std()
    colour = ndimage.gaussian_filter(rng.standard_normal((N, N)), 30)
    colour /= colour.std()
    placed, taken = [], np.zeros((N, N), bool)
    order = rng.permutation(N * N)
    for i in order:
        z, x = divmod(int(i), N)
        if room[z, x] < .34 or taken[z, x]:
            continue
        thick = noise[z, x]
        if rng.random() > (.02 if thick < .2 else .45 if thick < .8 else 1) * .3:
            continue
        near_path = room[z, x] < .8
        r = rng.random()
        if thick > .8 and r < .3:
            kind = 6 if colour[z, x] > .5 else 8 if colour[z, x] < -.6 else 7
        elif near_path:
            kind = rng.choice([0, 0, 3, 4])
        else:
            kind = rng.choice([0, 0, 0, 1, 1, 2, 3, 3, 4, 4, 4, 5], )
        size = rng.uniform(.8, 1.2)
        placed.append(((x + rng.random()) * CELL, top[z, x], (z + rng.random()) * CELL, int(kind), size))
        gap = 2 if thick > .8 else 4
        taken[max(0, z - gap):z + gap + 1, max(0, x - gap):x + gap + 1] = True
    placed.sort(key=lambda p: (int(p[0] // 16), int(p[2] // 16)))
    OUT.write_bytes(b''.join(struct.pack('<hhhBB', round(x * 200), round(y * 200), round(z * 200), k, round(s * 128)) for x, y, z, k, s in placed))
    print('lawn', round(lawn.sum() * CELL * CELL), 'units,', len(placed), 'plants', np.bincount([p[3] for p in placed], minlength=9).tolist())
    img = np.zeros((N, N, 3), np.uint8)
    img[lawn] = (40, 90, 20)
    img[room >= .34] = (70, 140, 30)
    for x, y, z, k, s in placed:
        img[int(z / CELL), int(x / CELL)] = (255, 220, 60) if k > 5 else (220, 255, 200)
    Image.fromarray(img).save(PROJECT / 'Validation/Look60/meadow.png')


if __name__ == '__main__':
    main()
