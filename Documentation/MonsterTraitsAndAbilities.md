# Monster traits and abilities audit

Reference supplied by the owner, 2026-11-30: [Clay Halo guide](References/ClayHaloAzureDreamsTraitsAbilitiesGuide.txt). Archived byte-for-byte; a community gameplay reference, not project instructions. Native extracted catalog: `Assets/AzureDreams/Resources/Town/Retail/unit_progression.json`. Existing decomp citations remain next to implementations. This audit does **not** certify complete original-game parity.

## Owner rules take priority

- Active red **and blue** collar familiars share status immunities with Koh, explicitly requested 2026-11-30. Bag/dead/frog familiars do not confer protection. Rust-proof also protects Koh's equipment while such a familiar is active. This intentionally overrides section 3.2 of the guide.
- Any herb completely restores Nyuel's MP, explicitly requested 2026-11-30. Preserve this rather than the guide/catalog's additive 50 MP.

## Corrections validated

- `Experience.UnitGrowth` now deserializes `likesVegetation`. Herbs restore the catalog amount to other species, capped at maximum: Battnel/Picket 50, ordinary monsters 3. Nyuel retains the owner override above. Herb status/healing effects remain in effect. Koh gains no herb MP.
- `SpeciesActions.TryGarudaAbduct` respects the target's Abduct-proof bit, 0x20000 (Kid/Dragon). Existing enemy Garuda selection targets familiars, not Koh.
- `ItemEffects.RustEquippedGear` now checks Rust-proof (0x10000), including inherited Rust-proof on Troll and shared protection for Koh.
- `Fusion.ComputeFusionResult` retains the surviving species' innate traits, accepts only the donor's innate transferable traits and discards old inherited traits. Abduct-proof, Bark-proof, Stealing-proof and fusion-form markers are species-only. A donor Kewne can pass Unbrainwashable but not Survives Fusion.

## Passive traits: code inspection

All named species-to-trait mappings in section 3.2 match the catalog. `Experience`/`Fusion` apply HP/ATK/DEF bonuses; `ExperienceShare` doubles Growth Promoted only for the finisher. Quick has existing extra-action handling. `ItemEffects` applies Atrocious critical adjustment, and `IntrinsicWeaponDamage` already gives Killer its species-specific physical contribution of 8. `Vitals` handles electric retaliation. Immunities are routed through `Status`, with the owner sharing rule above. Fusion species selection, Troll weapons and Barong item exchange already have separate implementations.

## Event traits (2026-12-01)

Implemented in `TowerGameController.MonsterTraits.cs`; compile and Play validation pending. "Party" protection means an active red or blue collar familiar covers Koh and the other familiar.

| Trait (bit) | Behaviour | Source |
|---|---|---|
| MP Conservation, Cyclone (0x100) | Every MP spend is halved, rounding up, once, in `SpendMonsterMp`: attacks, spells, mixtures, upkeep drain, species actions. Previously only spells and mixtures. | `spend_actor_mp.c` |
| Steal-proof, Griffon/Grineut (0x80000) | An active familiar with it makes Picket theft from Koh fail. | `is_linked_entity_flagged_80000.c` |
| Roar-proof, Flame/Ifrit (0x40000) | Zu's bark is ignored (party-shared), with the retail "was not affected by the barking" message. | `advance_eligible_actor_or_perform_action.c`, D_800E18F5 |
| Viper strike | A Viper's melee hit (wild or familiar) has a rand % target luck < 16 chance to lower ATK by 1 (never below 1), sound 0x615. | `viper/update_staged_movement_and_restore_actor.c`, `roll_actor_stack_split.c`, D_800E1A88-D0 |
| Lowering Attack, Viper (0x4000) | Blocks that ATK reduction (party-shared). | `check_entity_flag_4000.c` |

Guide versus original (original kept): Noise's 0x40000000 only resists MAGIC_BIND in `apply_entity_effects.c`, not every enemy spell. Bit 0x4000 is only the resistance; lowering ATK belongs to the Viper's own attack, so a fusion that inherits the trait does not gain the offensive effect. The herb ATK-lowering item (herb 11) does not consult 0x4000; its native path was not checked.

