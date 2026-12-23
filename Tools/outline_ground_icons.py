"""Pale rim and slightly brighter colours for thin, dark ground icons (swords and wands), which vanished on the tower floor.

Only the ground copies change; inventory art and ../_Redesigned assets/item_icons stay as they are. The untouched files are
kept in ../Old Files/GroundItems - sem contorno and are always the source, so it can be run again.
Run from the project root: python Tools/outline_ground_icons.py
"""
import shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

GROUND = Path('Assets/StreamingAssets/Media/Reimagined/GroundItems')
KEEP = Path('../Old Files/GroundItems - sem contorno')
NAMES = ('sword', 'troll_sword', 'wand')
RIM, COLOUR, STRENGTH = 5, (240, 226, 190), .7  # rim in pixels of a 256 px icon


def main():
    KEEP.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        source = KEEP / (name + '.png')
        if not source.exists():
            shutil.copy2(GROUND / (name + '.png'), source)
        icon = Image.open(source).convert('RGBA')
        size = icon.width + 2 * (RIM + 1)
        canvas = Image.new('RGBA', (size, size))
        canvas.paste(icon, (RIM + 1, RIM + 1))
        rgba = np.asarray(canvas).astype(float)
        rgba[..., :3] = 255 * (rgba[..., :3] / 255) ** .82  # lifts the dark parts, keeps white
        alpha = canvas.getchannel('A')
        ys, xs = np.mgrid[-RIM:RIM + 1, -RIM:RIM + 1]
        solid, rim = np.asarray(alpha) > 100, np.zeros((size, size), bool)
        for dy, dx in zip(ys[xs ** 2 + ys ** 2 <= RIM ** 2], xs[xs ** 2 + ys ** 2 <= RIM ** 2]):
            rim |= np.roll(solid, (dy, dx), (0, 1))
        rim = np.asarray(Image.fromarray((rim * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6))) / 255.0 * STRENGTH
        a = rgba[..., 3:] / 255
        out_a = a + rim[..., None] * (1 - a)
        rgb = (rgba[..., :3] * a + np.array(COLOUR) * rim[..., None] * (1 - a)) / np.maximum(out_a, 1e-4)
        Image.fromarray(np.dstack([rgb, out_a * 255]).round().clip(0, 255).astype(np.uint8)).save(GROUND / (name + '.png'), optimize=True)
        print(name, size)


if __name__ == '__main__':
    main()
