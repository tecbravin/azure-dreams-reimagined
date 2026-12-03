# KimLittle HD

21 native poses,12 clips and4directions from `kimotouto`. Original provenance: {"slot": 42, "act_symbol": "F_act_kimotouto", "initializer_file_offset": "0x49dfc", "tables": ["0x800d5ef4", "0x800d5efc"], "clut_offset": 0, "packages": [6, 1]}.

Generated with built-in imagegen using original pose sheet and Master/Coppe HD style reference. Native identity, costume colors and views retained; painted interpretation of details is authored. Original resources are preserved.

Runtime overlay: `Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/kimotouto.png/.json`,3456x1296,432px cells,6x original PPU (160). Native clips/weights/grounding preserved. `RetailTownResidentSpriteView.Reimagined.cs` resolves art on style changes.

Art, individual poses, GIF, prompt specification, original source hashes and validation: `ArtExperiments/KimLittleHD/FullSheet-v1`. Installation: `Tools/install_barry_kim_hd.py`; checks: `Tools/check_barry_kim_hd.py`; Editor evidence: `Validation/KimLittleHD`.

Gym Kims use distinct `Town/Residents/KimBig` and `KimLittle` aliases. Their Classic PNG/JSON are byte-identical copies of the existing `Kim` minigame resource; HD overlays reuse the corresponding painted21poses with the native gym's3clips, original scale and foot anchor. `ApplyNativeMinigameResident` chooses the alias by NPC ID. No original Kim asset is changed. Barry's gym spawn already passes through RetailResidentBanks; the existing bench/height arrangement remains.

Pool costumes, portraits and dialogue are separate resources, outside this normal-costume sprite replacement. Validation uses inactive isolated objects and GPU previews, never Play or saved gameplay. Whole-scene visual review remains with owner.

Classic alias import must copy native Kim TextureImporter settings and keep NPOT scale None (1024x384), via `Validation/BarryHD/ImportGymClassic.cs`. All21 Kim cels match retail pixels exactly with offset(32,58); this proves the HD pivot conversion.

Validation passed:384 weighted selections/4mode changes/2legacy guards and8GPU previews per normal bank, <=2px Classic/HD bounds, actual Apply routes, original hashes/alpha/ZIPCRC. Additional Kim gym96weighted/4modes/8GPU each,4actual helper routes across Classic/HD, byte-identical Classic aliases. Compile/currentConsole0errors/0warnings; Patty regression384weighted passed. No Play.
