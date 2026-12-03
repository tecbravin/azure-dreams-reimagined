"""Measure the stable eye anchor; export presentation offsets without editing artwork."""
import hashlib
import json
from pathlib import Path
from PIL import Image

project = Path(__file__).resolve().parents[1]
source = project / 'Assets/StreamingAssets/Media/Reimagined/Title/AngelOpeningFrames.png'
with Image.open(source) as image:
    assert image.size == (3970, 396), 'Review the face ROI if the artwork changes'
    width = image.width // 10
    anchors = []
    for frame in range(10):
        # Dark blue iris pixels, excluding wings, hair, halo and translucent aura.
        points = [x for y in range(100, 140) for x in range(160, 235)
                  for r, g, b, a in [image.getpixel((frame * width + x, y))]
                  if a > 240 and b - r > 45 and b - g > 10 and r < 130]
        assert len(points) >= 50, f'Missing eye anchor in frame {frame}'
        anchors.append((min(points) + max(points)) / 2)
    data = dict(atlasWidth=image.width, atlasHeight=image.height,
                xOffsets=[anchors[0] - x for x in anchors],
                referenceEyeX=anchors[0], measuredEyeX=anchors,
                sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest())
target = project / 'Assets/AzureDreams/Resources/Reimagined/Title/AngelOpeningAlignment.json'
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')
assert all(abs(anchor + offset - anchors[0]) < .001 for anchor, offset in zip(anchors, data['xOffsets']))
print('Offsets:', data['xOffsets'], 'Aligned eye X:', anchors[0])
