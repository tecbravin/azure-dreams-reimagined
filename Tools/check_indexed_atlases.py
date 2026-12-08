"""Fail if an indexed monster sheet lost its palette indices (e.g. to a lossy PNG optimiser).

The Classic monster sheets store the palette index (0..63) in the red channel and look nearly black,
so TinyPNG/pngquant merge the indices into one or two colours and every monster becomes a flat
silhouette. That happened on 2026-12-03 (commit 01fadecd) and went unnoticed until 2026-12-08.

Run: python Tools/check_indexed_atlases.py   (exit code 1 when a sheet is damaged)
Restore: Tools/build_retail_monster_actions.py (RetailActions, cell 128), build_community_monster_atlases.py
(Community + StreamingAssets, then keep the existing manifest), build_racetrack_nyuel.ps1.
"""
import sys
import warnings
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
FOLDERS = (
    "Assets/AzureDreams/Resources/Monsters/RetailActions",
    "Assets/AzureDreams/Resources/Monsters/Community",
    "Assets/StreamingAssets/Monsters/Community",
    "Assets/AzureDreams/Resources/Town/Racetrack",
    "Assets/AzureDreams/Sprites/Monsters/Community",
)
MIN_INDICES = 3  # every real sheet uses at least 13; a damaged one has 1-2


def damaged(path):
    with Image.open(path) as image:
        pixels = np.array(image.convert("RGBA"))
    opaque = pixels[..., 3] > 0
    if not opaque.any():
        return None
    red, green, blue = (pixels[..., c][opaque] for c in range(3))
    if green.max() or blue.max() or red.max() >= 64:
        return None  # not an indexed sheet (RGB art)
    count = len(np.unique(red))
    return count if count < MIN_INDICES else None


def main():
    warnings.filterwarnings("ignore")
    bad = []
    checked = 0
    for folder in FOLDERS:
        for path in sorted((PROJECT / folder).glob("*.png")):
            checked += 1
            count = damaged(path)
            if count is not None:
                bad.append(f"{path.relative_to(PROJECT)}: only {count} palette index(es)")
    print(f"checked {checked} sheets, damaged {len(bad)}")
    for line in bad:
        print("  " + line)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
