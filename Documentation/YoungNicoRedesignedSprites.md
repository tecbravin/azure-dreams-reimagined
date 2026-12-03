# YoungNico HD

13authored poses based on the extracted TOWN.BIN prologue bank (register/tables:0x4eecc;0x800d6df8/6e00). Native96px cels, repeated side-facing pointers preserved;12clips/4directions/ticks/loops unchanged. No front/back art invented.

Resources/Reimagined/Town/Residents/Prologue/YoungNico.png/json loaded through TownCharacterSpriteView.TryCreateRetailPrologueChild and AssetMode.Load. RetailTownResidentSpriteView special-cases this path for mode reload while retaining renderer/clip/time/material/PPU.432px padded cells,4x PPU multiplier (192PPU when original48), transformed pivot and grounding preserve native placement. Classic and adult Koh/Nico untouched.

Art/raw/frames/GIF/ZIP/hashes:ArtExperiments/YoungNicoHD/FullSheet-v1. Install/check Tools/install_prologue_children_hd.py/check_prologue_children_hd.py. Editor-only validation:Validation/YoungNicoHD, including actual TownCharacterSpriteView route and prefab PPU; noPlay/PlayerPrefs.

## Validation2026-11-30

Import/384weighted/4modechanges/2legacyguards/actualTownCharacterroute+prefabPPU+idempotence passed.8GPUrenders,maxbounds error1px. Offlinealpha/atlas/nativeclips/hash/ZIPCRC passed. Nico regression passed. Compile/currentConsole0errors0warnings. NoPlay/PlayerPrefs; full prologue gameplay not driven.
