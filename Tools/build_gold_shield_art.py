"""Builds Resources/Tower/KohGoldShield.png (5 facings x 64px) from the Copper Shield row of
KohEquipment.png (shield id 4 -> row 12+9+3=24): same pixels/silhouette, golden tones."""
import colorsys
from PIL import Image
A = 'Assets/AzureDreams/Resources/Tower/'
im = Image.open(A + 'KohEquipment.png').convert('RGBA')
row = im.crop((0, 24 * 64, 320, 25 * 64))
px = row.load()
out = Image.new('RGBA', row.size)
op = out.load()
for y in range(row.height):
    for x in range(row.width):
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        h = 0.125 + (h - 0.05) * 0.25             # copper orange -> gold yellow
        s = min(1.0, s * 1.05 + 0.05) if s > 0.15 else s * 0.6   # keep the white highlights pale
        v = min(1.0, v * 1.12 + 0.03)
        nr, ng, nb = colorsys.hsv_to_rgb(h % 1.0, s, v)
        op[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
out.save(A + 'KohGoldShield.png')
print('ok', out.size)
