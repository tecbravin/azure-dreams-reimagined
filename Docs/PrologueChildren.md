# Young Nico and Young Koh

The prologue children now use field sprites assembled directly from the authenticated NTSC-U disc. `Tools/extract_prologue_children.py --install` reads the executable descriptor table, reconstructs resource 06 and resource 03 VRAM writes, and decodes the children's native TOWN.BIN command chains, CLUTs, texture coordinates, offsets, timing and loop controls.

| Character | register_person call file offset | State tables | Unique frames |
|---|---|---|---|
| Young Nico, slot 11 | 0x4EECC | 0x800D6DF8 / 0x800D6E00 | 13 |
| Young Koh, slot 1 | 0x4F134 | 0x800D6E90 / 0x800D6E98 | 8 |

Each bank retains twelve native clips, including the eight-entry timed walking cycle. Repeated side-view direction pointers remain repeated; front/back poses are not invented. Per-frame source commands and package hashes are retained in each JSON. Complete extraction and cycle previews are saved outside Assets at `../extracted_assets/reimagined_pipeline/PrologueChildren`.

`TownCharacterSpriteView` selects the native bank before the old community sheet dimensions and fixed rectangles are examined. It wires `RetailTownResidentSpriteView` into the existing locomotion path. The arcade's distinct child banks remain separate. Prologue scaling measures opaque body height so atlas padding does not make a child smaller. Both art modes receive the corrected extraction through the existing AssetMode loader.

Validation: compilation passed without errors. An isolated Unity preview instantiated both real prefabs and checked native selection, all 21 nonempty frames and rectangle bounds, original walk poses in four direction selections, absence of opaque magenta, one renderer per character, visible-height scaling, and a rendered image. No save progress was changed. New textures were configured through Unity's TextureImporter API (native size, point filtering, uncompressed RGBA, transparency, no mipmaps).
