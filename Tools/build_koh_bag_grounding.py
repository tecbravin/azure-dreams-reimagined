"""Measure the installed HD bag atlas soles and author row pivots, without changing image pixels."""
from pathlib import Path
import hashlib
import json
import sys

P = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(P / '.agent-python'))
from PIL import Image


def build(atlas_path=None):
    atlas_path = Path(atlas_path) if atlas_path else P / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohActionsHD/bag.png'
    image = Image.open(atlas_path).convert('RGBA')
    assert image.size == (1536, 384), image.size
    support = []
    for row in range(2):
        bottoms = []
        for col in range(8):
            cel = image.crop((col * 192, row * 192, (col + 1) * 192, (row + 1) * 192))
            bounds = cel.getchannel('A').point(lambda a: 255 if a >= 32 else 0).getbbox()
            assert bounds, (row, col)
            bottoms.append(bounds[3])
        assert max(bottoms) - min(bottoms) <= 1, (row, bottoms)
        support.append(max(bottoms) / 3)
    result = {'columns': 8, 'rows': 2, 'nativeCellSize': 64,
              'supportBottomPixels': support, 'solePaddingPixels': .25}
    atlas_path.with_name('bag-grounding.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    print(json.dumps({'grounding': result, 'atlasSha256': hashlib.sha256(atlas_path.read_bytes()).hexdigest()}))
    return result


if __name__ == '__main__':
    build()
