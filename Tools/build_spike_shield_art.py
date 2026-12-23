"""Spike Shield (shield id 15): the Steel Shield (id 6) in darker, iron-like metal, for both art styles.

Classic: KohEquipment.png row 26 -> Resources/Tower/KohSpikeShield.png. Redesigned: KohWeaponsHD/Shield06 -> CustomShield04.
"""
from pathlib import Path
import numpy as np
from PIL import Image
A = Path(__file__).resolve().parents[1] / 'Assets/AzureDreams/Resources'


def iron(im):
    p = np.asarray(im.convert('RGBA')).astype(np.float32); rgb = p[..., :3] / 255; grey = (rgb @ np.float32([.3, .59, .11]))[..., None]
    rgb = grey + (rgb - grey) * .45  # the leather strap keeps a hint of brown
    rgb = .74 * rgb ** 1.25 * np.float32([.94, .97, 1.06]); p[..., :3] = np.clip(rgb * 255, 0, 255).round(); return Image.fromarray(p.astype(np.uint8), 'RGBA')


iron(Image.open(A / 'Tower/KohEquipment.png').crop((0, 26 * 64, 320, 27 * 64))).save(A / 'Tower/KohSpikeShield.png')
iron(Image.open(A / 'Reimagined/Tower/KohWeaponsHD/Shield06.png')).save(A / 'Reimagined/Tower/KohWeaponsHD/CustomShield04.png')
