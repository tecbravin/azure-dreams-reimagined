# Ashra HD

Implemented only in Reimagined/Redesigned via the existing `AssetMode` loader and species11 entry in `MonsterTurnSpriteView.Reimagined.cs`. Classic source atlas, prefab, AI, colliders, action durations, status effects and defeat presenter are unchanged.

## Source and authored content

Extracted `../extracted_assets/rom_monster_sprites/11_Ashra.json/.png` identifies species11, bank `0x1437000`, cells128, origin `(33,99)`. The extraction omits964 shared parts/callbacks. `Tools/build_retail_monster_actions.py` specifies idle0, walk5, attack15, magic45/body30 and sleep35. HD is an artistic reconstruction from this source, not a new extraction.

75 poses were generated with the built-in imagegen tool, three25cel sheets. Five authored views plus three mirrors cover eight directions. The idle and walk sequences preserve all eight native command weights; attack, magic, sleeping, recoil and collapse use authored poses. Existing gameplay continues to determine attack/cast durations. Stock species11 defeat remains its16tick fade; the manifest collapse poses are available to direct animation preview, without changing that gameplay route.

## Assets and reproduction

`Resources/Reimagined/Monsters/HD/Ashra.png/.json` contains a3840x3072 atlas,75unique poses plus five padding rectangles,384px cells and288PPU. Neutral size is registered against Classic. All cels share a measured cap diameter within each view and contact baseline440 before packing; poses retain uniform aspect ratio.

The RGB mask separates native CLUT families: red/ivory1–5, gold/brown6–9, violet10–12. Four LUTs use the original enemy/fire/water/wind palettes. This avoids treating contiguous but differently coloured regions as one ramp.

Art, references, individual frames, GIF, prompts and ZIP: `ArtExperiments/AshraHD/FullSheet-v1/`. Run `python Tools/install_ashra_hd.py`, then `Validation/AshraHD/Import.cs` through Unity script eval. Run `Validate.cs`, `Render.cs`, `Defeat.cs` outside Play and `python Tools/check_ashra_hd.py`. Regenerate CODE_INDEX when adding tools.

## Validation

Unity import3840x3072,12mips,uncompressed,not readable and shader support passed. Outside Play:896weighted samples,56action/direction selections,8LateUpdate facings,4mode transitions,4palettes, frog/species isolation and native anchor passed. Six GPU renders passed for Classic/HD, four palettes and damage flash; neutral bounds differ by at most1px. Stock16tick defeat fade retains HD. Offline75alpha/bounds checks,80rectangles,256sequence entries, native locomotion tick equality, palette masks/LUTs, source SHA256 and ZIP CRC passed. Compilation and current Console checked. The owner still performs the final visual review in their game.
