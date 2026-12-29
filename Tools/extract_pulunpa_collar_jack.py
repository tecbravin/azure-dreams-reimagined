"""Extrai o salto do roubo de colar do Pulunpa (grupos 95 a 99 do banco 21, tabela 0x80176348).

  python Tools/extract_pulunpa_collar_jack.py

Partes do salto (cauda, rosto de olhos abertos) sao comprimidas e enviadas a VRAM na hora, como no Killer: usa o mesmo
decodificador (extract_killer_shared_effect.py). Grava Resources/Monsters/NativeEffects/PulunpaCollarJack.png: 7 colunas
(quadros unicos na ordem do clipe) x 5 vistas (frente, 3/4 frente, lado, 3/4 costas, costas), celula 128, indexado
(vermelho = indice da paleta). Em cada linha o quadro 0 fica centrado em x 64 com os pes em y 104, como as outras acoes.
Tambem grava a guia colorida e ampliada para a arte HD em ArtExperiments/PulunpaHD/CollarJack.
"""
from pathlib import Path

from PIL import Image

import extract_killer_shared_effect as native

PROJECT = Path(__file__).resolve().parents[1]
CELL, FEET, GROUPS = native.CELL, 104, range(95, 100)
OUT = PROJECT / "Assets/AzureDreams/Resources/Monsters/NativeEffects/PulunpaCollarJack.png"
GUIDE = PROJECT / "ArtExperiments/PulunpaHD/CollarJack"


def main():
    dungeon = (PROJECT.parent / "DUNGEON/DUNGEON.BIN").read_bytes()
    native.BANK = (0x56D6 - 12310 + (21 - 1) * 43) * 2048
    header, chains, indices, palette, animations = native.read_monster_bank(dungeon)

    def draw(pointer, origin):
        rgba, indexed, _ = native.render_frame(chains[pointer], pointer, header[3], dungeon, indices, palette, origin)
        return [Image.frombytes("RGBA", (CELL, CELL), bytes(x)) for x in (rgba, indexed)]

    atlas, guide = (Image.new("RGBA", (7 * CELL, 5 * CELL)) for _ in range(2))
    clips = set()
    for row, group in enumerate(GROUPS):
        poses = [e for e in animations[group] if e["kind"] == 2]
        order = list(dict.fromkeys(e["pointer"] for e in poses))
        assert len(order) == 7
        clips.add(tuple((order.index(e["pointer"]), e["ticks"]) for e in poses))
        left, _, right, bottom = draw(order[0], (64, 96))[0].getbbox()
        origin = (64 + 64 - (left + right) // 2, 96 + FEET - bottom)
        for column, pointer in enumerate(order):
            coloured, indexed = draw(pointer, origin)
            guide.paste(coloured, (column * CELL, row * CELL))
            atlas.paste(indexed, (column * CELL, row * CELL))
    assert len(clips) == 1, clips
    atlas.save(OUT, optimize=True)
    print("clip (quadro, ticks a 60 Hz):", clips.pop())
    print("cores (linha 1 da CLUT):", ", ".join("0x%02X%02X%02X" % native.palette_rgba(w)[:3] for w in palette[16:32]))

    GUIDE.mkdir(parents=True, exist_ok=True)
    guide.resize((guide.width * 4, guide.height * 4), Image.Resampling.NEAREST).save(GUIDE / "guide_x4.png", optimize=True)
    preview = Image.new("RGBA", guide.size, (96, 96, 112, 255))
    preview.alpha_composite(guide)
    preview.resize((guide.width * 2, guide.height * 2), Image.Resampling.NEAREST).save(GUIDE / "guide_preview.png", optimize=True)


if __name__ == "__main__":
    main()
