# Clown HD — Redesigned

Species16 is selected through `MonsterTurnSpriteView.Reimagined.cs`. New assets live exclusively at `Resources/Reimagined/Monsters/HD/Clown*`. The original collider, lift behavior, spawn path, Classic graphics and16tick defeat fade are unchanged.

70imagegen poses,3840x2688 atlas,10x7cells384px,288PPU;5original direction views plus3mirrors. Art, references, generated raws, individual512px poses, PNG/JSON/GIF/ZIP/prompts are in `ArtExperiments/ClownHD/FullSheet-v1/`.

Source authority is `../extracted_assets/rom_monster_sprites/16_Clown.png/.json` and the existing `Tools/build_retail_monster_actions.py` species16 definition. Idle/walk use native0–4 as in the existing builder; attack30–34 and magic35–39 are curated onto3keyposes each per view, retaining native ticks in `source-map.json`; sleep20–24 uses5authored complete relaxed poses. Reactions reconstruct complete bodies where native135–144 contain detached parts. Front casting110/112/114 were regenerated in batch2 to replace incomplete torso-only generation in batch1. These are generated interpretations, not extracted original HD frames.

Raw attack banks have solid pink CLUT1 staging squares. Reference preparation uses the established marker-filtered retail composition for attack/magic/sleep, then full native direction references for incomplete hit captures. No pink marker squares are treated as anatomy. Original clean body reference IDs and curated aliases are recorded in source-map. Missing anatomy is reconstructed by imagegen; technical Python only crops/scales/packs and derives masks.

Current Classic retail atlas uses128px cells/16px pivot/64PPU, while extracted local pose sheet uses96px cells. Registration follows Classic idle opaque bounds per view; action metrics use cleaned retail compositions with partial casting/recoil bounds replaced by complete direction anchors. The floating gap below the tail is preserved; no extra flight offset was introduced.

Catalog species16 palette regions: green2–8, blue9–15, pink17–27/30/31. One3region mask and four LUTs use the existing shader. Neutral/pale details remain unmasked. Atlas/mask importRGBA32 max4096+mips/Trilinear; mask linear, LUTs sRGB/no mips/Bilinear. `Tools/prepare_clown_hd.py`, `install_clown_hd.py`, `check_clown_hd.py` reproduce references, packing and checks.

Editor evidence is in `Validation/ClownHD/`, guarded against Play. Tests cover weighted playback/7states/8directions/modes/palettes/status/frog guards, GPU renders and the existing fade. Owner in-game visual review remains; no Play mode or personal saves were touched.
