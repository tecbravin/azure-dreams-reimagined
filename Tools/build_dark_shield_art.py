"""Builds Resources/Tower/KohDarkShield.png (5 facings x 64px) from the Diamond Shield row of
KohEquipment.png (shield id 7 -> row 12+9+6=27): same pixels/silhouette, darker violet-black tones."""
import colorsys
from PIL import Image
A = 'Assets/AzureDreams/Resources/Tower/'
im = Image.open(A + 'KohEquipment.png').convert('RGBA')
row = im.crop((0, 27 * 64, 320, 28 * 64))
px = row.load()
out = Image.new('RGBA', row.size)
op = out.load()
for y in range(row.height):
    for x in range(row.width):
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        h = (0.74 + (h - 0.60) * 0.35) % 1.0   # blue -> deep violet
        s = min(1.0, s * 0.85 + 0.08)
        v = v * 0.42 + (0.04 if v > 0.04 else 0)  # darker, keeps the facets/sparkles readable
        nr, ng, nb = colorsys.hsv_to_rgb(h, s, v)
        op[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
out.save(A + 'KohDarkShield.png')
print('ok', out.size)
