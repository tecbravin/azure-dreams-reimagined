using AzureDreams.Core;
using UnityEngine;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Second tower bosses (owner's rules, not in the original). A creature with CreatureState.Boss set:
    /// * has the stats of its floor + 3 levels and three times the HP (the record stores HP in a byte: max 255);
    /// * ignores the Dark Wave mixture, the Holy Bell and Go up / Go down traps;
    /// * cannot become a frog, confused or paralysed;
    /// * is not hit by the Roche Fruit or the Holy Scroll, which fall to the floor. The Oleem Fruit falls too:
    ///   it would remove the boss without defeating it.
    /// The elevator of a boss floor stays sealed until that boss has been defeated once; the boss keeps
    /// appearing on later visits, without the seal.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int BossLevelBonus = 3, BossHealthFactor = 3;
        private const string BossDefeatedKey = "tower2.boss_defeated.";

        private sealed class BossEncounter
        {
            public int Floor; // as shown in the second tower
            public MonsterSpecies Species;
            public MonsterPaletteVariant Palette = MonsterPaletteVariant.Enemy; // Classic genus row
            public string HdPalette; // Redesigned colour table (Monsters/HD/<Name>_Lut_<HdPalette>)
            public bool Spectral; // blue, see-through
            public int[] Growth; // attack, defence, agility, luck, MP, HP; null = the species' own
            public int Health; // final HP; 0 = three times the normal HP
            public int[] Spells; // null = the species' own
        }

        private static readonly BossEncounter[] SecondTowerBosses =
        {
            new() { Floor = 10, Species = MonsterSpecies.PULUNPA, Palette = MonsterPaletteVariant.Water, HdPalette = "blue" },
            // Growth and spells read from "Azure Dreams (beldo).bin", species 56: DUNGEON.BIN 0xF871C = 05 4B 06 00 00 00 08
            // (the retail disc has 03 04 06 00 00 04 08) and spell slots 0x0D (Poison) and 0x2B (Grave) in
            // SLUS_006.14 0x40EB0. The base stats are the retail ones: 8 6 4 128 100 16.
            // Owner's balance: defence keeps the retail growth (4, not the 75 of that disc) and HP is fixed at 120.
            new()
            {
                Floor = 40, Species = BeldoBossSpecies, Spectral = true, Health = 120,
                Growth = new[] { 5, 4, 6, 0, 0, 0 }, Spells = new[] { 0x0D, 0x2B }
            },
        };

        /// <summary>Second tower floors 10, 20... 100: no tremor and no forced ascent, however long Koh stays.</summary>
        private bool SecondTowerTenthFloor => InSecondTower && SecondTowerFloorNumber % 10 == 0;

        private bool _bossSeal;
        private BossEncounter _floorBoss;
        private SpriteRenderer _elevatorSeal;

        private bool IsBoss(ActorRecord actor)
        {
            if (actor == null) return false;
            if (_carriedMonster.Boss && _carriedMonster.Actor == actor) return true;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Boss && _creatures[i].Actor == actor) return true;
            return false;
        }

        /// <summary>Sealed only while the boss is really on the floor, so a missing boss can never trap Koh.</summary>
        private bool BossLocksElevator
        {
            get
            {
                if (!_bossSeal || !InSecondTower) return false;
                if (_carriedMonster.Boss) return true;
                for (int i = 0; i < _creatures.Count; i++)
                    if (_creatures[i].Boss) return true;
                return false;
            }
        }

        private static BossEncounter FindBoss(int secondTowerFloor) =>
            System.Array.Find(SecondTowerBosses, boss => boss.Floor == secondTowerFloor);

        private void SpawnFloorBoss()
        {
            _bossSeal = false;
            _floorBoss = null;
            if (!InSecondTower) return;
            var boss = FindBoss(SecondTowerFloorNumber);
            if (boss == null || !TryFindManagedCreatureCell(false, out var cell)) return;
            int level = Mathf.Min(99, SecondTowerFloorNumber + BossLevelBonus);
            SpawnManagedCreature(cell, boss.Species, levelOverride: level, allowSpawnSleep: false, paletteOverride: boss.Palette);
            var creature = _creatures[^1];
            creature.Boss = true;
            ApplyBossStats(creature.Actor, boss, level);
            creature.Health = creature.Actor.MaxHp;
            _creatures[^1] = creature;
            var sprite = creature.View.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (sprite && boss.HdPalette != null) sprite.SetHdVariant(boss.HdPalette);
            if (sprite && boss.Spectral) sprite.SetSpectral();
            _floorBoss = boss;
            _bossSeal = !TownSaveVariables.GetBool(BossDefeatedKey + SecondTowerFloorNumber);
        }

        private void ApplyBossStats(ActorRecord actor, BossEncounter boss, int level)
        {
            if (boss.Growth != null && UnitProfile((int)boss.Species) is { } unit && TryGetLevelStats((int)boss.Species, level, out var stats))
            {
                stats.atk = stats.unboostedAttack = Leveling.BaseStatAt(0, unit.baseAtk, boss.Growth[0], level);
                stats.def = stats.unboostedDefense = Leveling.BaseStatAt(1, unit.baseDef, boss.Growth[1], level);
                stats.agility = Leveling.BaseStatAt(2, unit.baseAgility, boss.Growth[2], level);
                stats.luck = Leveling.BaseStatAt(3, unit.baseLuck, boss.Growth[3], level);
                stats.mp = stats.unboostedMp = Leveling.BaseStatAt(4, unit.baseMp, boss.Growth[4], level);
                stats.hp = stats.unboostedHp = Leveling.BaseStatAt(5, unit.baseHp, boss.Growth[5], level);
                ApplyFreshStats(actor, stats);
            }
            actor.MaxHp = actor.Hp = AttributeByte(boss.Health > 0 ? boss.Health : actor.MaxHp * BossHealthFactor);
        }

        /// <summary>One of the boss's own spells, or 0 when it has none of its own.</summary>
        private int BossSpell(ActorRecord actor)
        {
            var spells = _floorBoss?.Spells;
            return spells == null || !IsBoss(actor) ? 0 : spells[RollActorRange(spells.Length)];
        }

        /// <summary>Called when a boss falls, whoever dealt the last blow. Returns the log line.</summary>
        private string RecordBossDefeat()
        {
            if (!_bossSeal || !InSecondTower) return null;
            _bossSeal = false;
            TownSaveVariables.SetBool(BossDefeatedKey + SecondTowerFloorNumber, true);
            // The floor does not collapse while it is sealed: if that time has passed, warn again before it does.
            _floorStartTurn = Mathf.Max(_floorStartTurn, _completedTowerTurns - QuakeWarningTurn + 1);
            return T("The elevator is working again!", "O elevador voltou a funcionar!");
        }

        private string BossSealMessage => T("A powerful monster has sealed the elevator. Defeat it to go on.",
            "Um monstro poderoso selou o elevador. Derrote-o para seguir.");

        private void AddBossFloorHint()
        {
            if (BossLocksElevator) _message = BossSealMessage;
        }

        private bool BossResistsStatus(ActorRecord actor, sbyte status)
        {
            if (status is not (StatusId.FROG or StatusId.CONFUSION or StatusId.PARALYSIS) || !IsBoss(actor)) return false;
            ShowBossImmunity(actor);
            return true;
        }

        private void ShowBossImmunity(ActorRecord actor)
        {
            string name = TowerCombatName(actor);
            _message = T($"{name} is immune.", $"{name} é imune.");
        }

        /// <summary>Roche, Oleem and the Holy Scroll drop at the boss's feet.</summary>
        private bool TryBossDeflectThrownItem(DungeonItemEntry item, ActorRecord target, Vector2Int impact)
        {
            bool deflected = (item.Kind == ItemKind.Fruit && item.Subtype is 7 or 9) ||
                (item.Kind == ItemKind.Scroll && item.Subtype == 1);
            if (!deflected || item.Kind is not (ItemKind.Fruit or ItemKind.Scroll) || !IsBoss(target)) return false;
            DropItemNear(impact, item);
            string name = TowerCombatName(target), thrown = InventoryItemName(item);
            _message = T($"{thrown} has no effect on {name} and falls to the floor.",
                $"{thrown} não tem efeito em {name} e cai no chão.");
            return true;
        }

        private bool BossIgnoresTrap(Vector2Int cell, ActorRecord actor) =>
            TrapAt(cell) is { Effect: TowerTrapEffect.GoUp or TowerTrapEffect.GoDown } && IsBoss(actor);

        /// <summary>The Seal trap glyph that wraps an elevator's dead core.</summary>
        private SpriteRenderer CreateElevatorSeal(Transform root, string name)
        {
            var seal = new GameObject(name);
            seal.transform.SetParent(root, false);
            seal.transform.localPosition = Vector3.up * 0.024f;
            seal.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = seal.AddComponent<SpriteRenderer>();
            renderer.sprite = TrapSprite(TowerTrapEffect.Seal);
            renderer.sortingOrder = 0;
            if (renderer.sprite)
                seal.transform.localScale = Vector3.one * (2f * ElevatorBlockHalfWidth * 1.08f / renderer.sprite.bounds.size.x);
            return renderer;
        }

        /// <summary>Grey, lifeless core under a pulsing seal while the boss stands. True while sealed.</summary>
        private bool PresentBossElevatorSeal()
        {
            bool locked = BossLocksElevator;
            if (locked)
            {
                if (!_elevatorSeal) _elevatorSeal = CreateElevatorSeal(_elevatorBase.transform.parent, "Elevator boss seal");
                _elevatorBase.sprite = _elevatorFrames[0];
                _elevatorBase.color = new Color(0.42f, 0.42f, 0.45f, 1f);
                _elevatorBase.transform.localScale = Vector3.one * (2f * ElevatorBlockHalfWidth * 0.62f);
                _elevatorGlow.enabled = false;
                _elevatorSeal.enabled = true;
                _elevatorSeal.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.Sin(Time.time * 2.2f));
            }
            else if (_elevatorSeal && _elevatorSeal.enabled)
            {
                _elevatorSeal.enabled = false;
                _elevatorGlow.enabled = true;
                _elevatorBase.color = Color.white;
                _elevatorBase.transform.localScale = Vector3.one * (2f * ElevatorBlockHalfWidth);
            }
            return locked;
        }
    }
}
