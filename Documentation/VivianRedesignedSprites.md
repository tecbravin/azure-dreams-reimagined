# Vivian Redesigned sprites

HD field art uses `vivian` through AssetMode.Load and the existing retail resident player, only in Reimagined. Classic PNG/JSON are unchanged.

Source: `{'slot': 12, 'act_symbol': 'F_act_vivian', 'initializer_file_offset': '0x4f334', 'tables': ['0x800d6f74', '0x800d6f7c'], 'clut_offset': 0, 'packages': [6, 1]}`. 36 authored poses, 12 native clips, 4 directions. Native frame IDs/ticks/loops preserved. 432px padded cells, 6x pixels-per-unit and transformed pivot maintain the original foot anchor.

Art, raw sources, individual frames, alignment, hashes and previews: `ArtExperiments/VivianHD/FullSheet-v1`. Isolated Editor checks: `Validation/VivianHD`. No gameplay/PlayerPrefs used. Final validation results are recorded there. Swimming costumes and portraits use their existing separate resources.

## Validation — 2026-11-30

Import passed; 384 weighted selections,4 mode switches,2 legacy guards, actual ApplyBank/idempotence, 8 GPU renders (max bounds error 2px), alpha/atlas/source hashes/ZIP passed. Nico/Selfi/Patty regression passed. Compile and current Console:0errors/0warnings. No Play Mode or saved game validation.


## Idle FootTap-v2 — 2026-11-30
Only one boot moves; upperbody/hair/arms/dress/supportingfoot are identical pixels. Newframes36..38 use imagegen boot source on rest18/front23/profile28/back; original36HDframes remain unchanged.39framecount/atlas3456x2160/pivot/PPU; idle now two short toe taps in2.5s cycle. Other11clips/Classic unchanged. Tools/install_vivian_foot_tap.py (--check), raw/backups/GIF/validation inArtExperiments/VivianHD/FootTap-v2. Installer/checkers retainv2. Editor39frames/384weighted/4modes/2guards/ApplyBank passed; offline36oldframes andnochangesoutsideboot/ClassicSHApassed. Compile0errors,currentConsole0errors/1preexistingwarning; noPlay/saves. Previousv1GPUboundsresults describeunchangedoldframes only, notv2idle.


## Grounded walking and outdoor scene — 2026-12-01

Supersedes the original walking cels in FullSheet-v1. Fifteen poses3..17 redrawn with built-in imagegen and registered at a fixed visible sole/consistent size. Four front/back contacts refined to alternate feet clearly. Other24cels, FootTap idle, clips/ticks and Classic preserved. Sources/prompts/backups/GIF in ArtExperiments/VivianHD/WalkGrounded-v3; installer Tools/install_vivian_grounded_walk.py. Editor32walk selections/4style swaps/32GPU phases have0px sole drift; general384weighted/actual ApplyBank checks also passed. The old Classic-vs-HD silhouette report now differs up to21px because the new walk body scale matches the existing HD idle, rather than the previously oversized walking poses; it is not the acceptance criterion for this correction.

Owner screenshot then exposed a separate world placement error: PlayVivianWalkScene/VivianWalkTogether/Ghosh arrival/return used the player's TownActorFootOffset(.55) for NPCs. VivianWalkGroundPosition uses TownTerrainHeight, NPCoffset0, Koh offset.55. Existing interpolation and scene progression remain unchanged. TownStories selects existing HD Vivian_variant0/1 and maps expression3 to accepted HD VivianRetail_variant2; Classic original expression3 remains intact. HD blink durations match the available3/4files. Validation/VivianHD/WalkGrounded/Scene.cs covers this placement and portrait selection independently of the sprite-local tests.


Final scene validation:32XZsamples over terrain0/.25/.5 confirmNPCoffset0 andKoh+.55;12portraitroutes/6000ticks/35distinctfiles,17HDdecodes1254x1254 and18Classicdecodes<=128, plus1actualPlayStoryWalk endpoint/enabled-state probe passed. Validation/VivianHD/WalkGrounded/scene-result.json. These are isolated EditMode checks; noownerPlay/saves. Graphify30236nodes/88526edges.
