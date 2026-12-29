"""Pack the tower sheets, then bake the Redesigned materials with PowerShell 7.7 on Windows.

The sheets were whole PS1 texture pages, one 256x256 cell per page+CLUT: 16 MB each in memory, of which the floor
faces read about 1 MB. The grid sheets stay outside the project (GRID); every art tool that edits a sheet works on
the grid. Order: --unpack, run the art tool, --adopt, --install.

  python Tools/pack_tower_tiles.py --install   grid sheets -> packed sheets + Resources/Tower/Retail/tile_pack.txt
  python Tools/pack_tower_tiles.py --adopt     store the 1024/2048 grid sheets now in the project as the new grid
  python Tools/pack_tower_tiles.py --unpack    put the grid sheets back (the game also accepts them, just heavier)

RECTS lists the texel rectangles (independent of the style) read by geometry_29/2a/2b. It comes from RetailFacesOf
(Validation/Perf29/TileDump.cs); a new geometry or page table needs a new list: --rects <dump>.
"""
import sys, shutil, subprocess
from pathlib import Path
import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
GRID = PROJECT.parent / "extracted_assets/tower_tiles_grid"
FOLDERS = {"Classic": PROJECT / "Assets/AzureDreams/Resources/Tower/Retail",
           "Reimagined": PROJECT / "Assets/AzureDreams/Resources/Reimagined/Tower/Retail"}
RECTS = PROJECT / "Tools/tower_tile_rects.txt"
TABLE = FOLDERS["Classic"] / "tile_pack.txt"
WIDTH, MARGIN = 256, 2  # native texels; the margin repeats the original neighbours


def write_rects(dump):
    sets, name, scale = {}, None, 1
    for line in open(dump, encoding="utf-8"):
        p = line.split()
        if p[0] == "S":
            name, scale = p[2], int(p[3]) // 1024
            assert int(p[3]) in (1024, 2048), "the dump must come from the grid sheets"
        elif p[3] == "0":  # animated water faces use their own strip
            x0, y0, x1, y1 = (int(float(v) // scale) for v in p[-4:])
            sets.setdefault(name, set()).add((x0, y0, x1, y1))
    with open(RECTS, "w", encoding="utf-8", newline="\n") as out:
        for name in sorted(sets):
            out.write(name + " " + " ".join(",".join(map(str, r)) for r in sorted(sets[name])) + "\n")


def clusters(rects):
    """Boxes around overlapping rectangles, never across two 256x256 cells."""
    boxes = [list(r) for r in sorted(rects)]
    merged = True
    while merged:
        merged, out = False, []
        for b in boxes:
            for o in out:
                if b[0] <= o[2] and o[0] <= b[2] and b[1] <= o[3] and o[1] <= b[3]:
                    o[:] = [min(o[0], b[0]), min(o[1], b[1]), max(o[2], b[2]), max(o[3], b[3])]
                    merged = True
                    break
            else:
                out.append(b)
        boxes = out
    for b in boxes:
        assert b[0] // 256 == b[2] // 256 and b[1] // 256 == b[3] // 256, b
    return boxes


def layout(boxes):
    """Shelves, tallest first. Returns [(x0, y0, x1, y1, packedX, packedY)], height."""
    x = y = shelf = 0
    placed = []
    for x0, y0, x1, y1 in sorted(boxes, key=lambda b: (b[1] - b[3], b[0] - b[2], b)):
        w, h = x1 - x0 + 1 + MARGIN * 2, y1 - y0 + 1 + MARGIN * 2
        if x + w > WIDTH:
            x, y, shelf = 0, y + shelf, 0
        placed.append((x0, y0, x1, y1, x + MARGIN, y + MARGIN))
        x, shelf = x + w, max(shelf, h)
    return placed, (y + shelf + 3) // 4 * 4


def install():
    if not shutil.which("pwsh"):
        raise RuntimeError("TowerHD/Bake.ps1 requires PowerShell 7.7 on Windows")
    lines, before, after = [], 0, 0
    for line in open(RECTS, encoding="utf-8"):
        name, *items = line.split()
        placed, height = layout(clusters([tuple(map(int, i.split(","))) for i in items]))
        lines.append(f"{name} {WIDTH} {height} " + " ".join(",".join(map(str, p)) for p in placed))
        for style, folder in FOLDERS.items():
            grid = np.array(Image.open(GRID / style / (name + ".png")).convert("RGBA"))
            s = grid.shape[1] // 1024
            assert grid.shape[1] == 1024 * s and grid.shape[0] % (256 * s) == 0, (name, grid.shape)
            sheet = np.zeros((height * s, WIDTH * s, 4), np.uint8)
            for x0, y0, x1, y1, px, py in placed:
                rows = np.clip(np.arange((y0 - MARGIN) * s, (y1 + 1 + MARGIN) * s), 0, grid.shape[0] - 1)
                cols = np.clip(np.arange((x0 - MARGIN) * s, (x1 + 1 + MARGIN) * s), 0, grid.shape[1] - 1)
                top, left = (py - MARGIN) * s, (px - MARGIN) * s
                sheet[top:top + len(rows), left:left + len(cols)] = grid[rows][:, cols]
            Image.fromarray(sheet, "RGBA").save(folder / (name + ".png"), optimize=True)
            before, after = before + grid.nbytes, after + sheet.nbytes
    TABLE.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    subprocess.run(["pwsh", "-NoProfile", "-File", str(PROJECT / "Tools/TowerHD/Bake.ps1"),
                    str(FOLDERS["Reimagined"]), str(FOLDERS["Reimagined"])], check=True)
    print(f"{len(lines)} sets packed, HD materials baked")


def copy(adopt):
    for style, folder in FOLDERS.items():
        for path in sorted((folder if adopt else GRID / style).glob("tiles_*.png")):
            if adopt and Image.open(path).width != (1024 if style == "Classic" else 2048):
                continue
            shutil.copyfile(path, (GRID / style if adopt else folder) / path.name)
            if adopt:
                print("grid updated:", style, path.name)


if __name__ == "__main__":
    if "--rects" in sys.argv: write_rects(sys.argv[sys.argv.index("--rects") + 1])
    elif "--install" in sys.argv: install()
    elif "--adopt" in sys.argv: copy(True)
    elif "--unpack" in sys.argv: copy(False)
    else: print(__doc__)
