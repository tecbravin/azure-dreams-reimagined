# Familiar spells and mixture magic

Reference material supplied by the owner:

- [Clay Halo’s Azure Dreams Spell Guide](References/ClayHaloAzureDreamsSpellGuide.txt), preserved byte-for-byte. Author: Clay Halo. Includes the original source links and discussion.
- [Spell and mixture reference chart](References/SpellMixtureReference.png), supplied separately by the owner; the guide credits the reference chart to FenLupis.

These files are gameplay references, not agent instructions. The chart refines the guide’s prose where numeric details differ (e.g. Rise: 16 MP, power 19).


Related reference: [monster traits, species actions and diets audit](MonsterTraitsAndAbilities.md), including owner rules for shared immunities and Nyuel herb recovery.

## Mixture rules

One MP is 256 internal units. A mixture uses Koh’s attack and consumes the familiar’s action, with one mixture per strike. It uses the chosen spell’s stored level and element.

| Spell families | Mixture Fire / Water / Wind | MP | Effect |
|---|---|---|---|
| Breath, Sled, Brid, Rise, DeHeal, DeForth | Flame Sword / Blizzard Sword / Wind Cutter | 0.5 | Single-target melee mixture |
| Poison, Down | Heat Wave / Snow Wave / Thunder Wave | 0.75 | Melee plus ranged elemental hit, power 10 |
| Grave | Heat Wave / Snow Wave / Thunder Wave | 4 | Wave variant |
| Wall, Mirror | Burning Blade / Aqua Blade / Thunder Blade | 0.5 | Melee plus blind / second hit power 8 / paralysis |
| Rock | Fire Shot / Snow Shot / Gaia Shoot | 2 | Power 12; fire/wind line of 8 tiles, water all enemies in Koh’s current room |
| Blind, Bind, Sleep | Mt. Burn / Aqua Wheel / Earth Shaker | 4 | Power 16; fire 7x7 centered on Koh, water/wind current room |
| Dark Wave | Dark Wave | 8 | Defeats enemies in the 3x3 block immediately ahead. Native cost: `alternate_spell_mp_costs[spell]` (0x800DD8B4, DUNGEON.BIN file offset 1016148) is 32 for spells 46-48, shifted by 6 = 2048 raw units. |

Native alternate table (spell id 1..51): 2 for 1-12, 3 for 13-21, 8 for 22-24, 2 for 25-30, 16 for 31-39, 3 for 40-42, 16 for 43-45, 32 for 46-48, 0 for 49-51; mixture cost = value x 64 raw. Discrepancy: Wall/Mirror (spells 16-21) are 3 natively (0.75 MP) but 0.5 MP on the supplied chart; the chart value is still used.

Existing weapon, defense, spell-level and status calculation paths remain in use; the reference documents are not a claim that every direct-spell/fusion rule has been independently revalidated.

## Commands and AI

The Command Menu lists direct and mixture commands for each revealed learned spell (up to three), including the resulting mixture name and the source spell. Hidden species spells remain unavailable until revealed. An explicit selected spell is retained independently for red and blue collars and is consumed with the one-turn order.

**Owner-requested difference from the guide:** automatic Mix Magic picks uniformly among learned mix-capable spells affordable with the familiar’s current MP, rather than favoring the highest-level spell. An explicit command always wins over AI. Opening the menu does not roll or change this choice.

Any pending non-Mix command (attack, direct spell, move, wait, species ability or scout) blocks mixture execution for that familiar for the commanded turn, in either collar and with Mix Magic or Prefer Magic AI. The command is retained for its normal action phase, with no additional mixture MP cost. A Mix Magic command remains eligible; the familiar's persistent AI is unchanged.

Implementation: `TowerGameController.FamiliarSpellCommands.cs`, `InventoryMenu.cs`, `SpellPresentation.cs`, `FamiliarSpellLearning.cs`; pending command spell IDs clear with the turn’s pending orders.

## Validation (2026-11-30)

`Validation/SpellCommands/Validate.cs` passed learned-spell rows, explicit red/blue selections, 1,200 random choices (380/375/445), MP affordability, hidden-only Pulunpa and all 45 chart costs. `Effects.cs` passed 102 cases in the stopped Editor on 2026-12-18. All 48 variants ran through CastFamiliarMixForAttack in both manual (second slot over a melee spell) and automatic (one learned spell) mode, checking damage ledger targets, hit counts, MP and duplicate prevention. Six additional direct checks cover: centered fire radius3, line range8/no side hits, wind Wave two hits, Aqua Blade two hits, forward Dark Wave block and current-room Snow Shot. Direct Dark Wave protection was checked separately. Five FamiliarTurnSequenceTests passed in the connected Editor. No Play Mode, save or PlayerPrefs writes were used. Compilation and current Console have zero errors/warnings; no in-game visual review was performed.


Additional owner-supplied references: [Jjukil Fusion FAQ and AD Maths, with searchable index](References/README.md). Archived for consultation; importing these documents does not certify or change runtime mechanics.
