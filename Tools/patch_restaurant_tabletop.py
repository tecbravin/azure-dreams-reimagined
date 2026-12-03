"""Restaurant table tops: replace the HD wallpaper-with-paintings cell (page_149_clut_28800, uv .127-.248 x .252-.373) by plain wood
taken from the cabinet door panel (page_149_clut_28672). Writes the edited PNG to Validation/RestaurantTableTop/edited.png."""
from pathlib import Path
from PIL import Image
P = Path(__file__).resolve().parents[1]
H = P / "Validation/HdMove/Originals/Town/InteriorObjects/Interior_0e_restaurant"
im = Image.open(H / "page_149_clut_28800.png").convert("RGBA")
w = Image.open(H / "page_149_clut_28672.png").convert("RGBA").crop((148, 198, 180, 234))
W = Image.new("RGBA", (w.width * 2, w.height * 2))
W.paste(w, (0, 0)); W.paste(w.transpose(Image.FLIP_LEFT_RIGHT), (w.width, 0))
W.paste(w.transpose(Image.FLIP_TOP_BOTTOM), (0, w.height)); W.paste(w.transpose(Image.ROTATE_180), (w.width, w.height))
T = Image.new("RGBA", (124, 124))
for y in range(0, 124, W.height):
    for x in range(0, 124, W.width): T.paste(W, (x, y))
im.paste(T, (130, 642))
out = P / "Validation/RestaurantTableTop/edited.png"; out.parent.mkdir(parents=True, exist_ok=True); im.save(out)