## Species actions (updated 2026-12-01)

Native source: `dungeon/actor/select_creature_action_and_target.c` and `dungeon/monster/*`. Wild odds are per turn. Code: `TowerGameController.SpeciesAbilities.cs` / `SpeciesActions.cs`. Not compiled or played yet.

| Species | Wild behaviour | Familiar command (MP) |
|---|---|---|
| Dreamin | 1/2 hypnosis on an adjacent awake target; sleep if rand % luck < 8 | Hypnosis along a line, up to 16 tiles (12) |
| Zu | 1/2 bark on adjacent target; familiar AI turns more passive, otherwise paralysis if rand % luck < 16 | Bark (8) |
| Mandara | 1/16 spins adjacent target; confusion if rand % luck < 40 | Spin (8) |
| Noise | 1/16 magic bind on adjacent familiar with spells (rand % luck < level*4) | Seal Magic (4) |
| Cyclone | 1/8 anorexia on adjacent familiar (rand % luck < 16) | Cure Appetite (4) |
| Blume | 1/4 brainwash adjacent familiar (rand % luck + level/4 >= 48) | none |
| Baloon | 1/16 flies far away when hurt and next to Koh | Fly (16) |
| Saber, Snowman | Break an adjacent rock or ice block, no roll | Break obstacle, or 1.5x strike (4) |
| Weadog | 1/32 throws meat toward Koh when a party familiar has MP < 64 | Throw Meat (32) |
| Volcano | 1/32 creates a normal rock at distance 2 | Create Rock (4) |
| Glacier | 1/4 rolls an ice boulder along a clear line, 2..8 tiles | Ice Boulder (8) |
| U-Boat / Naplass / Garuda | 1/8 dive; 1/32 narcolepsy; 1/16 abduct | unchanged |
| Battnel, Nyuel | Heal themselves when HP is low (DeHeal), no roll | spell list |

Meat (item kind 12, id 6): an actor with MP < 64 walks to meat in its room and eats it, gaining nothing (retail behaviour); feeding it by hand restores 10 MP. Anorexia refuses all food. Confused attacks hit any adjacent unit, own side included; a wild monster that finishes another keeps the XP.

Adaptations/inferences: wild actions use the chosen or an adjacent target instead of the facing tile and are skipped while confused; Zu's native AI byte +1 is mapped to Aggressive > Direct > Support > Follow > Wait (Mix Magic > Follow); ice boulder ignores the native element-affinity mask; spell cues are reused as visuals; most ability messages are new (retail ones: D_800E18F5, D_800E195C).

Still missing: familiar commands for Pulunpa and Blume (Golem, Tyrant, Killer and Stealth now exist, provisional - see below); Manoeva copy presentation; Picket manual command. No Weadog MP theft was found in the native files: the previously requested 1/4 MP drain on hit is kept. The Manoeva/Picket duplication exploit stays archived as reference only.

## Diet/source discrepancies

The catalog gives Nyuel/Battnel `likesEggs=3`, whereas the guide lists 50. Preserve extracted data pending native feeding-path verification. Picket `likesAny`, egg feeding, plants beyond herbs and the complete eat-versus-use distinction need a separate audit of item action routing; this change only validates herbs. The guide's fusion example calls Griffon Sleep-proof, contradicting its own trait list (Griffon is Steal-proof); use Dreamin as the Sleep-proof example instead. The original supplied text is unchanged.

## Validation

`Validation/MonsterTraits/Validate.cs` runs only outside Play on inactive isolated objects, without saves. It checks 16 herb recovery/cap cases, 35 bearer/red/blue/dead/bag immunity cases, 10 fusion combinations, protected Garuda targeting and Rust-proof versus control Troll weapon degradation. Output: `Validation/MonsterTraits/result.json`. No live gameplay controlled. Compile and familiar-turn regression results are recorded in HANDOFF/CLAUDE.


Additional owner-supplied references: [Jjukil Fusion FAQ and AD Maths, with searchable index](References/README.md). Archived for consultation; importing these documents does not certify or change runtime mechanics.

