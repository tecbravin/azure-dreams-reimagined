# Block HD — Redesigned

Species20 (0x14). Seventy complete body poses generated with imagegen from extracted `20_Block.png/.json`; five native views plus three mirrors give eight directions. Seven actions retain the native weighted ticks: idle, walk, attack, guard/casting, sleep, recoil, defeat. The original captures for sleep/recoil are partial: complete lowered sleeping and recoil bodies are artistic reconstructions, not newly extracted frames. Batch2 generation grouped phases in rows, corrected explicitly in the packer.

Installed only under `Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Block`: 3840x2688 atlas,70 trimmed rectangles,288PPU, mask and four native CLUT LUTs. Body uses indices2..12; pink-red eye uses13..15. `MonsterTurnSpriteView.Reimagined.cs` species lookup selects these through AssetMode. No prefab/collider/gameplay edits. Classic source files retained. Existing sixteen-tick fade presentation remains unchanged.

Tools: `Tools/prepare_block_hd.py`, `install_block_hd.py`, `check_block_hd.py`. Source references, raw generations, individual frames, JSON, GIF, prompts and delivery ZIP in `ArtExperiments/BlockHD/FullSheet-v1/`.

Validation in Editor without Play or saved settings:70sprites,896 weighted samples,56 action/direction presentations,8 LateUpdate facings,4 mode switches,4palettes, frog/species guards;16 fade ticks;6GPU renders. Classic/HD bounds agree within1pixel. Compilation zero errors/warnings. Technical alpha/bounds/ZIP CRC checks recorded in validation.json. Visual review during gameplay remains with owner.

Console check: groundTruth reports zero current errors/warnings. Historical UnityConnect token-exchange errors7420/7421 are Editor service authentication failures, unrelated to Block rendering. No Play test was performed.
