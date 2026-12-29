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
        private const int BossMaxDamagePercent = 34;
        private const string BossDefeatedKey = "tower2.boss_defeated.";

        private sealed class BossEncounter
        {
            public int Floor; // as shown in the second tower
            public int Level; // owner's balance; 0 = the floor plus BossLevelBonus
            public Vector2Int? Cell; // null = a random free tile
            public MonsterSpecies Species;
            public MonsterPaletteVariant Palette = MonsterPaletteVariant.Enemy; // Classic genus row
            public int[] ClassicPalette; // Classic colours by palette index, instead of a genus row
            public string HdPalette; // Redesigned colour table (Monsters/HD/<Name>_Lut_<HdPalette>)
            public bool AlternatingRest; // Custom boss cadence: act, rest, act; repeat every three player turns.
            public bool Spectral; // blue, see-through
            public int[] Growth; // attack, defence, agility, luck, MP, HP; null = the species' own
            public int Health; // final HP (may exceed a byte); 0 = three times the normal HP
            public int Attack, Defense, Mp; // fixed values; 0 = the level's own (MP above 255: see Guy)
            public int ExtraHealth, ExtraMp; // added on top (owner's balance); may pass a byte
            public int SpellOdds = 4; // one turn in this many tries one of Spells
            public int[] Spells; // null = the species' own
        }

        private static readonly BossEncounter[] SecondTowerBosses =
        {
            new() { Floor = 10, Level = 34, Species = MonsterSpecies.PULUNPA, Palette = MonsterPaletteVariant.Water, HdPalette = "blue" },
            // Requested floor-20 Golem: its HD palette comes from customPalettes.json Extra 7.
            new() { Floor = 20, Level = 38, Species = MonsterSpecies.GOLEM, HdPalette = "boss", AlternatingRest = true },
            // Requested floor-30 Garuda: use the Extra 9 palette created for its HD atlas.
            new() { Floor = 30, Level = 40, Species = MonsterSpecies.GARUDA, HdPalette = "extra9" },
            // Growth and spells read from "Azure Dreams (beldo).bin", species 56: DUNGEON.BIN 0xF871C = 05 4B 06 00 00 00 08
            // (the retail disc has 03 04 06 00 00 04 08) and spell slots 0x0D (Poison) and 0x2B (Grave) in
            // SLUS_006.14 0x40EB0. The base stats are the retail ones: 8 6 4 128 100 16.
            // Owner's balance (2026-12-25): fixed HP, attack and defence between the bosses of the 30th and the 50th; agility growth 14.
            new()
            {
                Floor = 40, Species = BeldoBossSpecies, Spectral = true, Health = 270, Attack = 72, Defense = 75,
                Growth = new[] { 5, 4, 14, 0, 0, 0 }, Spells = new[] { 0x0D, 0x2B }
            },
            // Heals itself and walks two tiles: TowerGameController.NyuelBoss.cs.
            new() { Floor = 50, Species = MonsterSpecies.NYUEL, HdPalette = "black", ClassicPalette = MonsterPalettes.NyuelBlack },
            // Their skills are in TowerGameController.BossAbilities.cs.
            new() { Floor = 60, Species = MonsterSpecies.MANOEVA, Palette = MonsterPaletteVariant.Fire, HdPalette = "boss" },
            new() { Floor = 70, Species = MonsterSpecies.IFRIT, HdPalette = "brown", ExtraMp = 250 },
            new() { Floor = 80, Species = MonsterSpecies.MANDARA, Palette = MonsterPaletteVariant.Water, HdPalette = "oleem_blue", ClassicPalette = MonsterPalettes.MandaraOleem, ExtraMp = 250 },
            new() { Floor = 90, Species = MonsterSpecies.SNOWMAN, Palette = MonsterPaletteVariant.Water, HdPalette = "white_blue", ExtraHealth = 60 },
            // Tao's Adventure (DS), only here: no egg, never on ordinary floors. TowerGameController.ChaosBoss.cs.
            new() { Floor = ChaosFloor, Species = MonsterSpecies.DOGURA_CHAOS, Health = 500, Mp = 700, Attack = 170, Defense = 150 },
            // Guy's ghost: TowerGameController.GuyBoss.cs. DeoWall, DeaMirror, Breath, LoGrave and LoBlind.
            new()
            {
                Floor = 100, Cell = RetailTowerFloor.GuyArenaCentre, Species = MonsterSpecies.GUY, Health = 700, Attack = 210, Defense = 215, Mp = 500, SpellOdds = 2,
                Spells = new[] { 18, 19, 1, 45, 33 }
            },
        };

        internal const int ChaosFloor = 95; // the only boss outside the tens

        /// <summary>Second tower floors 10, 20... 100 and Dogura Chaos's: no tremor and no forced ascent, however long Koh stays.</summary>
        private bool SecondTowerTenthFloor => InSecondTower && (SecondTowerFloorNumber % 10 == 0 || FindBoss(SecondTowerFloorNumber) != null);

        private bool _bossSeal;
        private BossEncounter _floorBoss;
        private int _floorBossTurnStart = -1;
        private SpriteRenderer _elevatorSeal;

        private bool IsBoss(ActorRecord actor)
        {
            if (actor == null) return false;
            if (_carriedMonster.Boss && _carriedMonster.Actor == actor) return true;
            if (_floorBoss == null) return false; // most floors: no list to search
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Boss && _creatures[i].Actor == actor) return true;
            return false;
        }

        /// <summary>Limits one damage instance against a boss to 34% of its maximum HP.</summary>
        private int CapBossDamage(int damage, ActorRecord target)
        {
            if (damage <= 0 || !IsBoss(target)) return damage;
            int cap = Mathf.Max(1, MonsterMaxHealth(target) * BossMaxDamagePercent / 100);
            return Mathf.Min(damage, cap);
        }

        /// <summary>Nobody leaves upwards until the floor's boss has been defeated once (saved flag), whatever else happens.</summary>
        private bool BossLocksElevator => _bossSeal && InSecondTower;

        private bool HasCustomBossCadence(ActorRecord actor) => _floorBoss?.AlternatingRest == true &&
            actor != null && actor.Species == (byte)_floorBoss.Species && IsBoss(actor);

        /// <summary>
        /// The floor-20 Golem acts on its first turn, rests on its second, then acts on its third.
        /// Anchoring this to its spawn turn gives act/rest/act, act/rest/act regardless of earlier floors.
        /// </summary>
        private bool BossRestsThisTurn(ActorRecord actor) => HasCustomBossCadence(actor) &&
            _floorBossTurnStart >= 0 && (_completedTowerTurns - _floorBossTurnStart) % 3 == 1;

        private bool BossOnFloor()
        {
            if (_carriedMonster.Boss) return true;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Boss) return true;
            return false;
        }

        /// <summary>The elevator refuses. Should the boss be missing for any reason, it comes back: the seal must be breakable.</summary>
        private void RefuseSealedElevator()
        {
            if (!BossOnFloor()) SpawnFloorBoss();
            _message = BossSealMessage;
        }

        private static int BossLevel(BossEncounter boss) => boss.Level > 0 ? boss.Level : Mathf.Min(99, boss.Floor + BossLevelBonus);

        private static BossEncounter FindBoss(int secondTowerFloor) =>
            secondTowerFloor == ChaosFloor && !GuestMonstersAppear ? null // seeded games keep their floors
            : System.Array.Find(SecondTowerBosses, boss => boss.Floor == secondTowerFloor);

        private void SpawnFloorBoss()
        {
            _bossSeal = false;
            _floorBoss = null;
            _snowBlue = _snowRed = null;
            _snowDefeats = 0;
            _floorBossTurnStart = -1;
            ResetChaosBoss();
            _bossMaxHealth.Clear();
            BossMpDivisor.Clear();
            if (!InSecondTower) return;
            var boss = FindBoss(SecondTowerFloorNumber);
            if (boss == null) return;
            _floorBoss = boss;
            _floorBossTurnStart = boss.AlternatingRest ? _completedTowerTurns : -1;
            _bossSeal = !TownSaveVariables.GetBool(BossDefeatedKey + SecondTowerFloorNumber);
            Vector2Int cell;
            if (boss.Cell is { } fixedCell && _towerFloorLayout?.Retail != null) cell = fixedCell;
            else if (!TryFindManagedCreatureCell(false, out cell) && !TryFindAnyBossCell(out cell)) return;
            if (boss.Species == MonsterSpecies.SNOWMAN)
            {
                if (!FindSnowTile(cell, out var other))
                {
                    // The first roll can land in a room with only one free tile.
                    var dungeon = _towerFloorLayout.Dungeon;
                    bool found = false;
                    for (int i = 0; i < dungeon.RoomCount; i++)
                    {
                        var room = dungeon.Rooms[i];
                        if (!FindSnowTile(new Vector2Int(room.X, room.Y), out cell) ||
                            !FindSnowTile(cell, out other)) continue;
                        found = true;
                        break;
                    }
                    if (!found) return;
                }
                _floorBossTurnStart = _completedTowerTurns;
                int level = SecondTowerFloorNumber + 1;
                _snowBlue = SpawnBossAt(boss, cell, level);
                _snowRed = SpawnBossAt(RedSnowman, other, level);
                return;
            }
            SpawnBossAt(boss, cell, BossLevel(boss));
        }

        // Every tenth floor must have its boss: any free walkable tile when no room tile is left.
        private bool TryFindAnyBossCell(out Vector2Int cell)
        {
            var open = _towerFloorLayout?.OpenCells;
            cell = default;
            if (open == null) return false;
            foreach (var candidate in open)
                if (candidate != _stairCell && candidate != _towerFloorLayout.StairsDownCell &&
                    CanGarudaBossTeleportTo(candidate, null)) { cell = candidate; return true; }
            return false;
        }

        private ActorRecord SpawnBossAt(BossEncounter boss, Vector2Int cell, int level)
        {
            SpawnManagedCreature(cell, boss.Species, levelOverride: level, allowSpawnSleep: false, paletteOverride: boss.Palette);
            var creature = _creatures[^1];
            creature.Boss = true;
            creature.Health = ApplyBossStats(creature.Actor, boss, level);
            if (creature.Health > creature.Actor.MaxHp) _bossMaxHealth[creature.Actor] = creature.Health; // beyond a byte
            _creatures[^1] = creature;
            if (boss.Species == MonsterSpecies.GUY) PrepareGuyBoss(creature.View);
            else if (boss.Species == MonsterSpecies.MANDARA) SpineVineView.Prewarm();
            var sprite = creature.View.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (sprite) sprite.BossDefeat = true;
            if (sprite && boss.HdPalette != null) sprite.SetHdVariant(boss.HdPalette);
            if (sprite && boss.ClassicPalette != null) sprite.SetClassicPalette(boss.ClassicPalette);
            if (sprite && boss.Spectral) sprite.SetSpectral();
            return creature.Actor;
        }

        // Owner (2026-12-18): boss attributes are not limited to 255. The record keeps one byte each, so the
        // rest goes to OverflowAttack/OverflowDefense (Core combat adds them), to _bossMaxHealth (HP) and to an
        // MP divisor (the boss holds MP / divisor and pays costs / divisor). Returns the real maximum HP.
        private int ApplyBossStats(ActorRecord actor, BossEncounter boss, int level)
        {
            bool known = TryGetLevelStats((int)boss.Species, level, out var stats);
            if (boss.Growth != null && UnitProfile((int)boss.Species) is { } unit && known)
            {
                stats.atk = stats.unboostedAttack = Leveling.BaseStatAt(0, unit.baseAtk, boss.Growth[0], level);
                stats.def = stats.unboostedDefense = Leveling.BaseStatAt(1, unit.baseDef, boss.Growth[1], level);
                stats.agility = Leveling.BaseStatAt(2, unit.baseAgility, boss.Growth[2], level);
                stats.luck = Leveling.BaseStatAt(3, unit.baseLuck, boss.Growth[3], level);
                stats.mp = stats.unboostedMp = Leveling.BaseStatAt(4, unit.baseMp, boss.Growth[4], level);
                stats.hp = stats.unboostedHp = Leveling.BaseStatAt(5, unit.baseHp, boss.Growth[5], level);
                ApplyFreshStats(actor, stats);
            }
            int attack = boss.Attack > 0 ? boss.Attack : known ? stats.atk : actor.CurrentAttack;
            int defense = boss.Defense > 0 ? boss.Defense : known ? stats.def : actor.CurrentDefense;
            int hp = (boss.Health > 0 ? boss.Health : (known ? stats.hp : actor.MaxHp) * BossHealthFactor) + boss.ExtraHealth;
            // Every boss has half as much MP again, plus ExtraMp.
            int mp = (boss.Mp > 0 ? boss.Mp : (known ? stats.mp : actor.MaxMp) * 3 / 2) + boss.ExtraMp;

            actor.CurrentAttack = actor.EffectiveAttack = actor.BaseAttack = AttributeByte(attack);
            actor.CurrentDefense = actor.EffectiveDefense = actor.BaseDefense = AttributeByte(defense);
            actor.OverflowAttack = Mathf.Max(0, attack - byte.MaxValue);
            actor.OverflowDefense = Mathf.Max(0, defense - byte.MaxValue);
            int divisor = Mathf.Max(1, (mp + byte.MaxValue - 1) / byte.MaxValue);
            if (divisor > 1) BossMpDivisor[actor] = divisor;
            actor.MaxMp = AttributeByte((mp + divisor - 1) / divisor);
            actor.CurrentMp = actor.MaxMp;
            actor.MaxHp = actor.Hp = AttributeByte(hp);
            return hp;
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
            if (_floorBoss?.Species == MonsterSpecies.SNOWMAN && ++_snowDefeats < 2) return null;
            _bossSeal = false;
            TownSaveVariables.SetBool(BossDefeatedKey + SecondTowerFloorNumber, true);
            TownSaveVariables.Save(); // once is enough, for good: it survives defeat, returning to town and quitting
            // The floor does not collapse while it is sealed: if that time has passed, warn again before it does.
            _floorStartTurn = Mathf.Max(_floorStartTurn, _completedTowerTurns - QuakeWarningTurn + 1);
            return T("The elevator is working again!", "O elevador voltou a funcionar!");
        }

        private string BossSealMessage => _floorBoss?.Species == MonsterSpecies.SNOWMAN
            ? T("Defeat both Snowmen to unseal the elevator.", "Derrote os dois Snowmen para liberar o elevador.")
            : T("A powerful monster has sealed the elevator. Defeat it to go on.",
            "Um monstro poderoso selou o elevador. Derrote-o para seguir.");

        private void AddBossFloorHint()
        {
            if (BossLocksElevator) _message = BossSealMessage;
        }

        private bool GuyResistsDebuff(ActorRecord actor)
        {
            if (!IsGuy(actor) || !IsBoss(actor)) return false;
            ShowBossImmunity(actor);
            return true;
        }

        private bool BossResistsStatus(ActorRecord actor, sbyte status, sbyte turns)
        {
            // Recruitment is hostile to an enemy, even though PLAYER_SIDE normally shows a benefit flash.
            if ((!IsBeneficialStatus(status) || status == StatusId.PLAYER_SIDE ||
                 (status == StatusId.SPEED && turns < 0)) && GuyResistsDebuff(actor)) return true;
            if (status is not (StatusId.FROG or StatusId.CONFUSION or StatusId.PARALYSIS) || !IsBoss(actor)) return false;
            ShowBossImmunity(actor);
            return true;
        }

        private void ShowBossImmunity(ActorRecord actor)
        {
            GuardFeedback(actor, true);
            string name = TowerCombatName(actor);
            _message = T($"{name} is immune.", $"{name} é imune.");
        }

        /// <summary>Roche, Oleem and the Holy Scroll drop at the boss's feet.</summary>
        private bool TryBossDeflectThrownItem(DungeonItemEntry item, ActorRecord target, Vector2Int impact)
        {
            bool deflected = (item.Kind == ItemKind.Fruit && item.Subtype is 7 or 9) ||
                (item.Kind == ItemKind.Scroll && item.Subtype == 1);
            deflected |= IsPortableElevator(item);
            bool storyBeldo = OnBeldoFloor && target?.Species == (byte)BeldoBossSpecies; // his finale needs him there
            if (!deflected || (!storyBeldo && !IsBoss(target))) return false;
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
            renderer.enabled = false; // an already unlocked floor has no release animation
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
                _bossRelease.Reset(_elevatorSeal);
                _elevatorSeal.enabled = true;
                _elevatorSeal.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.Sin(Time.time * 2.2f));
            }
            else if (_elevatorSeal && _elevatorSeal.enabled)
            {
                _bossRelease.Animate(_elevatorSeal, Time.time);
                _elevatorGlow.enabled = true;
                _elevatorBase.color = Color.white;
                _elevatorBase.transform.localScale = Vector3.one * (2f * ElevatorBlockHalfWidth);
            }
            return locked;
        }
    }
}
