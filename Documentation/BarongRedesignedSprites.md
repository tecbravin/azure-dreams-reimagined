# Barong HD — Redesigned

Species31 (0x1F). Native `../extracted_assets/rom_monster_sprites/31_Barong.png/.json`:96px cells,origin36/52,bank22958080,316 omitted shared parts. Classic `Monsters/RetailActions/monster_1f.png` preserved. Retaildefinition idle0/walk5/attack15/magic40/sleep20. Native idle4poses and walk4phases retained with full weighted sequences. Attack2/2/6/2 native timing retained in three regenerated complete bodies. Source-map records every pose/timing.

100 atlas poses:25idle(includes5unusedneutrals),25walk(includes5unusedneutrals),15attack,10authoredcasting,15authoredsleep,10authoredrecoil.5nativeviews+3mirrors,8directions/7actions. Sleep/casting/recoil are artistic reconstructions based on original body, not newly extracted ROM animations. Generated sleep rows2/3 reopened eyes; replaced with the matching first closed-eye row. Strong recoil added extra forelimbs and uses matching first recoil pose. Those curated repeats are explicit;100atlasposes are not100unique drawings.

Goldornatelionmask/greeneyes/redmuzzlecrestpaws/purplelayeredmane/darkhiddenbody retained. Maskregions:purple11..15,gold2..6,red7..10; greeneyes andivoryfangs kept. Deep torso shadows belowbrightness55 retained to avoid lifted red blocks.4nativeLUTs fromoneenemy sheet. Atlas3840x3840/100rectangles/384pxcells/288PPU. Originalboundingboxes/retailpivots drive registration. Only `Resources/Reimagined/Monsters/HD/Barong` and species31 lookup in `MonsterTurnSpriteView.Reimagined.cs` enable viaAssetMode. Classic/prefab/collider/AI/itemexchange/status/default16tickfade unchanged.

Built-in imagegen creates anatomy; Python slices/aligns/resizes/packs and makes masks/LUTs. Tools `prepare_barong_hd.py`, `install_barong_hd.py`, `check_barong_hd.py`; references/raws/exactprompts/100individuals/GIF/atlasJSON/ZIP in `ArtExperiments/BarongHD/FullSheet-v1/`. Editor evidence `Validation/BarongHD/`. No gameplayPlay or persistedsettings used; owner visual review in game remains.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Ver evidências finais em Validation/BarongHD; testes semPlay/PlayerPrefs. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
