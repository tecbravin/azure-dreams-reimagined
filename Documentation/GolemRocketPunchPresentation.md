# Golem native flying effect presentation

## Source evidence

- `../azure-dreams-decomp-master/src/dungeon/monster/golem/create_randomized_offset_object.c` selects animation entry `0x3F`, tints its sprite RGB to `0x80`, enables the native blend mode, and creates the visual at the source position.
- `../extracted_assets/rom_monster_sprites/44_Golem.json` animation entry 63 contains 16 cels, source frames 303–318, each held for 2 native ticks. This is the small gray sphere with red edging, not a Golem body pose.
- `../azure-dreams-decomp-master/src/dungeon/monster/golem/update_staged_target_motion.c` stages outbound travel, target motion/impact, and the return to the original point.
- `../azure-dreams-decomp-master/src/dungeon/monster/golem/draw_randomized_shaded_polylines.c` emits seven shaded path lines with randomized offsets.

The runtime atlas at `Assets/AzureDreams/Resources/Monsters/NativeEffects/GolemRocketPunch.png` is a direct 4×4 extraction of source frames 303–318. It is stored in Resources so this small effect is available in the base game package. The exact native pixels are used in both art styles; the texture import uses point filtering. No new HD artwork or body-as-fist substitute is introduced.

## Runtime API

`GolemRocketPunchView.Create(owner, source, from, to, camera)` builds the projectile and seven trails. The caller advances it with `Sample(progress)` and removes it with `Finish()`. `ImpactProgress` is 0.5: the projectile reaches the target there and returns to its starting point during the second half. `NativeAnimationTicks` is 32 (16 frames × 2 ticks); conversion of source ticks to wall-clock seconds remains with the turn presenter.

The view does not use a coroutine or `Update`, does not lock input, and allocates no arrays during sampling. Trail offsets are deterministic in the remake so the presentation is reproducible; this adapts the original random offsets. MP, SFX, collision, target selection, and damage remain owned by the controller.

## Validation limits

The exported atlas frame pixels match the original local sprite sheet exactly (zero different pixels). Unity import/compile passed; 40 isolated stopped-Editor checks covered all 16 frames, outbound/return endpoints, seven trails, shared-resource cleanup, MP cost and normalized tile direction. GPU previews of outbound and return were inspected. Full in-game timing remains unobserved; no Play Mode was used. See `SpecialEffectsPresentation.md` for controller integration and timing adaptations.
