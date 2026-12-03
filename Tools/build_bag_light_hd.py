"""Build the Reimagined familiar-from-bag light sheet (Resources/Reimagined/Tower/SummoningLightHD.png).

Sources: the retail Tower SummoningSheet (bag, native 256 px) and ArtExperiments/FamiliarBagLightHD/BagLight-HD-source.png
(generated blue light, kept for this purpose). Four frames of 256x712 (8x the native 32x89 retail frame), laid out
like retail frames 0-3 of the light row: growth stages of the beam over the retail bag. The Monster Hut light is NOT touched.
Run: python Tools/build_bag_light_hd.py
"""
from pathlib import Path
from PIL import Image
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
SHEET = ROOT / 'Assets/AzureDreams/Resources/Tower/SummoningSheet.png'
LIGHT = ROOT / 'ArtExperiments/FamiliarBagLightHD/BagLight-HD-source.png'
OUT = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower/SummoningLightHD.png'
S = 8                      # native pixel -> output pixels
FW, FH = 32, 89            # native frame size (retail frame rect 64x178 at 512 scale)
BAG_TOP = 66               # native row where the bag starts (beam base overlaps it)
LIGHT_W, LIGHT_H = 26, 63  # native size of the retail beam
STAGES = [(0.40, 0.75, 0.95), (0.70, 0.90, 1.00), (1.00, 1.00, 0.96), (1.00, 1.00, 1.05)]  # height, alpha, width

sheet = Image.open(SHEET).convert('RGBA')
assert sheet.size == (256, 256)
frame3 = sheet.crop((128 + 32 * 3, 80, 128 + 32 * 4, 80 + FH))
bag = frame3.crop((0, BAG_TOP, FW, FH)).resize((FW * S, (FH - BAG_TOP) * S), Image.BICUBIC)

light = Image.open(LIGHT).convert('RGBA')
box = light.getchannel('A').point(lambda v: 255 if v > 12 else 0).getbbox()
light = light.crop(box)

out = Image.new('RGBA', (FW * S * 4, FH * S), (0, 0, 0, 0))
for i, (h, alpha, width) in enumerate(STAGES):
    w_px, h_px = int(LIGHT_W * S * width), int(LIGHT_H * S * h)
    beam = light.resize((w_px, h_px), Image.LANCZOS)
    if alpha < 1:
        a = np.array(beam)
        a[..., 3] = (a[..., 3] * alpha).astype(np.uint8)
        beam = Image.fromarray(a)
    frame = Image.new('RGBA', (FW * S, FH * S), (0, 0, 0, 0))
    base_y = BAG_TOP * S + 20
    frame.alpha_composite(beam, ((FW * S - w_px) // 2 - 4 * S // 2, base_y - h_px))
    frame.alpha_composite(bag, (0, BAG_TOP * S))
    out.alpha_composite(frame, (i * FW * S, 0))
OUT.parent.mkdir(parents=True, exist_ok=True)
out.save(OUT)
preview = Image.new('RGBA', out.size, (40, 40, 60, 255)); preview.alpha_composite(out)
prev = ROOT / 'Validation/BagLightHD/summoning-light-hd-preview.png'
prev.parent.mkdir(parents=True, exist_ok=True)
preview.resize((out.width // 2, out.height // 2), Image.LANCZOS).save(prev)
print('wrote', OUT, out.size)
