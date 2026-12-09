"""Keep HD monster art from dipping below its ground pivot (Reimagined/Monsters/HD/<name>.json).

The actor depth plane stands at the pivot, so any opaque pixels drawn below it (front paws of the big
quadrupeds) are hidden by the floor. For each frame rect the pivot is raised to the lowest opaque row
(alpha >= 128) when the art reaches below it; frames already above the ground are left as they are.
Reads the source atlas from Validation/HdMove/Originals/Monsters/HD/<name>.png (the shipped blob is DXT5).

Run: python Tools/ground_monster_hd_pivots.py Tyrant Maximum Dragon
     python Tools/ground_monster_hd_pivots.py --snap Frog   (also lowers pivots under floating art)
"""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]

def ground(name, snap=False):
    js = ROOT / f'Assets/AzureDreams/Resources/Reimagined/Monsters/HD/{name}.json'
    raw = js.read_bytes(); crlf = b'\r\n' in raw
    data = json.loads(raw.decode('utf-8-sig'))
    alpha = np.array(Image.open(ROOT / f'Validation/HdMove/Originals/Monsters/HD/{name}.png').convert('RGBA'))[..., 3]
    height = alpha.shape[0]; ppu = data['pixelsPerUnit']; raised = []
    for index, rect in enumerate(data['frameRects']):
        x, y, w, h = rect['x'], rect['y'], rect['width'], rect['height']
        top = height - (y + h)
        rows = np.where((alpha[top:top + h, x:x + w] >= 128).any(1))[0]
        if not len(rows): continue
        bottom = (h - 1 - rows[-1]) / h          # empty fraction under the art
        if rect['pivotY'] > bottom + 1e-6 or (snap and rect['pivotY'] < bottom - 1e-6):
            raised.append((index, round((rect['pivotY'] - bottom) * h / ppu, 3)))
            rect['pivotY'] = bottom
    # Keep the file's own layout (compact one-line or indented).
    text = json.dumps(data, indent=2) if b'\n' in raw.strip() else json.dumps(data)
    if crlf: text = text.replace('\n', '\r\n')
    js.write_text(text, encoding='utf-8', newline='')
    return raised

if __name__ == '__main__':
    snap = '--snap' in sys.argv
    for name in [a for a in sys.argv[1:] if a != '--snap']:
        r = ground(name, snap)
        print(name, len(r), 'frames raised, max', max((v for _, v in r), default=0), 'units')
