# Chero HD

28poses/12nativeclips/4directions, bank serohiki for NPC chero. Source: {"slot": 37, "act_symbol": "F_act_serohiki", "initializer_file_offset": "0x51fa8", "tables": ["0x800d7c7c", "0x800d7c84"], "clut_offset": 0, "packages": [6, 1]}.

Built-in imagegen faithful painted interpretation using original poses and Master/Coppe style. Original clothing colors, cello/bow and native view order retained. Authored detail reconstruction; not an original extraction.

Overlay only Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/serohiki.png/.json,3456x1728/432cells/160PPU. Native clips/timing/source/grounding preserved. Existing RetailResidentBanks.Apply routes chero; allowlist added to RetailTownResidentSpriteView.Reimagined. Concert music/dialogue remain unchanged. No class refactor, graph rebuild unnecessary for allowlist addition.

Art/prompts/raw/individuals/GIF/ZIP: ArtExperiments/CheroHD/FullSheet-v1. Tools/install_chero_hd.py andcheck_chero_hd.py; Editor evidence Validation/CheroHD. Validation uses inactive objects/GPUpreview,neverPlay/saves. Whole-scene visual review remains with owner.

Passed:384weighted/4mode switches/2legacy guards/actualApply/idempotence/8GPU<=2px;28alpha/atlas/nativeclips/originalSHA/ZIPCRC;compile/currentConsole0errors0warnings. NoPlay.
