# Dragon HD — Redesigned

Species3 (0x03). Native `../extracted_assets/rom_monster_sprites/03_Dragon.png/.json`:96px cells,origin35/65,bank20492288,534 omitted/shared parts. Original `Monsters/RetailActions/monster_03.png` preserved. Retail action definition:idle0,walk5,attack50,magic40 (body50),sleep25.

100 complete HD poses:15 native idle,30 native walk,5 unused neutral poses,10 reconstructed attack,15 authored casting,15 authored sleep,10 authored recoil. Native idle8/10/16/10 and complete six-phase walking8/10/8/6/8/10/8/6 with neutral interleaves retained. Attack native100/101,105/106,etc2/6ticks reconstructed into complete bodies because source commands omit shared parts. Casting6/12/18 andsleep14tick breathing are artistic complete-body reconstructions; not newly extracted ROM animations. Five source views plus3 mirrors,8directions/7actions. Generated rear-left attack116 and charge211 faced sideways; curated back-view counterparts121/214 replace them rather than displaying a face toward camera.

Adult silhouette with longneck/smallangularhead,ivory horns,darkpurple scaledskin,orange platedbelly/throat,black foldedbatwings and thicktail retained. Atlas3840x3840/100rectangles/384pxcells/288PPU. One enemy-colour sheet, skin1..6 and belly7..11 masks plus native4LUTs; neutral details kept when outside coloured ramps. Only `Resources/Reimagined/Monsters/HD/Dragon` and species3 lookup in `MonsterTurnSpriteView.Reimagined.cs` enable it via AssetMode. Original prefab/collider/AI/status remain unchanged; native16tick defaultfade retained.

Built-in imagegen created anatomy; Python only slices/aligns/resizes/packs and creates masks/LUTs. Tools `prepare_dragon_hd.py`, `install_dragon_hd.py`, `check_dragon_hd.py`; raws/references/exactprompts/100individuals/GIF/atlasJSON/ZIP in `ArtExperiments/DragonHD/FullSheet-v1/`. Editor evidence `Validation/DragonHD/`. No gameplay Play mode or persisted settings used. Owner visual review in game remains.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Ver evidências finais em Validation/DragonHD; testes semPlay/PlayerPrefs. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
