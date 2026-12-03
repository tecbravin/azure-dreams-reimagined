# Kraken HD — Redesigned

Species33, native bank0x1610000. Source: extracted_assets/rom_monster_sprites/33_Kraken.png/json; native96px cells and origin30,54. HD generated with imagegen using those five views.

Assets: Resources/Reimagined/Monsters/HD/Kraken.png/json, RGB mask and four native genus LUTs. Runtime lookup MonsterTurnSpriteView.Reimagined.cs maps33 to Kraken only through existing Reimagined selection. Classic atlas and gameplay unchanged.75poses/80rectangles/7states/8directions.

Sources, registration report, GIF and source hashes: ArtExperiments/KrakenHD/FullSheet-v1. Packer Tools/install_kraken_hd.py; checks Tools/check_kraken_hd.py. Palette approximation and authored special poses are described in its README. Defeat uses existing Kraken Hop route, never the generic fade route.

Editor checks: Validation/KrakenHD/{Import,Validate,Render,Defeat}.cs. Results are written next to scripts.

Completed2026-11-30: import3840x3072/12mips;896weighted frame checks,56action-directions,8actual LateUpdate facings,4mode cycles,4palette checks,6GPU renders and20native Hop ticks passed outside Play. Classic/HD opaque bounds differ at most1px after2% horizontal calibration.75alpha crops/80rectangles/224sequence entries/native timing totals/original SHA256/ZIPCRC passed. Recompile and current Console:0errors,0warnings. In-game visual review remains for the owner.
