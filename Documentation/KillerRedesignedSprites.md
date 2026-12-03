# Killer HD — Redesigned

Species40 (0x28). Native `../extracted_assets/rom_monster_sprites/40_Killer.png/.json`:96px cells,origin47/74,bank23750656,339 omitted shared parts. Classic atlas `Monsters/RetailActions/monster_28.png` preserved. Retail definition idle0/walk5/attack15/magic40(body45)/sleep10.

75 complete HD poses:25idle/walk,15attack,10casting,15sleep,10recoil. Five source views plus3 mirrors give8directions and7actions. Idle1/30 etc alias directionneutral0/2/4/6/8 while preserving native weighted ticks; four native walkphases retained. Attacks31/32 etc retain2/8ticks and authored2tick recovery. Native profileextra2tick duplicate retained as an extra recovery entry. Casting two authored11tick stages, sleep14tick breathing and recoil4tick stages reconstruct complete bodies from partially extracted shared commands. These are artistic reconstructions, not new ROM extractions. Original silhouette: green broadcarapace/helmet,2thin green armsending silvercrescentblades,bluevioletpleatedskirt,brownwaistband/orangegoldbuckle,greenjointedlegs.

One enemy sheet with three nativeCLUT maskregions:green2..6,skirt7..10,buckle18..22;neutral silverblades kept. Four native LUTs. Atlas3840x3072/80rectangles(75poses+5unusedpadding),384pxcells/288PPU. Nativeboundingboxes/retailpivots control registration. Assets only under `Resources/Reimagined/Monsters/HD/Killer`; lookup40 in `MonsterTurnSpriteView.Reimagined.cs` enables through AssetMode. Classic/prefab/collider/AI/status/default16tickfade retained.

Tools `prepare_killer_hd.py`, `install_killer_hd.py`, `check_killer_hd.py`; originalreferences/raws/exactprompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/KillerHD/FullSheet-v1/`. Built-in imagegen created anatomy; Python only slices/aligns/resizes/packs and makes masks/LUTs. Editor evidence `Validation/KillerHD/`. No gameplay Play mode or persisted settings. Owner visual review in game remains.


## Validation completed 2026-11-29

Import3840x3072/12mips/uncompressed/nonreadable passed. OutsidePlay896weighted/56action-directions/8LateUpdate/4mode transitions/4palettes/species-frog guards/grounded passed. Six GPU renders passed,Classic-HD bounds differ by at most1px; original16tickfade retainsHD. Offline75poses/80rectangles/194sequence entries/ZIPCRC passed; compile/currentConsole0errors0warnings. Prior Play-blocked import and validation are resolved.
