"""Order streamed town art by its actual use in captured interiors."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Assets/AzureDreams/Resources/Reimagined"
EXPERIMENTS = ROOT / "ArtExperiments"


def read_catalog(path):
    return json.loads((EXPERIMENTS / path).read_bytes())


def surface_priorities():
    ranks = {}
    rooms = read_catalog("InteriorSurfacesHD/interior-floor-wall-uv-catalog.json")["rooms"]
    for room in rooms:
        for face in room["faceGroups"]:
            if face["page"] in (10, 13):  # paving outside the interior
                continue
            bounds = face["bounds"]
            dx = bounds["xMax"] - bounds["xMin"]
            dy = bounds["yMax"] - bounds["yMin"]
            dz = bounds["zMax"] - bounds["zMin"]
            path = f"Town/InteriorObjects/{room['room']}/{Path(face['texturePath']).stem}"
            if face["kind"] == "vertical" and dy >= 1.8 and max(dx, dz) >= .8:
                ranks[path] = 1
            elif face["kind"] == "horizontal" and dx * dz >= .5:
                raised_floor = room["room"] == "Interior_17_fortune_house" and face["plane"] in (2, 4)
                if face["plane"] < .15 or raised_floor:
                    ranks[path] = min(2, ranks.get(path, 2))
    furniture = read_catalog("InteriorObjectsHD/manifest.json")["overlays"]
    for overlay in furniture:
        path = f"Town/InteriorObjects/{overlay['room']}/{Path(overlay['source']).stem}"
        ranks.setdefault(path, 3)
    return ranks


def main():
    ranks = surface_priorities()
    paths = []
    for row in (RESOURCES / "hd_streamed.txt").read_text().splitlines():
        path = row.split("\t")[0]
        if path.startswith("Town/Residents/"):
            # These cutscene-only banks are explicitly released at the end of the prologue.
            if "/Prologue/" in path or path in {"Town/Residents/Retail/gy", "Town/Residents/Retail/gy_kneel"}:
                continue
            rank = 0
        elif path.startswith(("Town/InteriorProps/", "Town/Restaurant/")):
            rank = 4
        elif path.startswith(("Town/InteriorObjects/", "Town/Minigames/")):
            rank = ranks.get(path, 5)
        else:
            continue
        paths.append((rank, path))
    ordered = [path for _, path in sorted(paths)]
    (RESOURCES / "town_interior_prefetch.txt").write_text("\n".join(ordered) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
