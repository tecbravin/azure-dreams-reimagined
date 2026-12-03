"""Builds Resources/Tower/KohDemonHunterShield.png (5 facings x 64px) from the Scorch Shield row of
KohEquipment.png (shield id 8 -> row 12+9+7=28): same pixels/silhouette, blue instead of red."""
import colorsys
from PIL import Image
A = 'Assets/AzureDreams/Resources/Tower/'
im = Image.open(A + 'KohEquipment.png').convert('RGBA')
row = im.crop((0, 28 * 64, 320, 29 * 64))
px = row.load()
out = Image.new('RGBA', row.size)
op = out.load()
for y in range(row.height):
    for x in range(row.width):
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        if s > 0.12:
            # red/orange/yellow flames -> blue/cyan: reflect the hue around 0.08 onto the 0.58..0.50 range
            h = (0.60 - min(h if h < 0.5 else h - 1.0, 0.5) * 0.9) % 1.0
        nr, ng, nb = colorsys.hsv_to_rgb(h, s, v)
        op[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
out.save(A + 'KohDemonHunterShield.png')
print('ok', out.size)
