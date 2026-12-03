# Guy Redesigned sprites

Authored imagegen HD field art based on original bank `gy` and Accepted portrait; original proportions, facings, costume and identity retained. Original source: `{'slot': 3, 'registration_call_file_offset': '0x49940', 'state_tables': ['0x800d5d18', '0x800d5d20']}`.

60frames /12nativeclips /8directions. Native frame IDs, weighted ticks and loops unchanged.432px padded cells,scale4x and transformed native pivot/ground anchor. AssetMode.Load selects HD only under Reimagined/Town/Residents/Retail. Classic files and portraits unchanged. This covers the retail field bank; separate pre-rendered prologue stills are outside this sheet.

Art/raw sources/individual frames/GIF/ZIP and alignment: ArtExperiments/GuyHD/FullSheet-v1. Reproduce Tools/install_family_hd.py and check_family_hd.py. Isolated Editor scripts Validation/GuyHD (noPlay/PlayerPrefs).

## Validation2026-11-30

Import passed; 768weighted selections/4mode changes/2legacy guards/actualApplyBank andidempotence;16GPU renders,maxbounds error2px. Offlinealpha/atlas/hash/ZIPCRC passed. Compile/currentConsole0errors0warnings. NoPlay/PlayerPrefs.
