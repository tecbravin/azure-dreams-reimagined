"""Deterministic base for Kewne HD sprite sheets (same method as Koh: Tools/koh_hd_base.py + koh_hd_parts.py).

Sources (retail, 64 px cells, 5 view rows: front, front-3/4, side, back-3/4, back; other octants are mirrors):
  locomotion  Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png   512x320 = 8 columns (hover / wing-beat cycle)
  actions     Assets/AzureDreams/Sprites/Characters/kewne-actions.png      576x320 = 9 columns (cast, attack, hit, sleep... poses)
Both use the same 15 retail colours.

  python Tools/kewne_hd_base.py guides [--sheet locomotion|actions|both] [--scale 8]
  python Tools/kewne_hd_base.py parts  [--sheet ...] [--scale 8]
  python Tools/kewne_hd_base.py check SHEET.png --sheet locomotion|actions [--snap OUT.png] [--min-iou 0.80]
Output: ArtExperiments/KewneHDBase/<sheet>/ (same files as Koh: reference/smooth/regions/outline/mask sheets, frames/, palette,
layout JSON, parts/ with the semantic part map).  GPT instructions: ArtExperiments/KewneHDBase/README-GPT.md
"""
import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import koh_hd_base as base
import koh_hd_parts as parts

ROOT = base.ROOT
SHEETS = {
    'locomotion': ('Assets/AzureDreams/Sprites/Characters/kewne-locomotion.png', 8,
                   [f'hover{i}' for i in range(1, 9)]),
    'actions': ('Assets/AzureDreams/Sprites/Characters/kewne-actions.png', 9,
                [f'action{i}' for i in range(9)]),
}

KEWNE_PARTS = [
    (0, 'background', (0, 0, 0), 'transparent'),
    (1, 'indigo', (60, 30, 150), 'deep indigo contour and shading on blue areas (#3f2f97)'),
    (2, 'blue', (60, 100, 255), 'blue fur: ears/horns, head, wings, tail (#4f5fd7, #6797fb)'),
    (3, 'glow', (0, 230, 230), 'cyan glow: muzzle, chest, wing/tail core (#3fdbe3, #97f7e3)'),
    (4, 'gold', (255, 210, 60), 'gold body, arms and goggles (#f7c74f, #ffe34f)'),
    (5, 'highlight', (255, 250, 200), 'cream highlights on gold (#fbeba7, #fffbdb, #cfc77f)'),
    (6, 'orange', (240, 130, 40), 'orange rims, feet and claws (#ef872f)'),
    (7, 'rosy', (180, 100, 90), 'rosy-brown feet/underside (#a7675f)'),
    (8, 'shadow', (95, 79, 79), 'dark grey-brown shadow, wing struts, drop shadow (#5f4f4f)'),
    (9, 'whisker', (235, 235, 235), 'white/grey whiskers and sparkles (#ebebeb, #afc7bf)'),
]
BY_HEX = {
    (0x3f, 0x2f, 0x97): 1, (0x4f, 0x5f, 0xd7): 2, (0x67, 0x97, 0xfb): 2, (0x3f, 0xdb, 0xe3): 3, (0x97, 0xf7, 0xe3): 3,
    (0xf7, 0xc7, 0x4f): 4, (0xff, 0xe3, 0x4f): 4, (0xfb, 0xeb, 0xa7): 5, (0xff, 0xfb, 0xdb): 5, (0xcf, 0xc7, 0x7f): 5,
    (0xef, 0x87, 0x2f): 6, (0xa7, 0x67, 0x5f): 7, (0x5f, 0x4f, 0x4f): 8, (0xeb, 0xeb, 0xeb): 9, (0xaf, 0xc7, 0xbf): 9,
}


def kewne_classify(rgb, yf, dy=0, view=0):
    return BY_HEX.get(tuple(rgb), 8)


def configure(name, scale):
    src, cols, gait = SHEETS[name]
    base.SRC = ROOT / src
    base.OUT = ROOT / 'ArtExperiments/KewneHDBase' / name
    base.COLS, base.ROWS, base.GAIT = cols, 5, gait
    parts.PARTS = KEWNE_PARTS
    parts.ID = {n: i for i, n, _, _ in KEWNE_PARTS}
    parts.classify = kewne_classify


def main():
    ap = argparse.ArgumentParser(); sub = ap.add_subparsers(dest='cmd', required=True)
    for n in ('guides', 'parts'):
        p = sub.add_parser(n); p.add_argument('--sheet', default='both'); p.add_argument('--scale', type=int, default=8)
    k = sub.add_parser('check'); k.add_argument('sheet_png'); k.add_argument('--sheet', required=True)
    k.add_argument('--snap'); k.add_argument('--min-iou', type=float, default=0.80)
    a = ap.parse_args()
    names = list(SHEETS) if getattr(a, 'sheet', 'both') == 'both' else [a.sheet]
    for name in names:
        configure(name, getattr(a, 'scale', 8))
        if a.cmd == 'guides':
            base.guides(a.scale)
            lay = base.OUT / 'koh-hd-layout.json'
            if lay.exists(): lay.replace(base.OUT / 'kewne-hd-layout.json')
        elif a.cmd == 'parts':
            parts.build(a.scale)
        else:
            base.check(a.sheet_png, a.min_iou, a.snap)


if __name__ == '__main__':
    main()
