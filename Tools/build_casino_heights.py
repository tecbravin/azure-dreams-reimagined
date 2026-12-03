"""Casino navigation (heights.bytes of both casino interiors) rebuilt from the captured meshes.

The old grids were open everywhere (walls, slot machines and the counter could be walked through).
Cell (x, z) of the mesh -> lattice point (x, z) (half-cell approximation, as build_theater_heights.py).
Walkable: floor up to 0.45 high inside the room (the slot switch plate is 0.25, the step in front of the
machines 0.38). Blocked: walls, slot machines, counters, everything outside the room.
Casino 2 also blocks the three bet boxes (x6/x3/x2, RoulettePadPosition: X 17.5/19.5/21.5, Z 13.5);
the wheel, the ramp and the diving board are game objects with their own collision.
Usage: python Tools/build_casino_heights.py [--write]   (from the Unity project root)
"""
import json, math, struct, sys

ROOMS = {
    # room: (x range, z range of the room interior)
    'Interior_2b_casino_1': ((9, 20), (10, 19)),
    'Interior_06_casino_2': ((9, 22), (10, 19)),
}
PASSAGES = {'Interior_06_casino_2': [(23, 15), (23, 16), (23, 17)], 'Interior_2b_casino_1': [(9, 15), (9, 16)]}
PADS = [(17, 13), (18, 13), (19, 13), (20, 13), (21, 13), (22, 13)]

for room, ((x0, x1), (z0, z1)) in ROOMS.items():
    root = f'Assets/AzureDreams/Resources/Town/Interiors/{room}'
    g = json.load(open(f'{root}/geometry.json')); V = g['vertices']
    top = {}
    for s in g['surfaces']:
        t = s['triangles']
        for i in range(0, len(t), 3):
            tri = [V[j] for j in t[i:i + 3]]
            ax = min(v['x'] for v in tri); bx = max(v['x'] for v in tri)
            az = min(v['z'] for v in tri); bz = max(v['z'] for v in tri)
            y = max(v['y'] for v in tri)
            for z in range(math.floor(az), max(math.floor(az) + 1, math.ceil(bz))):
                for x in range(math.floor(ax), max(math.floor(ax) + 1, math.ceil(bx))):
                    top[(x, z)] = max(top.get((x, z), -9), y)
    W = [-32768] * 16384
    for z in range(z0, z1 + 1):
        for x in range(x0, x1 + 1):
            y = top.get((x, z))
            if y is None or y > 0.45: continue
            W[z * 128 + x] = max(0, int(round(y * 256)))
    if room == 'Interior_06_casino_2':
        for x, z in PADS: W[z * 128 + x] = -32768
    # Passages between the rooms sit in the wall (RoulettePassage 23.5,16 / SlotPassage 9.5,15.5):
    # keep their cells walkable so Koh can reach the trigger.
    for x, z in PASSAGES[room]: W[z * 128 + x] = 0
    print('==', room)
    for z in range(z0 - 1, z1 + 2):
        print('%2d ' % z + ''.join('#' if W[z * 128 + x] == -32768 else '.' for x in range(x0 - 1, x1 + 2)))
    if '--write' in sys.argv:
        open(f'{root}/heights.bytes', 'wb').write(struct.pack('<16384h', *W))
