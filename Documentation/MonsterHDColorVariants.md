# HD monster colour variants — one sheet, four (or more) colours

Status: tool + shader done and validated on PulunpaHD (Editor GPU render vs Python preview: mean difference 2–3/255).
In game (Reimagined): Pulunpa, Noise and Blume use it (see "Runtime integration").

## Why

The PS1 game draws every monster once and recolours it by swapping its CLUT (palette). For each species,
`Resources/Town/Retail/monster_palettes.json` holds four 64-colour palettes: **enemy**, **fire**, **water**, **wind**.
Only a few *ramps* (runs of palette indices from light to dark) change between them; horns, eyes, claws, outlines in
neutral colours stay. Example, Pulunpa (species 21 = 0x15), ramp A = indices 6–13 and 15:

| variant | light → dark |
|---|---|
| enemy | `#f0f8c8 #e8f888 #d0f858 #98e048 #60b858 #38a048 #307840 #104030 #081818` |
| fire  | `#f8e0f0 #f8d0e0 #f8b0c8 #f898a0 #e87080 #f84850 #c83040 #781840 #301010` |
| water | `#e8e8c0 #e0c0d8 #d0b0e0 #a898f8 #8070f8 #5048f8 #3028e0 #182088 #081028` |
| wind  | `#e0d8a8 #e8d078 #f0c868 #f8c060 #f8a048 #e88030 #e05810 #784028 #201008` |

So an HD monster is painted **once, in the enemy colours**, plus a **mask** saying which pixels belong to which ramp.
At runtime the shader replaces those pixels with the variant's ramp at the same brightness — the HD shading is kept and
the hue follows the original palette exactly. Any extra colour scheme is just one more LUT.

## Files

| file | what |
|---|---|
| `Tools/build_monster_hd_variants.py` | finds the ramps, builds LUTs, the mask and a preview |
| `Assets/AzureDreams/Resources/Shaders/MonsterVariantRecolor.shader` | `AzureDreams/MonsterVariantRecolor` |
| `<sheet>_variantmask.png` | R = ramp A weight, G = ramp B weight, B = 0, A = sprite alpha. Same size/layout as the sheet |
| `<Name>_lut_<variant>.png` | 256×4 RGB. Row 0 (top) = ramp A, row 1 = ramp B, rows 2–3 identity (reserved) |
| `<Name>_variants.json` | species, ramps, file names |
| `ArtExperiments/PulunpaHD/variants/` | the Pulunpa test: masks, LUTs, `Pulunpa_variants_preview.png` (Python), `gpu_*.png` + `gpu_variants_preview.png` (Unity), `full/` for the 8-direction sheet, `Pulunpa_lut_shadow.png` (custom colour example) |

Shader maths (identical in the Python preview): `L = dot(rgb, (0.2126, 0.7152, 0.0722))`;
`rgb = lerp(rgb, LUT[row A](L), mask.r)`, then the same with row B and `mask.g`. The project is in **Gamma** colour
space, so textures are used as stored. LUT import: RGB, no mipmaps, Clamp, Bilinear, no compression.
Mask import: **sRGB off**, no compression, same filter as the sheet.

## Rules for new HD monster art (give these to the artist / image generator)

1. **Paint the enemy (default) colours only.** Never produce separate fire/water/wind sheets.
2. **Find the recolourable parts first**: `python Tools/build_monster_hd_variants.py ramps <species>` prints the ramps;
   the classic atlas `Resources/Monsters/Community/monster_XX.png` (palette index in the red channel) shows which body
   parts use them. Everything painted in those ramps in the classic sprite must use the **same hue family** in HD.
3. **Shade recolourable parts with brightness, not hue.** Light → dark of the same hue (as in the enemy ramp). No
   rim lights, reflections or ambient tints of other hues inside those parts; no gradients into another hue.
   Highlights may go almost white and shadows almost black — the LUT covers the whole luminance range.
4. **Non-recolourable parts must be clearly different**: use colours outside the ramp hue band (e.g. ivory/grey horns,
   red eyes) or nearly neutral (saturation < ~12 %). Never paint a fixed part in the body's hue.
5. **Outlines**: a dark outline tinted with the body hue is recoloured with the body (as in the classic palette, whose
   darkest ramp entry changes too). A neutral black outline stays black. Pick one per species and keep it consistent.
6. **Clean alpha**: transparent background (alpha 0), no halo/haze, no cast shadow, no glow — exactly as the existing
   HD sheet rules (`ArtExperiments/PulunpaHD/PROMPT.md`, `FullSheet-v1/PROMPTS.md`).
7. **Same layout as the sheet JSON** (cells, directions, pivots) — the mask is generated from the finished sheet.
8. If a part's colour sits between ramps or close to a fixed part, deliver a hand-painted mask instead:
   `<sheet>_variantmask.png`, same size, red = ramp A, green = ramp B, black = keep, alpha = sprite alpha.

