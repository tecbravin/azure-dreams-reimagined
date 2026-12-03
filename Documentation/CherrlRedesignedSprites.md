# Cherrl Redesigned sprites

HD field art uses `cheril` through AssetMode.Load and the existing retail resident player, only in Reimagined. Classic PNG/JSON are unchanged.

Source: `{'slot': 13, 'act_symbol': 'F_act_cheril', 'initializer_file_offset': '0x48b6c', 'tables': ['0x800d56fc', '0x800d5704'], 'clut_offset': 0, 'packages': [6, 1]}`. 39 authored poses, 12 native clips, 4 directions. Native frame IDs/ticks/loops preserved. 432px padded cells, 6x pixels-per-unit and transformed pivot maintain the original foot anchor.

Art, raw sources, individual frames, alignment, hashes and previews: `ArtExperiments/CherrlHD/FullSheet-v1`. Isolated Editor checks: `Validation/CherrlHD`. No gameplay/PlayerPrefs used. Final validation results are recorded there. Swimming costumes and portraits use their existing separate resources.

## Validation — 2026-11-30

Import passed; 384 weighted selections,4 mode switches,2 legacy guards, actual ApplyBank/idempotence, 8 GPU renders (max bounds error 2px), alpha/atlas/source hashes/ZIP passed. Nico/Selfi/Patty regression passed. Compile and current Console:0errors/0warnings. No Play Mode or saved game validation.

## Cherrl with shawl / Chappy / recovery — 2026-11-30

Completed the previously omitted alternate banks: cheril_window21poses (shawl), cheril_bed21poses (holding gray Chappy rabbit plush), cheril_recovery25poses. Native TOWN.BIN initializers0x48964/0x489ac/0x489fc and tables0x800d55a0/55a8,55e8/55f0,5624/562c retained in the JSON source metadata. Authored HD artwork from native references, same identity as the approved hat version.

Each bank is loaded only via the Reimagined retail allowlist. Existing CherrlWindow and CherrlWalk scene bank switches are unchanged.67poses/36nativeclips/4directions;432pxcells/6xPPU/native ground anchors. Sources, frames, PNG/JSON/GIF/ZIP, provenance and validation: ArtExperiments/CherrlShawlHD, CherrlChappyHD, CherrlRecoveryHD. Native reference grids: ArtExperiments/CherrlHD/Variants-v1. Tools/install_cherrl_hd_variants.py and check_cherrl_hd_variants.py reproduce packing/checks.

Validation:3imports,1152weighted selections,12style switches,6legacy guards,3actualApplyBank/idempotence,24GPUrenders(max2px Classic/HD bounds),14cross-bank transitions in both styles without duplicate renderers; alpha/nativehash/ZIPCRC passed. Compilation0errors0warnings,currentConsole0errors0warnings. Historical UnityConnect token exchange service exceptions occurred outside this code; no new game errors. No Play Mode/saved game test.
