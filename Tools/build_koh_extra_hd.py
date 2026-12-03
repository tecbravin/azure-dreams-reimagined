"""Koh HD kit for the retail banks NOT covered by ArtExperiments/KohActionsHD (bath, swimming, swimsuit locomotion).
Reuses build_koh_action_hd (prepare/assemble) with another output folder and bank list.
Usage (from Tools/): python build_koh_extra_hd.py prepare | assemble"""
import sys, json
from pathlib import Path
import build_koh_action_hd as A
from PIL import Image
P = A.P
A.O = P / 'ArtExperiments/KohExtraSheetsHD/Guided-v1'
A.BANKS = [
 # name, source, cell px, columns, rows, used columns   (bath rows are sequences, not directions)
 ('bath', 'Assets/AzureDreams/Resources/Town/Retail/koh-bath.bytes', 96, 2, 3, [0, 1]),
 ('swimming', 'Assets/AzureDreams/Resources/Town/Retail/koh-swimming.bytes', 64, 7, 5, list(range(7))),
 ('swimsuit', 'Assets/AzureDreams/Resources/Town/Retail/koh-swimsuit.bytes', 64, 17, 5, list(range(17))),
]
def identity():
    """Approved normal-costume HD idle per view, to keep face/hair identical (attach with every prompt)."""
    out = A.O / 'References'; out.mkdir(parents=True, exist_ok=True)
    sheet = Image.open(P / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png').convert('RGBA')
    cell = 192; rows = [0, 1, 2, 3, 4]  # south, SW, W, NW, N = the five drawn views (front..back)
    strip = Image.new('RGBA', (cell * 5, cell))
    for i, r in enumerate(rows): strip.alpha_composite(sheet.crop((0, r * cell, cell, (r + 1) * cell)), (i * cell, 0))
    strip.save(out / 'identity-approved-idle-5views.png')
if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'prepare'
    if cmd == 'prepare': A.prepare(); identity()
    else: A.assemble('--previews' in sys.argv)
