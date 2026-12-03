# Fur Redesigned sprites

HD field art uses `far` through AssetMode.Load and the existing retail resident player, only in Reimagined. Classic PNG/JSON are unchanged.

Source: `{'slot': 9, 'act_symbol': 'F_act_far', 'initializer_file_offset': '0x48db0', 'tables': ['0x800d5958', '0x800d5960'], 'clut_offset': 0, 'packages': [6, 1]}`. 30 authored poses, 12 native clips, 4 directions. Native frame IDs/ticks/loops preserved. 432px padded cells, 6x pixels-per-unit and transformed pivot maintain the original foot anchor.

Art, raw sources, individual frames, alignment, hashes and previews: `ArtExperiments/FurHD/FullSheet-v1`. Isolated Editor checks: `Validation/FurHD`. No gameplay/PlayerPrefs used. Final validation results are recorded there. Swimming costumes and portraits use their existing separate resources.

## Validation — 2026-11-30

Import passed; 384 weighted selections,4 mode switches,2 legacy guards, actual ApplyBank/idempotence, 8 GPU renders (max bounds error 2px), alpha/atlas/source hashes/ZIP passed. Nico/Selfi/Patty regression passed. Compile and current Console:0errors/0warnings. No Play Mode or saved game validation.
