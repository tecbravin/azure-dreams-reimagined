"""Folha dos monstros de Tao's Adventure com numero e nome ao lado de cada imagem.

  python Tools/build_taos_name_sheet.py   grava ../extracted_assets/taos_adventure/preview/nomes.png
"""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

os.environ["CELL"] = "170"
sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_glb_sheet as G
from PIL import Image, ImageDraw, ImageFont

TAO = Path(__file__).resolve().parents[2] / "extracted_assets/taos_adventure"
COLS, WIDTH, HEIGHT = 5, 430, 178
IN_GAME = {"Bloody", "Gecola", "Bowder", "Heelan", "Capran", "Louie", "Madillon", "Gundagal", "Croakkel", "Missure", "Gonphanto", "King Madillon", "Howhoot", "Demoroid", "Leostar"}


def picture(path):
    return G.render(path, "000", 0.0)


def main():
    rows = json.loads((TAO / "monsters.json").read_text(encoding="utf-8"))
    with ProcessPoolExecutor(8) as pool:
        images = list(pool.map(picture, [str(TAO / "monsters" / r["folder"] / r["glb"]) for r in rows]))
    sheet = Image.new("RGB", (COLS * WIDTH, -(-len(rows) // COLS) * HEIGHT), (44, 48, 58))
    draw = ImageDraw.Draw(sheet)
    fonts = "C:/Windows/Fonts/segoeui"
    big, small = ImageFont.truetype(fonts + "b.ttf", 26), ImageFont.truetype(fonts + ".ttf", 20)
    for i, (row, image) in enumerate(zip(rows, images)):
        x, y = i % COLS * WIDTH + 4, i // COLS * HEIGHT + 4
        sheet.paste(image, (x, y))
        lines, line = [], ""
        for word in row["name"].split():
            if line and draw.textlength(f"{line} {word}", big) > WIDTH - 190:
                lines.append(line)
                line = word
            else:
                line = f"{line} {word}".strip()
        lines.append(line)
        top = y + 85 - 17 * len(lines) - 14
        draw.text((x + 180, top), f"nº {row['folder'][:2]}", (255, 210, 90), small)
        for k, text in enumerate(lines):
            draw.text((x + 180, top + 24 + 32 * k), text, (255, 255, 255), big)
        if row["name"] in IN_GAME:
            draw.text((x + 180, top + 28 + 32 * len(lines)), "já está no jogo", (130, 230, 140), small)
    sheet.save(TAO / "preview/nomes.png")
    print(sheet.size, len(rows))


if __name__ == "__main__":
    main()
