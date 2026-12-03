"""Theater navigation (Interior_0b_theater/heights.bytes) rebuilt from the captured mesh.

The old grid ignored the theater's walls (it was offset from the mesh), so Koh walked through them and
into the backstage. Cell (x, z) of the mesh -> lattice point (x, z) (half-cell approximation).
Walkable: floor cells up to 0.6 high, plus the door from the foyer to the audience. Blocked: walls, the stage (y 1.0), the seat tiers, the backstage
(z <= 15) and the side corridors that lead to it (x <= 9, x >= 35).
Usage: python Tools/build_theater_heights.py [--write]   (from the Unity project root)
"""
import json, math, struct, sys
root = 'Assets/AzureDreams/Resources/Town/Interiors/Interior_0b_theater'
g = json.load(open(f'{root}/geometry.json')); V = g['vertices']
top = {}
for s in g['surfaces']:
    t = s['triangles']
    for i in range(0, len(t), 3):
        tri = [V[j] for j in t[i:i + 3]]
        x0 = min(v['x'] for v in tri); x1 = max(v['x'] for v in tri)
        z0 = min(v['z'] for v in tri); z1 = max(v['z'] for v in tri)
        y = max(v['y'] for v in tri)
        for z in range(math.floor(z0), max(math.floor(z0) + 1, math.ceil(z1))):
            for x in range(math.floor(x0), max(math.floor(x0) + 1, math.ceil(x1))):
                top[(x, z)] = max(top.get((x, z), -9), y)
W = [-32768] * 16384
for (x, z), y in top.items():
    if not (0 <= x < 128 and 0 <= z < 128) or y > 0.6: continue
    if z <= 15 or x <= 9 or x >= 35: continue  # backstage and its corridors
    if z >= 29 or (x >= 18 and z >= 28): continue  # strip outside the front wall, right of the entrance
    W[z * 128 + x] = int(round(y * 256))
# Door from the foyer to the audience (mesh surface 52: X18..19, Z19.75..21.25, in the foyer wall).
for z in (20, 21):
    for x in (18, 19): W[z * 128 + x] = 0
for z in range(5, 32):
    print('%2d ' % z + ''.join('#' if W[z * 128 + x] == -32768 else str(W[z * 128 + x] // 128) for x in range(4, 40)))
if '--write' in sys.argv:
    open(f'{root}/heights.bytes', 'wb').write(struct.pack('<16384h', *W))
