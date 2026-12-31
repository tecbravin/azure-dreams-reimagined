using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using Species = AzureDreams.Core.MonsterSpecies;

namespace AzureDreamsReimagined
{
    // Monsters from Tao's Adventure: Curse of the Demon Seal (DS), a request of the owner; none of them is in the
    // PS1 game. Sprites: Tools/build_taos_sprites.py. Floors, stats, spell, price and genus colours are the remake's.
    public sealed partial class TowerGameController
    {
        /// <summary>Guest, floors where it lives and tower record that puts its egg in the monster shop.
        /// Append only: the second tower draws them by position.</summary>
        internal static readonly (MonsterSpecies Species, int First, int Last, int Shop)[] Guests =
        {
            (MonsterSpecies.BOWDER, 10, 13, 12),
            (MonsterSpecies.HOWHOOT, 26, 26, 26),
            (MonsterSpecies.CROAKKEL, 17, 19, 18),
            (MonsterSpecies.MADILLON, 7, 9, 8),
            (MonsterSpecies.KING_MADILLON, 16, 16, 16),
            (MonsterSpecies.LOUIE, 37, 37, 37),
            (MonsterSpecies.GONPHANTO, 29, 31, 30),
            (MonsterSpecies.DEMOROID, 22, 24, 23),
            (MonsterSpecies.MISSURE, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.BLOODY, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.CAPRAN, 12, 14, 13),
            (MonsterSpecies.GUNDAGAL, EvolutionOnly, EvolutionOnly, NotSold),
            (MonsterSpecies.GECOLA, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.LEOSTAR, EvolutionOnly, EvolutionOnly, NotSold),
            (MonsterSpecies.HEELAN, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.AGOIL, 14, 16, 15),
            (MonsterSpecies.UNIGON, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.METALBEE, 18, 20, 19),
            (MonsterSpecies.HOLIP, 34, 34, 34),
            (MonsterSpecies.DYNAMON, 32, 34, 33),
            (MonsterSpecies.HOOTKUN, 11, 13, 12),
            (MonsterSpecies.TI_WU, SecondTowerOnly, SecondTowerOnly, NotSold),
            (MonsterSpecies.METURTLE, SecondTowerOnly, SecondTowerOnly, NotSold),
        };

        private const int SecondTowerOnly = 0, EvolutionOnly = -1, NotSold = int.MaxValue;

        // Croakkel's trait (owner's request): cannot be turned into a frog. A bit no PS1 monster uses. Like the other
        // immunities, an active familiar shares it with Koh (HasActiveFamiliarImmunity).
        private const int FrogProofTalent = 0x00000200;

        /// <summary>A monster that lives in the tower and can be a familiar: the PS1 ones (1..45) and the guests.</summary>
        internal static bool IsTowerMonster(int species) =>
            species is >= 1 and <= (int)MonsterSpecies.MAXIMUM || IsGuestMonster(species);

        internal static bool IsGuestMonster(int species)
        {
            foreach (var guest in Guests)
                if ((int)guest.Species == species) return true;
            return false;
        }

        /// <summary>Guests met in the wild: all but the ones that only exist as an evolution.</summary>
        internal static readonly (MonsterSpecies Species, int First, int Last, int Shop)[] WildGuests =
            System.Array.FindAll(Guests, guest => guest.First != EvolutionOnly);

        // ----- Agoil and Metalbee: the remake's reading of their one-line DS descriptions. Holip: WalksTwoTiles. -----

        /// <summary>"For some reason, though, it hates to fight": a wild Agoil ignores everybody until it is hurt.</summary>
        private bool IsPeaceful(CreatureState creature) => creature.Actor.Species == (byte)MonsterSpecies.AGOIL &&
            !creature.Boss && creature.Health >= MonsterMaxHealth(creature.Actor);

        // ----- Hootkun: Crazy Glance. "Its glance can make the enemy's body go crazy." -----

        private const int GlanceRange = 3, GlanceMp = 10, GlanceLimit = 32;
        private const sbyte GlanceTurns = 4;

        private bool TryWildGlance(CreatureState creature, ActorRecord target, Vector2Int targetCell) =>
            target != null && !Combat.HasStatus(target, StatusId.CONFUSION) &&
            TryWildLine(creature, target, targetCell, GlanceRange, out var direction) &&
            QueueGlance(creature.Actor, creature.View, creature.Cell, direction, new SpeciesTarget(target, targetCell));

        private bool QueueGlance(ActorRecord owl, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            var victim = target.Actor;
            if (!QueueSpeciesAbility(owl, view, direction, GlanceMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (victim.Hp == 0) return;
                    string name = TowerCombatName(victim);
                    int luck = TargetLuck(victim);
                    _statusShruggedOff = false;
                    if (luck <= 0 || RollSpawnRange(luck) < GlanceLimit) Status(victim, StatusId.CONFUSION, GlanceTurns);
                    if (Combat.HasStatus(victim, StatusId.CONFUSION))
                        AddSpeciesMessage(T($"The glance drove {name} crazy!", $"O olhar deixou {name} maluco!"));
                    else if (!_statusShruggedOff) AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                })) return false;
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(from) + Vector3.up * 0.9f, To = CellPosition(target.Cell) + Vector3.up * (AssetMode.IsReimagined ? .3f : .8f), Family = 17,
                EnchantmentArt = AssetMode.IsReimagined ? Enchantment.Confuse : Enchantment.None,
                TargetArt = AssetMode.IsReimagined,
                Color = new Color(1f, 0.95f, 0.2f), Travel = 0.25f
            });
            return true;
        }

        private const int StingPercent = 25;
        private const sbyte StingTurns = 3;

        /// <summary>"Paralyzes enemies with poison stinger": a Metalbee's blow, wild or familiar.</summary>
        private void ResolveSting(ActorRecord target)
        {
            if (target.Hp == 0 || target == _playerActor && _testInvulnerable ||
                Combat.HasStatus(target, StatusId.PARALYSIS) || RollActorRange(100) >= StingPercent) return;
            Status(target, StatusId.PARALYSIS, StingTurns);
            if (!Combat.HasStatus(target, StatusId.PARALYSIS)) return; // immune or resisted
            string name = TowerCombatName(target);
            AddSpeciesMessage(T($"The stinger paralyzed {name}!", $"O ferrão paralisou {name}!"));
        }

        /// <summary>Guests stay out of seeded games: codes already shared keep the same floors.</summary>
        internal static bool GuestMonstersAppear => !SeedRules.HasSeed;
    }

    public static partial class TowerEncounterTable
    {
        private static Species[][] _guestFloors;

        // The floor's own species plus its guests, with the same chance as each of them.
        private static Species[] Pool(int floor)
        {
            var table = Floors[floor - 1];
            if (!TowerGameController.GuestMonstersAppear) return table;
            _guestFloors ??= new Species[Floors.Length][];
            ref var pool = ref _guestFloors[floor - 1];
            if (pool != null) return pool;
            var list = new List<Species>(table);
            foreach (var guest in TowerGameController.Guests)
                if (floor >= guest.First && floor <= guest.Last) list.Add(guest.Species);
            return pool = list.Count == table.Length ? table : list.ToArray();
        }
    }
}
