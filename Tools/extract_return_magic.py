"""Extract the glow texture of the PS1 return magic (Wind Crystal) pentagram.

create_five_point_effect draws animation D_800DF45C inside the line drawing: eight 31x31 windows
(TPAGE 0x1C, CLUT 0x7E02, u=0xC0+4k, v=0x40+4k, two 30-Hz ticks each). All of them fit in the
64x64 block at (0xC0, 0x40), written as raw RGBA rows, top to bottom (no Unity import settings needed).
Source: DUNGEON.BIN shared VRAM uploads (see extract_tower_retail.py).
"""
import importlib.util
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("tower", PROJECT / "Tools/extract_tower_retail.py")
tower = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tower)

vram = tower.Vram()
for descriptor in tower.SHARED:
    vram.load(tower.read_desc(descriptor))
block = vram.page(0x1C, 0x7E02)[0x40:0x80, 0xC0:0x100]
output = PROJECT / "Assets/AzureDreams/Resources/Tower/Retail/ReturnMagicGlow.bytes"
output.write_bytes(block.tobytes())
print(f"{output}: {len(output.read_bytes())} bytes, {int((block[..., 3] > 0).sum())} opaque texels")
