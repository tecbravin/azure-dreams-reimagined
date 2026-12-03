"""Reuse the original first-house bed quilt, excluding its pillow pixels."""
from pathlib import Path
from PIL import Image

project = Path(__file__).resolve().parents[1]
source = project / 'Assets/AzureDreams/Textures/Town/CapturedScenes/ad_model_building_01_koh_house_1/textures/page_22_clut_29056.png'
target = project / 'Assets/AzureDreams/Resources/Town/Prologue/BirthBlanket.png'
target.parent.mkdir(parents=True, exist_ok=True)
# Native bed surface 21 maps u=0..64, v=64..96 (top-origin page).
# The first twenty texels are the pillow; only the quilt covers Wreath.
with Image.open(source) as page:
    assert page.size == (256, 256)
    page.crop((20, 64, 64, 96)).save(target)
print(target)