Prompt add-on for the image generator (append to the species prompt):
> Paint ONLY the default (enemy) colour scheme. The <body parts> must stay in one hue family (<enemy hue>) shaded only
> by lighter/darker values of that hue — no rim light, reflection or tint of any other hue on them. Horns/eyes/claws/
> <fixed parts> must use clearly different colours (<their colours>), never the body hue. Transparent background, no
> glow, no shadow.

## Steps for an agent (Claude or ChatGPT/Codex) — per species

1. Species id: `AzureDreams/AzureDreams.Core/MonsterSpecies.cs` (decimal for the tool; Pulunpa = 21).
2. `python Tools/build_monster_hd_variants.py ramps <id>` — note ramp A/B and the parts using them (classic atlas).
3. Generate/collect the HD sheet following the rules above (enemy colours only).
4. `python Tools/build_monster_hd_variants.py all <id> <sheet.png> <out_dir>` — writes mask, 4 LUTs, preview, json.
   The tool drops ramps the classic sprite never uses (Pulunpa has no ramp B) and gives each pixel to one ramp.
5. Open `<Name>_variants_preview.png`. Accept when: horns/eyes/fixed parts are identical in all four; the body has no
   leftover enemy-green specks; no hue banding. If not, fix the art (rule 3/4) or paint the mask by hand (rule 8) and
   re-run step 4 skipping mask generation.
6. Optional GPU check in the Editor (no Play mode): adapt `scratchpad`-style script — load sheet/mask/LUT with
   `ImageConversion.LoadImage`, `Graphics.Blit(sheet, rt, material)` with `AzureDreams/MonsterVariantRecolor`, read back
   and compare with the preview (expect a mean difference of a few /255).
7. Extra colour schemes: `python Tools/build_monster_hd_variants.py custom <id> <name> <out_dir> "#light" ... "#dark"`.
8. Record the species in `Documentation/HISTORY.md` and update `HANDOFF.md` (agent protocol in `AGENTS.md`).

## Runtime integration

`MonsterTurnSpriteView.Reimagined.cs` shows the HD sheet `Resources/Reimagined/Monsters/HD/<Name>.png/.json` in
Reimagined. Next to it: `<Name>_VariantMask.png` (made by `all` from that same in-game atlas; import: sRGB off, same
mipmaps/filter as the atlas, uncompressed RGBA32) and `<Name>_Lut_enemy|fire|water|wind.png` (no mipmaps, Clamp,
Bilinear, uncompressed). `SetHdPaletteProperties` picks the LUT from `_paletteVariant` and sets `_HdVariantRecolor`,
`_HdVariantMask`, `_HdVariantLut` on the renderer's property block; `ActorSpriteDepth.shader` (URP pass) applies
`AzHdVariantRecolor` (same maths as `MonsterVariantRecolor`). Without the files it falls back to the old hue shift
(`_HdBodyHueShift`). `HdSpeciesName` selects Pulunpa21 and Noise23. Adding a species means extending that lookup and installing its own mask/LUTs. Noise uses two adjacent but separate ramps: purple indices6–11 and gold2–5; the extractor explicitly separates them instead of merging them by adjacency.
Classic never loads any of this.

Manoeva30 uses three anatomical regions from its native CLUT: gold1–8,
eye structures9–13 and tongue/pupil accents14–15. `install_manoeva_hd.py` builds
its customRGB mask and LUTs; maskB selects row2. Both preview and actor shaders
now support this third row. All earlier two-region masks have B=0, with zero
pixel difference in the24Troll GPU regression renders. See
`ManoevaRedesignedSprites.md` for pose provenance and validation.

Troll22 selects `TrollUnarmed`, `TrollSword`, `TrollHammer` or `TrollBow` using
the existing equipment atlas identity. `Tools/install_troll_hd.py` installs
per-equipment masks/LUTs with separate native body8,10,11,7,12 and orange4,5,9
ramps; neutral metal and white stay outside both masks. The generic contiguous
ramp detector is not used for Troll. See `TrollRedesignedSprites.md`.

Kewne2 uses its dedicated `KewneSpriteView.Reimagined.cs`. Its four source
64-entry CLUTs are identical, asserted by `Tools/install_kewne_hd.py`; it therefore
preserves approved colours in all four variants without a mask/LUT. See
`KewneRedesignedSprites.md` for this source-backed exception.

Beldo56 is another source-backed exception: the final-event bank0x904800 is
baked as RGB `BeldoActions` and has no species56 entry in `monster_palettes.json`.
His HD colours therefore remain fixed, with no invented elemental masks/LUTs.
`SpawnActor` initializes his HD presentation explicitly because the palette
application returns early for actors absent from that catalog. See
`BeldoRedesignedSprites.md`.

Blume27 uses green body indices2–8 and coral flower10–15 as separate ramps; the extractor handles this explicitly.


