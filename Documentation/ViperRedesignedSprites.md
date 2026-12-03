# Viper HD — Redesigned

Species36 resolves through `MonsterTurnSpriteView.Reimagined.cs`; new assets live exclusively at `Resources/Reimagined/Monsters/HD/Viper*`. Original prefab/collider, Classic graphics, poison logic and exact egg pickup/drop state are retained. Egg carrying is gameplay state without a separate carried-item renderer; this change does not add one.

75imagegen body poses,8directions(5source angles+3mirrors),7states. Atlas3840x3072/384cells/288PPU,80runtime sprites with5valid duplicate padding cels. Art/references/raws/individual512pxPNG/JSON/GIF/ZIP/prompts are in `ArtExperiments/ViperHD/FullSheet-v1/`.

Reference authority is `../extracted_assets/rom_monster_sprites/36_Viper.png/.json`, source bank23398400, and the existing species36 retail action definition. This is generated HD interpretation, not original HD extraction. Idle0–4/walk5–9/attack15–19 retain native weighted commands. Shared/partial coil36–40 and hold41–45 are reconstructed as complete charge/sleep poses, guided by complete per-direction idle anatomy and native local coil pose50. The technical reference is compressed vertically to express crouch intent; imagegen reconstructs anatomy and volume. This differs from current retail casting25's attack body: HD casting visibly coils, while gameplay poison/spell effects remain unchanged. Hit71–75 is reconstructed as complete recoil/view, replacing partial raw pieces. Source-map records exact source ticks/aliases.

HD defeated action stages recoil/attack stance/fold/coil over0.5s, then unchanged species36 AnimateFade performs16tick additive fade. The collapse is authored HD presentation, not an asserted exact original death clip. No premature renderer removal or inventory change was added.

Registration uses actual Classic retail128px cells/16px pivot/64PPU (raw local sheet96px). Complete anchors define recoil and reconstructed coils; coil height phases70/62/55/60percent and final width115percent keep the folded body grounded. Packing normalizes opaque bounds to reference dimensions.

Native palette families: emerald body9–14, red crest/fins5–8, cream/brown belly2–4; neutral whites unmasked. One3region mask and4LUTs use existing shader. Atlas/mask importRGBA32/max4096/mips/Trilinear, mask linear; LUTs sRGB/no mips/Bilinear. Technical tools: `Tools/prepare_viper_hd.py`, `Tools/install_viper_hd.py`, `Tools/check_viper_hd.py`; Python crops/resizes/packs generated art and derives masks, no anatomy painted by Python.

Editor evidence in `Validation/ViperHD/` covers weighted playback,7states/8directions,modes/palettes/status/frog guards, animated defeat then fade and GPU renders. No Play mode or personal saves touched; owner in-game visual review remains.
