# Baloon HD — Redesigned

Generated with imagegen from `../extracted_assets/rom_monster_sprites/25_Baloon.png/.json` (species25, source bank22429696). Native body/balloon silhouette and enemy colours retained as an HD interpretation, not newly extracted HD art.

`ArtExperiments/BaloonHD/FullSheet-v1/` contains four raw generation grids, references, source-map,85 individual512px poses, complete3840x3456 atlas/JSON, animation preview and ZIP. Five trailing duplicate cells pad the compact10x9 atlas (90runtime sprites),384px cells,288PPU. Five source directions plus three mirrored views give eight gameplay directions.

Seven states use original weighted commands: idle0–4, walk5–9, attack45–49, magic55–59, sleep65–69, hit60–64. Attack/magic intermediates are curated onto the nearest of four generated keyposes per direction; exact mapping and original ticks are in `source-map.json`. Partial hit captures120/123 are reconstructed as complete side/back poses. Side-on sleep uses matching-direction idle cels because generated sleep faces drifted toward the front; rear sleep uses correctly facing spare cels from batch3. Defeated holds a hit pose while the existing special presenter performs spin/drop/fade. Shared source-bank effects and detached parts are not invented as additional gameplay states.

Runtime assets are only `Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Baloon*`. The existing `MonsterTurnSpriteView.Reimagined.cs` lookup now includes25. No prefab/Classic asset or defeat presenter was replaced. Retail Classic uses128px cells/16px pivot/64PPU; HD scale and per-view anchor follow its opaque silhouette, including the original gap below the floating creature.

Native CLUT gold indices2–7 and red sac8–13 are distinct ramps; neutral eyes/teeth stay neutral. `Baloon_VariantMask` and four enemy/fire/water/wind LUTs use the shared shader. A spatial dome mask prevents orange reflections on the red sac from being mistaken for the gold rim. Texture import is uncompressedRGBA32, max4096, mips/Trilinear; mask linear, LUTs sRGB/no mips/Bilinear.

Reproduce technical packing: `python Tools/prepare_baloon_hd.py` (references), then `python Tools/install_baloon_hd.py` (requires generated raw grids). Python crops/scales/packs generated art; it does not draw anatomy. Editor scripts/evidence are in `Validation/BaloonHD/`, guarded against Play. In-game visual review is left to the owner because Play writes personal saves.
