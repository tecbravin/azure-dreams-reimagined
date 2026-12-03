"""Extract original tree/shrub placements without reading Unity generated folders."""
from collections import defaultdict
from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
source = root / 'Assets/AzureDreams/Models/Town/CapturedScenes/ad_model_town_min/Monsbaiya.obj'
vertices, leaves, trunks = [], [], defaultdict(list)
material = ''
for line in source.open():
    p = line.split()
    if not p:
        continue
    if p[0] == 'v':
        x, y, z = map(float, p[1:4])
        vertices.append(tuple(round(c * 256) / 256 for c in (64 - 64*x, 64*y, 64 - 64*z)))
    elif p[0] == 'usemtl':
        material = p[1]
    elif p[0] == 'f' and material in ('page_12_clut_32388', 'page_12_clut_32389'):
        face = [vertices[int(v.split('/')[0])-1] for v in p[1:]]
        xs, ys, zs = zip(*face)
        center = (round((min(xs)+max(xs))/2), round((min(zs)+max(zs))/2))
        if material.endswith('32389'):
            trunks[center].extend(face)
        else:
            leaves.append(face)

# The native canopy is four quarter-tiles per tier. Its narrow top tiers
# identify exact integer object centers; wider tiers attach to the nearest one.
centers = set(trunks)
for face in leaves:
    xs, _, zs = zip(*face)
    if max(xs)-min(xs) <= .51 and max(zs)-min(zs) <= .51:
        centers.add((round((min(xs)+max(xs))/2), round((min(zs)+max(zs))/2)))
groups = defaultdict(list)
for face in leaves:
    xs, _, zs = zip(*face)
    cx, cz = (min(xs)+max(xs))/2, (min(zs)+max(zs))/2
    center = min(centers, key=lambda c: (c[0]-cx)**2 + (c[1]-cz)**2)
    assert (center[0]-cx)**2 + (center[1]-cz)**2 <= 1.2, (center, face)
    groups[center].extend(face)

plants = []
for (x, z), points in sorted(groups.items()):
    xx, yy, zz = zip(*(points + trunks.get((x,z), [])))
    tree = (x,z) in trunks
    height = max(yy)
    plants.append(dict(x=x, z=z, height=height,
        radius=max(max(xx)-min(xx),max(zz)-min(zz))/2,
        kind=0 if tree else (2 if height > 1 else 1)))
assert len(trunks) == 26, len(trunks)
output = root/'Assets/AzureDreams/Resources/Reimagined/Town/Vegetation/placements.json'
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps(dict(plants=plants),indent=2)+'\n',encoding='utf-8')
print('Vegetation placements:',len(plants),'trees:',sum(p['kind']==0 for p in plants),
      'bushes:',sum(p['kind']==1 for p in plants),'tiered:',sum(p['kind']==2 for p in plants))
