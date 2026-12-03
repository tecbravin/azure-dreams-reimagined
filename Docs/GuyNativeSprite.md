# Guy's native field sprite

`python Tools/extract_prologue_children.py --guy --install` reconstructs Guy from the authenticated NTSC-U executable and TOWN.BIN, using resource 06 texture uploads plus resource 03 palettes. Native registration call file offset `0x49940` registers slot 3 (`F_act_gy`); state tables are `0x800D5D18` and `0x800D5D20`.

The rebuilt bank preserves all eight directions for twelve timed clips: 60 unique complete frames instead of the previous four-direction export's 36. Original sprite chains, offsets, UVs, CLUTs, package hashes, ticks and loop controls are retained in `Resources/Town/Residents/Retail/gy.json`. The 96px canvas prevents cropped parts without changing pixel scale or the grounding anchor.

`NPC_Guy.prefab` previously contained only a static `GuyStanding.png` renderer. It now serializes the native atlas/animation bank on RetailTownResidentSpriteView, using the same adult pixel scale as other native residents. The old static presentation was removed through PrefabUtility; existing prefab identity, NPC and locomotion components were preserved. Direct prologue instantiation therefore uses the native bank too. Its initial facing is passed to the native presentation rather than relying solely on the old billboard component. Portraits are unchanged.

Validation: Unity compilation passed. An isolated preview instantiated the real prefab, checked all 60 nonempty sprite bounds, all twelve clips in eight directions, original timed pose selection, absence of opaque magenta/duplicate static renderers, and adult visible height. Front/profile/back/walking views were rendered. No save progress was changed.
