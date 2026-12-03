"""Roost's town sprite bank (not an original character): 4-direction idle pixel art with rounded, shaded volumes in the retail resident
bank format (64 px cells, feet 15 px above the cell bottom), colours from his accepted portrait
(_Redesigned assets/Portraits/Accepted/Roost_variant0_frame0.png): straw hat with a red band, red plaid
shirt, denim overalls with braces and brass buckles, dark beard, work boots.

Frames: 0 = side (facing screen-left; the view mirrors it for the right), 1 = front, 2 = back.
Output: Assets/AzureDreams/Resources/Town/Residents/Retail/roost.png + roost.json
Usage: python Tools/generate_roost_sprite.py   (from the Unity project root)
"""
import json
from PIL import Image

CELL = 64
OUT = 'Assets/AzureDreams/Resources/Town/Residents/Retail/'

STRAW, STRAW_D, STRAW_L = (224, 181, 84), (170, 128, 52), (245, 214, 130)
BAND = (150, 46, 38)
SKIN, SKIN_D = (207, 139, 88), (160, 98, 58)
BEARD, HAIR = (62, 40, 26), (55, 36, 24)
SHIRT, SHIRT_D, SHIRT_L = (178, 40, 32), (118, 24, 20), (226, 98, 78)
DENIM, DENIM_D, DENIM_L = (46, 80, 118), (30, 55, 86), (78, 116, 156)
BRASS = (222, 180, 70)
BOOT, BOOT_L = (77, 46, 34), (110, 70, 48)
OUTLINE = (28, 18, 14)