## Native overlay findings (2026-12-01, decomp C under `azure-dreams-decomp-master/src/dungeon`)

Source: `actor/select_creature_action_and_target.c`, `actor/state/roll_actor_flag_once.c`, `monster/{golem,tyrant,killer,stealth}/*`, `actor/spell_resource_ids_g01008.c`. MP: native values are raw units (256 = 1 MP). Implemented 2026-12-01 in `TowerGameController.MonsterSpecials.cs` (wild AI and familiar commands) with the provisional values listed below; the table is the verified spec.

Common rule: `roll_actor_flag_once(actor, N)` rolls once per turn with chance 1/N and sets action-state bit 0x100. Wild AI then sets `action_flags = 0x8009` (action code 9 = the species special) and returns 5. The same code 9 is what a manual species command issues (code 8 = plain attack; for the player side code 8 clears bit 0x8000 of the action state).

| Species | Wild trigger | Special action | MP | Notes |
|---|---|---|---|---|
| Golem | 1/4 per turn; aware of Koh; target 2-8 tiles away on a row/column/diagonal; height difference <= 0x20; clear path | Charged ranged punch: wind-up, sound 0x808, projectile object | 8 (0x800); 2 (0x200) in the arc variant | `monster/golem/advance_multi_stage_actor_effect.c` |
| Tyrant | 1/32 per turn; aware; not already berserk (0x8000) | Berserk strike: sets 0x8000; strike animation 10 ticks instead of 4, sound 0x809 | 8 (0x800) berserk, 1 (0x100) plain attack | message "went berserk." (`went_berserk_message_slot_*`) |
| Killer | 1/64 per turn: sets 0x8000 ("is psyched up."), otherwise clears it | While 0x8000: action 0x17 "lift" attack (jump, slam, "revealed its true power."), attacker Luck forced to 0xFF for the strike and then restored; while not psyched the critical flag is cleared | 16 (0x1000) lift, 1 (0x100) plain | crit roll in `effect/screen/change.c`: luck >> 6 (angry: luck >> 1) against rand & 0x7F |
| Stealth | 1/4 per turn; aware; not already invisible (+0xA6 == 0); floor flag 4 clear | Fades to invisible (colour -0x10 per frame, translucent), +0xA6 = 1 | 8 (0x800) | attack by an invisible Stealth uses a distinct message path in `resolve_attack_damage_and_effects`; plain attack 1 MP; 1/4 spawn invisible |

Not found in the C: how long invisibility lasts, any damage multiplier for berserk or psyched-up (only animation, MP and the Luck/crit-flag changes above), Pulunpa/Blume commands beyond the wild AI already ported, Picket manual command (the C has none: Picket gets no command).

**Provisional values (owner-approved 2026-12-01, NOT confirmed in the C):** Stealth invisibility lasts until it attacks or takes damage (translucent, alpha 0.3); berserk strike x1.3 damage; psyched-up strike x1.5 damage; Golem rocket punch uses the ice-boulder power formula `((7 + level) * 2 - DEF) / 2` and has no projectile art; Killer's forced-Luck critical is not ported; Tyrant/Killer states last one strike. Familiar commands: Golem Rocket Punch (aim, 8 MP, range 8), Tyrant Berserk (adjacent, 8 MP, x1.3), Killer Psych Up (adjacent, 16 MP, x1.5), Stealth Vanish/Appear (8 MP to vanish, free to appear). Golem's existing MP-doubling in `SpendMonsterMp` applies to its punch.

### Dark Wave mixture cost (resolved)

`create_actor_spell_effect` spends `alternate_spell_mp_costs[spell] << 6` in mixture mode (table at 0x800DD8B4, DUNGEON.BIN file offset 1016148). Spells 46-48 (Dark Wave family) = 32, so 2048 raw = **8 MP**. `MixtureFor` updated from the provisional 4 MP. Table: 2 (spells 1-12), 3 (13-21), 8 (22-24), 2 (25-30), 16 (31-39), 3 (40-42), 16 (43-45), 32 (46-48), 0 (49-51). The chart's Wall/Mirror 0.5 MP is 3 natively (0.75 MP); chart value kept pending owner decision.