Hikewne1 has four identical native64entry CLUTs,asserted byinstall_hikewne_hd.py. Its HD artwork therefore remains fixedRGB without invented elemental masks/LUTs. SeeHikewneRedesignedSprites.md.

## Paletas adicionais do Pulunpa (2026-12-16)
`Monsters/HD/Pulunpa_Lut_blue` e `Monsters/HD/Pulunpa_Lut_pink` são LUTs HD adicionais,256x4,Clamp/Bilinear/sRGB,sem mips/compressão. Usam a máscara `Pulunpa_VariantMask` existente com `_VariantLut` no shader de preview ou `_HdVariantLut` no ator. Não alteram Enemy/Fire/Water/Wind nem sorteio de monstros. São cores novas solicitadas, não CLUTs originais.

Reproduzir com `Tools/build_monster_hd_variants.py custom 21 blue <out> "#e9f9ff" "#a9dcff" "#57aff2" "#277bce" "#15519c" "#0a2d62" "#06152f"`; pink usa `#fff0f6 #ffc9e3 #f991c5 #e65ba7 #b73280 #771e56 #32102b`. Copiar saída para os nomes `Pulunpa_Lut_blue.png`/`Pulunpa_Lut_pink.png` sem substituir metas existentes e manter importação acima. Preview GPU em `Validation/PulunpaExtraPalettes/Preview.cs`, folhas blue-sheet/pink-sheet inspecionadas.

## Paleta customizada Golem Boss (2026-12-16)
`Resources/Reimagined/Monsters/HD/Golem_Lut_boss.png` adiciona a paleta `boss` a partir de `monsters/44/7` em `../Old Files/Reimagined unused AzureDreams-misc 2026-12-03/Assets/AzureDreams/Sprites/Monsters/Community/customPalettes.json`. A Extra 7 é uma paleta customizada arquivada, não uma CLUT oficial do jogo. A LUT remapeia somente os índices nativos do corpo de bronze `[1,2,3,4,5,6,12]` usando a luminância da rampa `enemy`; as linhas restantes são identidade. Reutiliza `Golem_VariantMask` e não altera atlas, máscara nem LUTs elementais.

Regenerar com `python Tools/build_golem_boss_palette.py` (Python stdlib; aceita `--source`). O meta recebe GUID determinístico e conserva a configuração de importação da LUT existente. O Golem chefe do 20º andar da segunda torre seleciona `MonsterTurnSpriteView.SetHdVariant("boss")` no Redesigned. PNG verificado como 256x4 RGB e repetição do gerador é determinística; Unity Editor não estava conectado na sessão de criação, então a importação e prévia GPU dessa paleta ainda precisam de conferência.


## Paleta Extra 9 do Garuda (2026-12-16)
`Resources/Reimagined/Monsters/HD/Garuda_Lut_extra9.png` aplica `monsters/41/9` do `customPalettes.json` arquivado. É uma paleta extra customizada, não uma CLUT oficial. O gerador `Tools/build_garuda_extra9_palette.py` usa a máscara HD existente e seus três grupos de índices: corpo plum `[2,3,4,5,6,7]`, asas/bico `[12,13,14]` e ponta da cauda `[8,9,10,11]`. Cada grupo ocupa uma linha RGB da LUT 256x4; a quarta linha fica como identidade. A meta copia a importação da LUT enemy do Garuda e usa GUID determinístico. Nenhuma arte, máscara, paleta elemental ou encontro foi alterado.

Reproduzir com `python Tools/build_garuda_extra9_palette.py` (stdlib; `--source` opcional). `Validation/GarudaExtra9Palette/source.json` guarda a origem e SHA-256. Cabeçalho/dimensões 256x4 RGB e hash reprodutível conferidos. A importação AssetDatabase e preview GPU aguardam Editor disponível; a LUT ainda não é selecionada automaticamente por nenhum encontro.

## Paleta azul Oleem do Mandara (2026-12-16)
`Resources/Reimagined/Monsters/HD/Mandara_Lut_oleem_blue.png` é uma variante visual opcional criada para o pedido de uma versão azul do Mandara. Reutiliza as três regiões da máscara existente (corpo vermelho 10–14, acabamento dourado 2–8, acessórios azuis 18–24) e remapeia cada rampa para tons próprios de azul claro a azul profundo. A quarta linha é identidade. Não modifica arte, máscara, CLUT original nem variantes enemy/fire/water/wind e não é atribuída automaticamente; pode ser selecionada pela apresentação HD com `SetHdVariant("oleem_blue")`.

“Oleem” é usado aqui como tema de cor pedido, não como uma paleta original identificada no disco. Os tons são uma adaptação do remake. Reproduzir com `python Tools/build_mandara_oleem_palette.py`; o gerador stdlib escreve a LUT RGB 256x4, copia os parâmetros de importação da LUT enemy e cria `Validation/MandaraOleemPalette/source.json` com cores e hash. A estrutura PNG foi conferida; Unity/preview GPU pendentes.
