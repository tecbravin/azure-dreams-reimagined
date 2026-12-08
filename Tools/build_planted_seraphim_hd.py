"""HD planted Seraphim sword for floor 40 (Redesigned): the horizontal Seraphim pose of the HD weapon
sheet (Reimagined/Tower/KohWeaponsHD/Sword11.png, cell 2, blade to the left) turned blade-down, matching
the retail planted sword of Beldo's bank (pose 647, 11x21 px, blade down)."""
from pathlib import Path
from PIL import Image
ROOT = Path(__file__).resolve().parents[1]
sheet = Image.open(ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohWeaponsHD/Sword11.png').convert('RGBA')
cell = sheet.crop((512, 0, 768, 256))
cell = cell.crop(cell.getchannel('A').getbbox()).rotate(90, expand=True, resample=Image.Resampling.BICUBIC)
cell = cell.crop(cell.getchannel('A').getbbox())
out = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower/Retail/Beldo/SwordPlanted.png'
out.parent.mkdir(parents=True, exist_ok=True)
pad = Image.new('RGBA', (cell.width + 4, cell.height + 4)); pad.alpha_composite(cell, (2, 2)); pad.save(out)
print(out, pad.size)
