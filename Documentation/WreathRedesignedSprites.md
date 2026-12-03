# Wreath Redesigned sprites

Authored imagegen HD field art based on original bank `rees` and Accepted portrait; original proportions, facings, costume and identity retained. Original source: `{'slot': 4, 'act_symbol': 'F_act_rees', 'initializer_file_offset': '0x49e8c', 'tables': ['0x800d600c', '0x800d6014']}`.

24frames /12nativeclips /8directions. Native frame IDs, weighted ticks and loops unchanged.432px padded cells,scale6x and transformed native pivot/ground anchor. AssetMode.Load selects HD only under Reimagined/Town/Residents/Retail. Classic files and portraits unchanged. This covers the retail field bank; separate pre-rendered prologue stills are outside this sheet.

Art/raw sources/individual frames/GIF/ZIP and alignment: ArtExperiments/WreathHD/FullSheet-v1. Reproduce Tools/install_family_hd.py and check_family_hd.py. Isolated Editor scripts Validation/WreathHD (noPlay/PlayerPrefs).

## Validation2026-11-30

Import passed; 768weighted selections/4mode changes/2legacy guards/actualApplyBank andidempotence;16GPU renders,maxbounds error2px. Offlinealpha/atlas/hash/ZIPCRC passed. Compile/currentConsole0errors0warnings. NoPlay/PlayerPrefs.
