#!/usr/bin/env python3
"""Builds the remake's Guy kneeling pose (gy_kneel) used by the prologue childhood scene.

The retail field bank F_act_guy has no kneeling cel, so the pose is composed from the HD
cel 43 (lunge) of Resources/Reimagined/Town/Residents/Retail/gy.png. The classic-mode cel
is the same pose reduced to the retail 96 px cell and snapped to the colours of the retail
atlas. Run from the project root:  python3 Tools/build_guy_kneel.py
(Writes only the two gy_kneel.png files; the .json manifests are hand-authored.)
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageChops

RESOURCES = Path(__file__).resolve().parents[1] / 'Assets/AzureDreams/Resources'
HD = RESOURCES / 'Reimagined/Town/Residents/Retail'
RETAIL = RESOURCES / 'Town/Residents/Retail'

atlas = Image.open(HD / 'gy.png').convert('RGBA')
C = 432
i = 43
f = atlas.crop(((i % 8) * C, (i // 8) * C, (i % 8 + 1) * C, (i // 8 + 1) * C))
S = 4  # work supersampled so rotations stay clean
big = f.convert('RGBa').resize((C * S, C * S), Image.BICUBIC).convert('RGBA')


def mask(poly):
    m = Image.new('L', big.size, 0)
    ImageDraw.Draw(m).polygon([(x * S, y * S) for x, y in poly], fill=255)
    return m


def cut(m):
    out = big.copy()
    out.putalpha(ImageChops.multiply(big.getchannel('A'), m))
    return out


front_boot = [(183, 253), (210, 253), (212, 262), (215, 272), (213, 281), (198, 286),
              (180, 290), (167, 287), (160, 279), (161, 269), (170, 262), (182, 258)]
front_leg = [(197, 213), (228, 217), (229, 226), (221, 232), (219, 241), (220, 251),
             (213, 258), (195, 259), (184, 255), (179, 246), (180, 236), (187, 227), (193, 219)]
back_leg = [(221, 230), (229, 224), (240, 231), (248, 222), (250, 209), (260, 205),
            (272, 220), (279, 233), (278, 244), (268, 248), (257, 247), (249, 241),
            (235, 243), (220, 237)]
glove = [(227, 202), (240, 200), (251, 205), (253, 225), (249, 234), (240, 237),
         (232, 233), (227, 222)]

m_boot, m_front, m_back, m_glove = map(mask, (front_boot, front_leg, back_leg, glove))
m_back = ImageChops.subtract(m_back, m_glove)
m_upper = Image.new('L', big.size, 255)
for m in (m_boot, m_front, m_back):
    m_upper = ImageChops.subtract(m_upper, m)
ImageDraw.Draw(m_upper).rectangle([0, 238 * S, C * S, C * S], fill=0)
m_upper = ImageChops.lighter(m_upper, m_glove)


def shade(layer, k):
    r, g, b, a = layer.split()
    return Image.merge('RGBA', (r.point(lambda v: int(v * k)), g.point(lambda v: int(v * k)),
                                b.point(lambda v: int(v * k)), a))


def move(layer, dx, dy, angle=0.0, center=None):
    if angle:
        layer = layer.convert('RGBa').rotate(angle, resample=Image.BICUBIC, center=(center[0] * S, center[1] * S)).convert('RGBA')
    out = Image.new('RGBA', layer.size, (0, 0, 0, 0))
    out.paste(layer, (int(dx * S), int(dy * S)))
    return out


DROP = 32
canvas = Image.new('RGBA', big.size, (0, 0, 0, 0))
# Shin lying on the ground between the rear knee and the raised heel.
shin = [(222, 262), (238, 262), (250, 266), (258, 272), (256, 283), (244, 290), (230, 292), (220, 286)]
pen = ImageDraw.Draw(canvas)
pen.polygon([(x * S, y * S) for x, y in shin], fill=(150, 108, 52, 255))
pen.line([(x * S, y * S) for x, y in shin + shin[:1]], fill=(38, 20, 10, 255), width=int(2.6 * S), joint='curve')
# Rear leg: thigh straight down from the hip to the knee on the ground, raised heel
# trailing behind (visually clockwise rotation lowers it).
rear_thigh = shade(cut(m_front), 0.70)
canvas.alpha_composite(move(rear_thigh, 12, 33, 12, (212, 220)))
canvas.alpha_composite(move(shade(cut(m_back), 0.88), -6, 27, -30, (221, 232)))
# Front leg: boot planted forward, thigh almost level from hip to knee.
canvas.alpha_composite(move(cut(m_boot), -5, 5))
canvas.alpha_composite(move(cut(m_front), -3, DROP - 3, -43, (214, 221)))
canvas.alpha_composite(move(cut(m_upper), 0, DROP))

small = canvas.convert('RGBa').resize((C, C), Image.BOX).convert('RGBA')
small.save(HD / 'gy_kneel.png')

# Classic cel: 4 HD px = 1 retail px, feet anchor (216, 296) -> (48, 68).
reduced = small.crop((216 - 48 * 4, 296 - 68 * 4, 216 + 48 * 4, 296 + 28 * 4)) \
    .convert('RGBa').resize((96, 96), Image.BOX).convert('RGBA')
source = np.array(Image.open(RETAIL / 'gy.png').convert('RGBA'))
palette = np.unique(source[source[..., 3] > 128][:, :3], axis=0).astype(int)
pixels = np.array(reduced).astype(int)
nearest = ((pixels[..., None, :3] - palette[None, None]) ** 2).sum(-1).argmin(-1)
out = np.zeros_like(pixels)
out[..., :3] = palette[nearest]
out[..., 3] = np.where(pixels[..., 3] > 120, 255, 0)
out[out[..., 3] == 0] = 0
Image.fromarray(out.astype(np.uint8)).save(RETAIL / 'gy_kneel.png')
print('wrote gy_kneel.png (classic and HD)')
