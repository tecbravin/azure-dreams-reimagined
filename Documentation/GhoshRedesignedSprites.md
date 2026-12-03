# Ghosh Redesigned sprites

HD field art uses `gosh` through AssetMode.Load and the existing retail resident player, only in Reimagined. Classic PNG/JSON are unchanged.

Source: `{'slot': 6, 'act_symbol': 'F_act_gosh', 'initializer_file_offset': '0x497f0', 'tables': ['0x800d5bd8', '0x800d5be0'], 'clut_offset': 0, 'packages': [6, 1]}`. 45 authored poses, 12 native clips, 8 directions. Native frame IDs/ticks/loops preserved. 432px padded cells and 6x pixels-per-unit.

Art, raw sources, individual frames, alignment, hashes and previews: `ArtExperiments/GhoshHD/FullSheet-v1`. Isolated Editor checks: `Validation/GhoshHD`. No gameplay/PlayerPrefs used. Final validation results are recorded there. Swimming costumes and portraits use their existing separate resources.

## Historical v1 validation — 2026-11-30

Import passed; 768 weighted selections,4 mode switches,2 legacy guards, actual ApplyBank/idempotence, 16 GPU renders (max bounds error 2px), alpha/atlas/source hashes/ZIP passed. Nico/Selfi/Patty regression passed. Compile and current Console:0errors/0warnings. No Play Mode or saved game validation.

## Crisp redraw v2 — 2026-11-30

Replaced the soft, enlarged source art with six imagegen sheets: five directional locomotion sheets and one gesture sheet. Current sources, packed atlas, 45 individual frames, GIFs and backup live in `ArtExperiments/GhoshHD/CrispSprites-v2`. `Tools/install_ghosh_crisp_hd.py` registers all bodies to278px equivalent height (1.7375world units), centres and a constant foot offset0.05. Frame scales/pivots compensate fractional rounding. Cadence, native frame IDs and all12clips are unchanged. Classic, portraits and pool resources are untouched. The general resident installer delegates to this version.

Offline45alpha/atlas/height/centre/foot/hash checks passed. Editor768weighted selections,4mode swaps,2Classic guards and ApplyBank route passed. `Validation/GhoshSharpness/Prefab.cs` loads actual `NPC_Ghosh.prefab` in isolation: five checks confirm one enabled body renderer, old child disabled, repeat application and mode swaps safe. No duplicate renderer was reproduced; the confirmed defects were soft art and inconsistent pose registration. No runtime C# change was necessary.

Sixteen GPU views were inspected. Bounds differ from Classic by up to14px horizontally because the authored silhouette/hand poses differ; this is not the old v1<=2px bound guarantee. Height and floor framing remain comparable (vertical edges differ at most5px). Compile/current Console0errors0warnings. No gameplay or saves used; full city/restaurant visual review remains with the owner.
