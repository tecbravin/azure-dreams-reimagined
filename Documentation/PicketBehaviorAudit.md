# Picket behavior audit — 2026-12-05

Read-only runtime audit against the local NTSC-U decompilation; no gameplay or save writes.

## Confirmed matches

- Empty-handed Picket attempts theft next to Koh using divisor 2 (50% roll). Sources: `src/dungeon/actor/select_creature_action_and_target.c:775` and `actor/state/roll_actor_flag_once.c`; remake `EnemyTheft.TryQueuePicketTheft`, `SpeciesActions.RollSpeciesAiOnce`.
- One random inventory slot is selected; a protected slot fails rather than rerolling. Familiar entries are excluded; equipped gear is protected. Source: `monster/picket/move_eligible_item.c`; remake `TryStealPlayerItem`/`CanEnemyStealItem`.
- Linked steal-proof protection blocks bag theft. Same source and remake `IsTraitProtected`.
- Theft costs 0x200 fixed-point MP (2 MP); native callback also uses sound 0x705 for teleport. Remake spends 512 and stages dash sound 0x80E.

## Confirmed differences

- Retail callback `monster/picket/update_movement_destination_selection_recovery_animation.c`, states4/5, searches a new spawn tile, prefers another room and teleports after the theft attempt. Remake never teleports: it runs along walkable paths **only after successful theft**. Failed theft stays in place. Historical user-directed adaptation, documented in CLAUDE.md/Picket theft section.
- Retail carrying-item branch selects action0x800B and returns movement; it does not select an attack. Remake permits an attack when its escape planner reports no better refuge. Also documented as a user-directed adaptation.
- Shared retail item-transfer routine supports a ground item in the faced cell and a held item on another actor. Current enemy theft path targets Koh's bag only. This demonstrates incomplete transfer capabilities; it does not establish that enemy AI independently targets every such item.
- `MovementSpeedTurns` marks Picket Quick, but `ApplyFastMovement` only extends a successful move by a second tile. It does not run a second complete AI/combat decision. Therefore current handling must not be described as full parity for two actions per turn; exact retail scheduling remains to be traced/tested.

## Validation and limits

Unity compilation up to date; Console has no current errors (four existing warnings). No runtime changes, Play Mode, new build, emulator comparison or frame-by-frame animation/audio validation. Item drop on death is connected through `Movement.ResolveTowerTurnEffects` -> `DropEnemyStolenItem`; exact retail death drop was not traced in this audit. Graphify query attempted, unavailable due uv trampoline canonicalization failure.
