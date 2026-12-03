# Weedy Redesigned sprites

Authored imagegen HD field art based on original bank `wedy` and Accepted portrait; original proportions, facings, costume and identity retained. Original source: `{'slot': 5, 'act_symbol': 'F_act_wedy', 'initializer_file_offset': '0x4fed8', 'tables': ['0x800d72fc', '0x800d7304']}`.

45frames /12nativeclips /4directions. Native frame IDs, weighted ticks and loops unchanged.432px padded cells,scale6x and transformed native pivot/ground anchor. AssetMode.Load selects HD only under Reimagined/Town/Residents/Retail. Classic files and portraits unchanged. This covers the retail field bank; separate pre-rendered prologue stills are outside this sheet.

Art/raw sources/individual frames/GIF/ZIP and alignment: ArtExperiments/WeedyHD/FullSheet-v1. Reproduce Tools/install_family_hd.py and check_family_hd.py. Isolated Editor scripts Validation/WeedyHD (noPlay/PlayerPrefs).

## Validation2026-11-30

Import passed; 384weighted selections/4mode changes/2legacy guards/actualApplyBank andidempotence;8GPU renders,maxbounds error2px. Offlinealpha/atlas/hash/ZIPCRC passed. Compile/currentConsole0errors0warnings. NoPlay/PlayerPrefs.
