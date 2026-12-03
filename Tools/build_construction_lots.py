"""Extract the constructed lots from the fully developed Monsbaiya capture."""

from collections import defaultdict
import argparse
import math
from pathlib import Path
import shutil
import struct


PROJECT = Path(__file__).resolve().parents[1]
CAPTURE = PROJECT.parent / "extracted_assets/azure_dreams_3d_models/ad_model_town_max"
OUTPUT = PROJECT / "Assets/AzureDreams/Resources/Town/Retail/Construction"

# World-space lot boundaries shared with TowerGameController.Construction.cs.
LOTS = {
    "circuit": (7, 23, 25, 44),
    "casino": (26, 28, 38, 40),
    "theater": (42, 29, 54, 41),
    "temple": (64, 27, 84, 44),
    "gym": (90, 30, 102, 41),
    # "home_1" (Koh's house level 2) is built from the retail tiles by build_koh_house_lots.py;
    # the captures only show levels 1 and 3.
    "home": (48, 44, 63, 58),
    "hospital": (8, 62, 23, 72),
    "fountain": (55, 64, 73, 80),
    "library": (104, 62, 119, 73),
    "arcade": (25, 88, 38, 98),
    "alley": (91, 88, 102, 98),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", nargs="+", choices=sorted(LOTS), help="Rebuild only these lots, preserving the others")
    args = parser.parse_args()
    selected = {k: v for k, v in LOTS.items() if not args.only or k in args.only}
    vertices, uv = [], []
    meshes = {name: defaultdict(list) for name in selected}
    with (CAPTURE / "catalog.obj").open() as obj:
        material = ""
        for line in obj:
            parts = line.split()
            if not parts:
                continue
            kind, *values = parts
            if kind == "v":
                x, y, z = map(float, values)
                vertices.append((64 - 64*x, 64*y, 64 - 64*z))
            elif kind == "vt":
                uv.append(tuple(map(float, values)))
            elif kind == "usemtl":
                material = values[0]
            elif kind == "f":
                refs = [tuple(int(i) - 1 for i in ref.split("/")[:2]) for ref in values]
                points = [vertices[i] for i, _ in refs]
                x = sum(p[0] for p in points) / len(points)
                z = sum(p[2] for p in points) / len(points)
                for name, (x0, z0, x1, z1) in selected.items():
                    # The fountain's outer planter walls lie exactly on x1/z1.
                    # Keep these vertical boundary faces; the half-open crop
                    # otherwise retains their rims but leaves holes underneath.
                    fountain_edge = name == "fountain" and max(p[1] for p in points) - min(p[1] for p in points) > 0.01 and all(
                        x0 - 0.0001 <= p[0] <= x1 + 0.0001 and z0 - 0.0001 <= p[2] <= z1 + 0.0001 for p in points
                    )
                    if (x0 <= x < x1 and z0 <= z < z1) or fountain_edge:
                        # No intermediate town capture was supplied. The
                        # developed capture has a main house and a later side
                        # wing. Keep its main house for rank 1, and remove
                        # the raised wing while preserving its ground.
                        meshes[name][material].extend((*vertices[i], *uv[j]) for i, j in refs)
                        break

    textures = OUTPUT / "Textures"
    textures.mkdir(parents=True, exist_ok=True)
    for name, sections in meshes.items():
        if not sections:
            raise ValueError(f"No captured faces for {name}")
        with (OUTPUT / f"{name}.bytes").open("wb") as out:
            out.write(struct.pack("<i", len(sections)))
            for material, points in sorted(sections.items()):
                label = material.encode("ascii")
                if len(label) > 127 or len(points) % 3:
                    raise ValueError(f"Invalid geometry section {material}")
                out.write(bytes((len(label),)))
                out.write(label)
                out.write(struct.pack("<i", len(points)))
                for point in points:
                    if not all(map(math.isfinite, point)):
                        raise ValueError(f"Invalid vertex {point}")
                    out.write(struct.pack("<5f", *point))
                texture = textures / f"{material}.png"
                if not texture.exists():
                    shutil.copyfile(CAPTURE / "textures" / texture.name, texture)
            heights = walkable_samples(LOTS[name], sections)
            out.write(struct.pack("<i", len(heights)))
            for (x, z), height in sorted(heights.items()):
                out.write(struct.pack("<BBh", x, z, round(height * 256)))
        print(name, sum(len(points) // 3 for points in sections.values()), "triangles")


def walkable_samples(bounds, sections):
    x0, z0, x1, z1 = bounds
    heights = {}
    for vertices in sections.values():
        for i in range(0, len(vertices), 3):
            a, b, c = vertices[i:i + 3]
            if max(a[1], b[1], c[1]) > 0.65:
                continue
            bx, bz = b[0] - a[0], b[2] - a[2]
            cx, cz = c[0] - a[0], c[2] - a[2]
            area = bx * cz - bz * cx
            if abs(area) < 1e-6:
                continue
            xs = (a[0], b[0], c[0])
            zs = (a[2], b[2], c[2])
            for z in range(max(z0, math.ceil(min(zs))), min(z1 - 1, math.floor(max(zs))) + 1):
                for x in range(max(x0, math.ceil(min(xs))), min(x1 - 1, math.floor(max(xs))) + 1):
                    dx, dz = x - a[0], z - a[2]
                    w_b = (dx * cz - dz * cx) / area
                    w_c = (bx * dz - bz * dx) / area
                    if min(w_b, w_c, 1 - w_b - w_c) < -1e-5:
                        continue
                    height = a[1] + w_b * (b[1] - a[1]) + w_c * (c[1] - a[1])
                    if height > heights.get((x, z), -128):
                        heights[x, z] = height
    return heights


if __name__ == "__main__":
    main()
