# Tyrant HD — Redesigned

Species43 (0x2B). Native `../extracted_assets/rom_monster_sprites/43_Tyrant.png/.json`:96px cells,origin33/51,bank24014848,814 omitted shared parts. Classic retail `Monsters/RetailActions/monster_2b.png` preserved. Retail actions idle0/walk5/attack15/magic45(body20)/sleep25.

75 complete HD poses:25idle/walk,15attack,10casting,15sleep,10recoil. Five source views plus3mirrors give8directions/7actions. Native idle0/1/2 etc alias neutral0/3/6/9/12 with weighted ticks8/10/12/8 retained; allfour walkphases and8entrywalktiming retained. Attack36/37/38 etc native2/2/6/2 ticks retained. Casting two22tickstages, sleep14tickbreathing and recoil4tickstages are authored completebody reconstructions, not newly extracted ROM animations. Generated frontal recoil701 facedbackwards and uses correct frontalneutral0. Original squat redquadruped/hugegoldhorns/olivesegmentedscorpiontail retained.

One enemy sheet,3 masks and4 nativeCLUT LUTs: redbody10..14,goldhorn2..5,olivefeet/tail6..9. Atlas3840x3072,384pxcells,288PPU,80rectangles(75poses+5unusedpadding). Nativeboundingboxes and retailpivots drive registration. Art only under `Resources/Reimagined/Monsters/HD/Tyrant`; species43 lookup in `MonsterTurnSpriteView.Reimagined.cs` enables via AssetMode. Original prefab/collider/AI/status/default16tickfade unchanged.

Built-in imagegen created anatomy; Python slices/aligns/resizes/packs and produces masks/LUTs. Tools `prepare_tyrant_hd.py`, `install_tyrant_hd.py`, `check_tyrant_hd.py`; reference/raw/exactprompts/75individuals/GIF/atlasJSON/ZIP in `ArtExperiments/TyrantHD/FullSheet-v1/`. Editor evidence `Validation/TyrantHD/`. No gameplay Play mode or persisted settings used. Owner visual review in game remains.

## Completed2026-11-30

Import3840x3072/12mips,896weighted samples/56action-directions/8LateUpdate facings/4mode switches/4palettes/native anchor/6GPU renders/16fade passed outside Play. Classic/HD bounds within1px. Offline75alpha/80rectangles/200entries/ZIPCRC passed.

Fixed MonsterPalettes.Recolor stale Unity-object cache: destroyed textures are regenerated and replaced via dictionary indexer; valid cached textures remain reused. Explicit PaletteCache.cs destroys a cached texture and confirms reconstruction/reuse without Play. This resolves missing Classic frames that prevented LateUpdate routing after leaving Play with domain reload disabled. Updated validation native-anchor comparison and diagnostics. Compilation0errors0warnings.
