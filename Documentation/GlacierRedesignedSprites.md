# Glacier HD — Redesigned

Species42 (0x2A). Original source `../extracted_assets/rom_monster_sprites/42_Glacier.png/.json`, bank23926784; retail action definition `Tools/build_retail_monster_actions.py` ActionSet Glacier0/5/15/20/35.75 imagegen body poses, five source directions plus three mirrors. Native walk/idle/sleep commands and weighted ticks retained. The source omits61shared parts; attack and casting command captures contain missing/partial bodies, so these HD full-body claw poses are authored reconstructions guided by the native idle silhouette. Hit recoil is authored; defeat combines recoil/lowered sleep while the actual presenter retains default16tickfade.

Atlas3840x3072,384cells,80rectangles (75poses+5unusedpadding),288PPU. Generation batches1/2 grouped directions into columns; packer explicitly transposes phases to map native sequence IDs. GIF, individual512PNGs, raw images, references, prompts, JSON and ZIP in this folder. Tools `prepare_glacier_hd.py`, `install_glacier_hd.py`, `check_glacier_hd.py` reproduce technical packing/checks.

Installed through species42 lookup in `MonsterTurnSpriteView.Reimagined.cs`, assets under `Resources/Reimagined/Monsters/HD/Glacier`. Body/ice mask follows native CLUT5..15, orange belly1..4, neutral highlights retained; four LUTs enemy/fire/water/wind. Classic atlas/prefab/collider/AI/ice-wall spawning preserved. Casting animates the monster; the spawned ice wall is a separate object and unchanged.

Validation: see `Validation/GlacierHD` runtime/GPU/fade results. Editor-only, no Play and no persistent AssetMode settings. Gameplay visual review remains with owner.

Validation completed:896weighted/56action-directions/8LateUpdate/4mode switches/4palettes/frog-species guards,16fade ticks and6GPU renders passed.75alpha/bounds,80rectangles,208sequence entries andZIPCRC passed. Classic/HD rendered bounds within1pixel after2.4%height/2.4%width/0.4nativepixel horizontal calibration; original files preserved. Compilation and current Console zero errors/warnings. Graphify updated29310nodes/86377edges; six existing JSON extraction failures retained. No Play test.