class Canvas:
    def __init__(self):
        self.px = {}

    def rect(self, x0, y0, x1, y1, color):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.px[(x, y)] = color

    def dot(self, x, y, color):
        self.px[(x, y)] = color

    def volume(self, cx, cy, rx, ry, color, plaid=False):
        """Rounded pixel surface, lit from above-left; no flat rectangular limbs."""
        import math
        for y in range(int(cy - ry), int(cy + ry) + 1):
            for x in range(int(cx - rx), int(cx + rx) + 1):
                nx, ny = (x - cx) / rx, (y - cy) / ry
                if nx * nx + ny * ny > 1:
                    continue
                nz = math.sqrt(max(0, 1 - nx * nx - ny * ny))
                light = max(0, -.38 * nx - .48 * ny + .78 * nz)
                # Discrete light bands keep the field art crisp at its native resolution.
                shade = .60 + round(light * 5) * .105
                if plaid and (x % 5 == 0 or y % 5 == 0):
                    shade *= .72
                self.dot(x, y, tuple(min(255, round(v * shade)) for v in color))

    def ellipse(self, cx, cy, rx, ry, color):
        for y in range(int(cy - ry), int(cy + ry) + 1):
            for x in range(int(cx - rx), int(cx + rx) + 1):
                if ((x - cx) / max(rx, .5)) ** 2 + ((y - cy) / max(ry, .5)) ** 2 <= 1.0:
                    self.px[(x, y)] = color

    def plaid(self, x0, y0, x1, y1):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if (x, y) not in self.px: continue
                if self.px[(x, y)] != SHIRT: continue
                if (x - x0) % 4 == 0 or (y - y0) % 4 == 0:
                    self.px[(x, y)] = SHIRT_D if ((x - x0) % 4 == 0) ^ ((y - y0) % 4 == 0) else SHIRT_L

    def image(self):
        img = Image.new('RGBA', (CELL, CELL), (0, 0, 0, 0))
        for (x, y), c in self.px.items():
            if 0 <= x < CELL and 0 <= y < CELL: img.putpixel((x, y), c + (255,))
        # 1 px dark outline, like the original field sprites
        out = img.copy()
        for y in range(CELL):
            for x in range(CELL):
                if img.getpixel((x, y))[3]: continue
                if any(0 <= x + dx < CELL and 0 <= y + dy < CELL and img.getpixel((x + dx, y + dy))[3]
                       for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                    out.putpixel((x, y), OUTLINE + (255,))
        return out


def hat(c, cx=32, side=False):
    # Curved brim, underside shadow, rounded crown and a band following its volume.
    c.volume(cx, 12, 14, 3.5, STRAW_D)
    c.volume(cx - 1, 10.5, 14, 3.3, STRAW)
    c.volume(cx, 7.5, 8, 4.5, STRAW)
    c.volume(cx, 9, 8, 2, BAND)
    c.volume(cx - 1, 6.5, 7, 2.7, STRAW)
    for x in range(cx - 11, cx + 12, 3):
        c.dot(x, 11, STRAW_L if x < cx else STRAW_D)
    for x in range(cx - 5, cx + 6, 3):
        c.dot(x, 5, STRAW_L)


def legs_and_boots(c, left, right, back=False):
    for i, (x0, x1) in enumerate((left, right)):
        mid = (x0 + x1) / 2
        c.volume(mid, 40, 4.2, 7, DENIM if i == 0 else DENIM_D)
        c.volume(mid - (0 if back else 1), 47, 4.8, 2, BOOT)
        c.rect(int(mid - 3), 49, int(mid + 3), 49, OUTLINE)
        c.dot(int(mid - 2), 46, BOOT_L)
        c.rect(int(mid - 2), 43, int(mid + 1), 43, DENIM_L)


def front():
    c = Canvas()
    legs_and_boots(c, (25, 30), (35, 40))
    c.volume(32, 29, 12, 11, SHIRT, plaid=True)
    for x in (22, 42):
        c.volume(x, 26, 5, 7, SHIRT, plaid=True)
        c.volume(x, 31, 4, 2, SHIRT_L)
        c.volume(x, 34, 3.4, 4, SKIN)
        c.dot(x - 1, 33, (240, 173, 111))
    c.volume(32, 36, 10, 4, DENIM)
    # Open shirt and separate shoulder straps, like the portrait (no large bib).
    c.volume(32, 23, 3, 3, SKIN)
    for x in (26, 37):
        for y in range(22, 35):
            c.rect(x, y, x + 2, y, DENIM)
            c.dot(x, y, DENIM_L)
        c.rect(x, 27, x + 2, 29, BRASS)
        c.dot(x + 1, 28, DENIM_D)
    c.rect(31, 26, 31, 34, SHIRT_D)
    for y in (27, 31, 34): c.dot(32, y, (218, 210, 181))
    c.rect(25, 36, 39, 36, DENIM_L)
    c.rect(31, 35, 33, 37, BRASS)
    c.volume(32, 17, 7, 6, HAIR)
    c.volume(32, 17, 6, 5, SKIN)
    c.volume(32, 20, 5.5, 2.5, BEARD)
    c.volume(31, 17, 2, 2, SKIN)
    c.rect(28, 19, 35, 19, (232, 178, 116))
    c.rect(29, 20, 34, 20, (100, 54, 29))
    c.rect(27, 14, 36, 15, SKIN_D)
    c.dot(28, 16, OUTLINE); c.dot(35, 16, OUTLINE)
    hat(c)
    return c.image()


def back():
    c = Canvas()
    legs_and_boots(c, (25, 30), (35, 40), back=True)
    c.volume(32, 29, 12, 11, SHIRT, plaid=True)
    for x in (22, 42):
        c.volume(x, 26, 5, 7, SHIRT, plaid=True)
        c.volume(x, 31, 4, 2, SHIRT_L)
        c.volume(x, 34, 3.4, 4, SKIN)
    c.volume(32, 36, 10, 4, DENIM)
    for i in range(12):
        for x in (26 + i, 37 - i):
            c.rect(x, 22 + i, x + 1, 22 + i, DENIM)
            c.dot(x, 22 + i, DENIM_L)
    c.rect(25, 36, 39, 36, DENIM_L)
    c.volume(32, 17, 7, 6, HAIR)
    c.volume(32, 21, 4, 1.8, SKIN_D)
    hat(c)
    return c.image()


def side():
    c = Canvas()
    legs_and_boots(c, (29, 33), (34, 38))
    c.volume(32, 29, 9, 11, SHIRT, plaid=True)
    c.volume(31, 36, 8, 4, DENIM)
    for y in range(22, 35):
        c.rect(29, y, 31, y, DENIM)
        c.dot(29, y, DENIM_L)
    c.rect(29, 27, 31, 29, BRASS)
    c.volume(35, 26, 4.5, 7, SHIRT, plaid=True)
    c.volume(35, 31, 4, 2, SHIRT_L)
    c.volume(34, 34, 3, 4, SKIN)
    c.volume(32, 17, 6, 6, HAIR)
    c.volume(29, 17, 5, 5, SKIN)
    c.volume(25, 17, 2, 1.5, SKIN)
    c.volume(29, 20, 5, 2.5, BEARD)
    c.rect(25, 19, 30, 19, (232, 178, 116))
    c.dot(25, 15, OUTLINE)
    hat(c, 30, side=True)
    return c.image()


frames = [side(), front(), back()]
atlas = Image.new('RGBA', (CELL * 4, CELL), (0, 0, 0, 0))
for i, f in enumerate(frames): atlas.alpha_composite(f, (i * CELL, 0))
atlas.save(OUT + 'roost.png')
idle = [{'frames': [0], 'ticks': [2], 'loop': False}, {'frames': [1], 'ticks': [2], 'loop': False},
        {'frames': [0], 'ticks': [2], 'loop': False}, {'frames': [2], 'ticks': [2], 'loop': False}]
bank = {'cellSize': CELL, 'columns': 4, 'frameCount': 3, 'pivotX': 0.5, 'pivotY': 15 / 64, 'ticksPerSecond': 60,
        'clips': [{'key': 'idle', 'directions': idle}, {'key': 'walk', 'directions': idle}],
        'source': {'generated': 'Tools/generate_roost_sprite.py (not an original character)'}, 'groundingPixels': 0.0}
open(OUT + 'roost.json', 'w').write(json.dumps(bank, indent=1) + '\n')
print('ok')
