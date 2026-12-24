"""Retratos 2D dos monstros de Tao's Adventure (DS), do pacote ParaData/PackOne.pak.

Cada monstro tem quatro tamanhos (19, 32, 44 e 75 px) em 8 bits com paleta RGB555 propria; os de 44 tem tres paletas.
Grava em ../extracted_assets/taos_adventure/portraits: <tamanho>/NNN.png e folhas all_<tamanho>.png com os numeros.
NNN e o numero do monstro, igual ao da pasta de modelos (10 Bowder, 57 Howhoot).
"""
import math
import re
import struct

import numpy as np
from PIL import Image, ImageDraw

import extract_taos_monsters as rom
import taos_pak

OUT = rom.WORKSPACE / "extracted_assets/taos_adventure/portraits"


def load():
    files = rom.rom_files(rom.ROM.read_bytes())
    pak = files["ParaData/PackOne.pak"]
    names = {n: int(i) for n, i in re.findall(r"#define\s+PACK_(\w+)\s+(\d+)\s", files["ParaData/PackOne.h"].decode("latin1"))}

    def entry(name):
        offset, size = struct.unpack_from("<II", pak, 20 + 8 * names[name])
        raw = pak[offset:offset + size]
        return taos_pak.unpack(raw)

    return names, entry


def palette(raw):
    c = np.frombuffer(raw[:512], "<u2").astype(int)
    rgb = np.stack([c & 31, c >> 5 & 31, c >> 10 & 31], -1)
    return (rgb * 255 / 31 + .5).astype(np.uint8)


def picture(data, colors, width):
    """Os de 44 e 75 sao sprites de 32x32 do DS (ladrilhos de 8x8), lado a lado; o desenho ocupa so o canto."""
    index = np.frombuffer(data, np.uint8)
    if width > 32:
        n = math.isqrt(len(data)) // 32
        index = index.reshape(n, n, 4, 4, 8, 8).transpose(0, 2, 4, 1, 3, 5).reshape(n * 32, n * 32)[:width, :width]
    else:
        index = index.reshape(-1, width)
    return Image.fromarray(np.dstack([colors[index], np.where(index == 0, 0, 255).astype(np.uint8)]), "RGBA")


def main():
    names, entry = load()
    numbers = sorted({int(n[4:7]) for n in names if re.match(r"MON_\d{3}_19_DATA", n)})
    for size in ("19", "32", "44", "44_B", "44_C", "75"):
        (OUT / size).mkdir(parents=True, exist_ok=True)
        images = {}
        for k in numbers:
            data = entry(f"MON_{k:03}_{size[:2]}_DATA")
            images[k] = picture(data, palette(entry(f"MON_{k:03}_{size}_PALE")), int(size[:2]))
            images[k].save(OUT / size / f"{k:03}.png")
        cell = max(max(i.size) for i in images.values()) + 4
        zoom = max(1, 100 // cell)
        step = cell * zoom + 12
        sheet = Image.new("RGB", (10 * step, -(-len(images) // 10) * step), (80, 84, 96))
        draw = ImageDraw.Draw(sheet)
        for i, (k, image) in enumerate(images.items()):
            x, y = i % 10 * step, i // 10 * step
            big = image.resize((image.width * zoom, image.height * zoom), Image.NEAREST)
            sheet.paste(big, (x + 2, y + 12), big)
            draw.text((x + 2, y), f"{k:03}", fill=(255, 255, 160))
        sheet.save(OUT / f"all_{size}.png")
        print(size, len(images), sorted({i.size for i in images.values()}), sheet.size)


if __name__ == "__main__":
    main()
