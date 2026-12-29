using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// What each Seeding option does in the game (menu: SeedMenu, rules and codes: SeedRules). With no seed every
    /// helper returns the ordinary value and draws nothing from the run's random numbers.
    /// The species and spell lists below decide what a shared code means: see the note on SeedOption before changing them.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static SeedRules Seed => SeedRules.Active;
        private static bool SeedSurvival => SeedRules.Active.Is(SeedOption.Survival);
        private bool SeedSurvivalHall => SeedSurvival && _floor == 1;

        // ------------------------------------------------------------------ start of the game
        /// <summary>Once per game, right after the prologue: gold, collar and items.</summary>
        private void ApplySeedStart()
        {
            if (!SeedRules.HasSeed || TownSaveVariables.GetBool(SeedRules.AppliedKey)) return;
            TownSaveVariables.SetBool(SeedRules.AppliedKey, true);
            if (Seed.Is(SeedOption.BlueCollar)) TownSaveVariables.SetBool(BlueCollarKey, true);
            GrantSeedGoods();
            PersistTownProgress();
        }

        private void GrantSeedGoods()
        {
            _gold += Seed[SeedOption.Gold];
            // One bag slot is left for the familiar that joins at the gate.
            for (int i = 0; i < Seed.Items.Count; i++)
            {
                var item = CreateSeedItem(Seed.Items[i].Kind, Seed.Items[i].Id, i);
                bool fits = _townInventory.TotalItems + FamiliarInventoryCount + 1 < Inventory.SlotCapacity;
                (fits ? _townInventory : _townStorage).AddDungeonItem(item);
            }
        }

        /// <summary>A known, uncursed item: what the shops sell, with a useful number of charges.</summary>
        internal static DungeonItemEntry CreateSeedItem(byte kind, byte id, int index) => kind switch
        {
            ItemKind.Herb => new DungeonItemEntry(id, kind, (sbyte)(id is BundledHerbsSubtype or TowerBundledHerbsSubtype ? 100 : 20), 0),
            ItemKind.Ball => new DungeonItemEntry(id, kind, (sbyte)(id == 17 ? 1 : 7), 0),
            MonsterEgg.Kind => MonsterEgg.Encode((byte)EggForm(id), index & 7, identified: true, heat: 50),
            _ => ItemSystem.CreateFloorItem(Inventory.CurrentSubtype(kind, id), kind, 0)
        };

        // ------------------------------------------------------------------ starting familiar
        private static int StarterSpecies => SeedMenuStarter(Seed);
        private static int SeedMenuStarter(SeedRules rules) => SeedStarterSpecies(rules);
        private static bool StarterIsKewne => StarterSpecies == (int)MonsterSpecies.KEWNE;
        private string StarterName => StarterIsKewne ? "Kewne" : FindEggSpecies(StarterSpecies)?.name ?? "Kewne";
        private GameObject StarterPrefab => StarterIsKewne ? _kewnePrefab : HatchedFamiliarPrefab(StarterSpecies);
        private MonsterPaletteVariant StarterPalette => MonsterPalettes.ForElement(StarterElement(Seed, StarterSpecies, NativeElementOf(StarterSpecies)));

        private int NativeElementOf(int species) => UnitProfile(species)?.nativeElement ?? 0;

        /// <summary>Element.Fire/Water/Wind, or the species' own.</summary>
        internal static int StarterElement(SeedRules rules, int species, int native)
        {
            int rule = rules[SeedOption.StarterElement];
            switch (rule)
            {
                case 1 or 2 or 3: return 1 << rule - 1;
                case 4: return 1 << rules.Pick(3, SeedSalt.StarterElement);
                case 5:
                    // "Atypical": one of the elements that are not its own (Hikewne has none: any of the three).
                    int options = native is 1 or 2 or 4 ? 2 : 3, pick = rules.Pick(options, SeedSalt.StarterElement, 5);
                    for (int bit = 1; bit <= 4; bit <<= 1)
                        if (bit != native && pick-- == 0) return bit;
                    return native;
                default: return native;
            }
        }

        /// <summary>The seed's starter as a level 1 familiar; null in a game without a seed.</summary>
        private BagFamiliar CreateSeedStarter(string nickname)
        {
            if (!SeedRules.HasSeed) return null;
            int species = StarterSpecies;
            var definition = StarterIsKewne ? _kewneDefinition : EggFamiliarDefinition(species);
            if (!definition) return null;
            var actor = new ActorRecord { Species = (byte)species };
            if (TryGetLevelStats(species, 1, out var stats)) ApplyFreshStats(actor, stats);
            int element = StarterElement(Seed, species, NativeElementOf(species));
            if (element != NativeElementOf(species)) actor.Flags14 = (actor.Flags14 & ~7) | element;
            return new BagFamiliar { Definition = definition, Actor = actor, Species = StarterIsKewne ? 0 : species, Nickname = nickname };
        }

        /// <summary>The two entrances without the talk at the gate. False = the ordinary Kewne joins.</summary>
        private bool JoinSeedStarter()
        {
            var starter = CreateSeedStarter(StarterName);
            if (starter == null) return false;
            _familiarActor = starter.Actor;
            _familiarDefinition = starter.Definition;
            _hatchedSpecies = starter.Species;
            _familiarHealth = _familiarActor.Hp;
            _familiarDefeated = _familiarWaiting = false;
            return true;
        }

        // ------------------------------------------------------------------ elements
        /// <summary>Koh's element as a bit (0 in the ordinary game).</summary>
        private static int KohElement => Seed[SeedOption.KohElement] switch
        {
            0 => 0, 4 => 1 << Seed.Pick(3, SeedSalt.KohElement), var element => 1 << element - 1
        };

        /// <summary>A mixture's area damage also carries Koh's element and his weapon's (sword hits already add them).</summary>
        private int MixtureElements(int element) =>
            KohElement == 0 || element == 0 ? element : element | KohElement | GearElement(CombatGear(_playerActor, false));

        /// <summary>The element a newly spawned enemy gets, or 0 to keep the species' own.</summary>
        private int RollSeedElement(int species) => Seed[SeedOption.EnemyElements] switch
        {
            0 => 0, 1 => 1 << Seed.Pick(3, SeedSalt.Elements, species), _ => 1 << RollSpawnRange(3)
        };

        /// <summary>Element of a wild monster's spells: its own, unless the seed keeps or draws one for the species.</summary>
        private int WildSpellElement(ActorRecord actor) => FloorGenus != 0 ? UnitElement(actor) : Seed[SeedOption.EnemyElements] switch
        {
            2 when CreatureIndexOf(actor) >= 0 => NativeElementOf(actor.Species),
            3 when CreatureIndexOf(actor) >= 0 => 1 << Seed.Pick(3, SeedSalt.SpellElements, actor.Species),
            _ => UnitElement(actor)
        };

        // ------------------------------------------------------------------ spells
        // First spell of each family some species has (unit_progression.json).
        private static readonly int[] SeedSpellPool = { 1, 4, 7, 10, 13, 17, 20, 23, 26, 29, 33, 36, 39, 42, 45 };

        private static int SeedSpell(int spell, int species, bool hidden) => spell > 0 && Seed.Is(SeedOption.RandomSpells)
            ? SeedSpellPool[Seed.Pick(SeedSpellPool.Length, SeedSalt.Spells, species, hidden ? 1 : 0)] : spell;

        /// <summary>The spell a species knows from the start (its hidden one when the seed awakens it).</summary>
        private int SpeciesSpell(int species)
        {
            int spell = SeedSpell(UnitProfile(species)?.nativeSpellId ?? 0, species, false);
            return spell <= 0 && SpellsAwakened(species) ? SpeciesHiddenSpell(species) : spell;
        }

        private int SpeciesHiddenSpell(int species) => SeedSpell(UnitProfile(species)?.hiddenSpellId ?? 0, species, true);

        private static bool SpellsAwakened(int species) => Seed[SeedOption.DormantSpells] switch
        {
            1 => species == StarterSpecies, 2 => true, _ => false
        };

        // ------------------------------------------------------------------ enemies
        // Evolved forms and the monsters of the last ten floors.
        internal static bool IsMajorThreat(MonsterSpecies species) => species is
            MonsterSpecies.DRAGON or MonsterSpecies.IFRIT or MonsterSpecies.GRINEUT or MonsterSpecies.SABER or
            MonsterSpecies.ASHRA or MonsterSpecies.BATTNEL or MonsterSpecies.DEATH or MonsterSpecies.UNIVERN or
            MonsterSpecies.METAL or MonsterSpecies.KILLER or MonsterSpecies.GLACIER or MonsterSpecies.TYRANT or
            MonsterSpecies.GOLEM or MonsterSpecies.MAXIMUM;

        // Heal (family 8) and Forth (9): the spells TryMonsterSelfHeal casts.
        private bool HealsItself(int species) => SpellFamily(SpeciesSpell(species)) is 8 or 9;

        private MonsterSpecies[] _seedFloorSpecies;
        private int _seedFloorSpeciesFloor = -1;
        private SeedRules _seedFloorSpeciesRules;

        /// <summary>Monsters of a first-tower floor: the game's table, or the seed's four (Barongs stay where they were).</summary>
        private MonsterSpecies[] FirstTowerSpecies(int floor)
        {
            var table = TowerEncounterTable.FloorSpecies(floor);
            if (table.Length == 0 || !Seed.Is(SeedOption.RandomMonsters)) return table;
            if (_seedFloorSpeciesFloor == floor && ReferenceEquals(_seedFloorSpeciesRules, Seed)) return _seedFloorSpecies;
            const int first = (int)MonsterSpecies.DRAGON, last = (int)MonsterSpecies.MAXIMUM;
            var picked = new List<MonsterSpecies>(4);
            if (Array.IndexOf(table, MonsterSpecies.BARONG) >= 0) picked.Add(MonsterSpecies.BARONG);
            for (int attempt = 0; picked.Count < 4 && attempt < 400; attempt++)
            {
                var species = (MonsterSpecies)(first + Seed.Pick(last - first + 1, SeedSalt.Monsters, floor, attempt));
                if (species == MonsterSpecies.BARONG || picked.Contains(species) ||
                    floor < 4 && IsMajorThreat(species) || floor < 6 && HealsItself((int)species)) continue;
                picked.Add(species);
            }
            _seedFloorSpeciesFloor = floor;
            _seedFloorSpeciesRules = Seed;
            return _seedFloorSpecies = picked.ToArray();
        }

        /// <summary>The first tower's levels follow the floor up to 30; a major threat comes a quarter lower.</summary>
        internal static int SeedMonsterLevel(int floor, MonsterSpecies species)
        {
            int level = Mathf.Clamp(floor, 1, 30);
            return IsMajorThreat(species) ? Mathf.Max(1, Mathf.RoundToInt(level * .75f)) : level;
        }

        private int? RandomMonsterLevel(MonsterSpecies species) =>
            !InSecondTower && Seed.Is(SeedOption.RandomMonsters) ? SeedMonsterLevel(_floor, species) : null;

        private static float SeedRateFactor(int rate) => rate switch { 1 => 0f, 2 => .5f, 4 => 1.5f, 5 => 2f, _ => 1f };
        // Monsters are never switched off: the lowest rate is a third.
        private static float SeedMonsterFactor => Seed[SeedOption.MonsterRate] is var rate && rate == 1 ? .34f : SeedRateFactor(rate);

        private static int ScaleMonsterCount(int count) => SeedMonsterFactor is var factor && factor == 1f
            ? count : Mathf.Max(1, Mathf.RoundToInt(count * factor));

        private static int ScaleSpawnInterval(int turns) => SeedMonsterFactor is var factor && factor == 1f
            ? turns : Mathf.Max(4, Mathf.RoundToInt(turns / factor));

        /// <summary>Tutorial floor's enemy, or the one waiting near the entrance when the tutorial was skipped.</summary>
        private static MonsterSpecies TutorialEnemy => Seed.Is(SeedOption.BarongFirstFloor) ? MonsterSpecies.BARONG : MonsterSpecies.PULUNPA;

        private void PlaceEntranceBarong()
        {
            if (!Seed.Is(SeedOption.BarongFirstFloor) || _floor != 1 || InTowerTutorial || !_starterJoinedThisRun || SeedSurvivalHall) return;
            Vector2Int? best = null;
            int bestDistance = int.MaxValue;
            foreach (var cell in _towerFloorLayout.OpenCells)
            {
                int distance = TileDistance(cell, _playerCell);
                // Past Koh's three steps into the tower, in the open.
                if (distance < 7 || distance >= bestDistance || cell == _stairCell || CreatureAt(cell) >= 0 ||
                    _familiar && cell == _familiarCell || _towerItemTraps.GetItemAt(cell) != null ||
                    _towerFloorLayout.Dungeon.Grid[cell.y, cell.x] != DungeonGenerator.TileType.Floor) continue;
                best = cell;
                bestDistance = distance;
            }
            if (best.HasValue) SpawnManagedCreature(best.Value, MonsterSpecies.BARONG, levelOverride: 1, allowSpawnSleep: false);
        }

        // ------------------------------------------------------------------ enemy levels with time
        private float _seedTowerSeconds;
        private int _seedLevelsGiven;

        private int SeedLevelBonus => Seed[SeedOption.LevelMinutes] is var minutes && minutes > 0
            ? (int)(_seedTowerSeconds / (minutes * 60f)) : 0;

        // Levels already announced: a monster spawned in the middle of a turn must not get the next one twice.
        private int SeedLevelsGiven => Seed[SeedOption.LevelMinutes] > 0 ? _seedLevelsGiven : 0;

        private void ResetSeedClock(float seconds = 0f)
        {
            _seedTowerSeconds = Mathf.Max(0f, seconds);
            _seedLevelsGiven = SeedLevelBonus;
        }

        /// <summary>LateUpdate. Time runs only while Koh is inside the tower and the game is not in the options.</summary>
        private void TickSeedClock(float seconds)
        {
            if (Seed[SeedOption.LevelMinutes] == 0 || _area != Area.Tower || _settingsOpen || _applicationUnfocused ||
                _towerRun?.CurrentState != TowerRunManager.State.InTower) return;
            _seedTowerSeconds += Mathf.Min(seconds, .5f);
            // Levels change between turns, never in the middle of one.
            if (SeedLevelBonus <= _seedLevelsGiven || _turnBusy || _towerArrivalPlaying || _elevatorAscending) return;
            int levels = SeedLevelBonus - _seedLevelsGiven;
            _seedLevelsGiven = SeedLevelBonus;
            if (RaiseWildLevels(levels)) _message = FileText("Time passes, and the monsters grow stronger.", "O tempo passa e os monstros ficam mais fortes.",
                "Pasa el tiempo y los monstruos se fortalecen.", "Die Zeit vergeht, und die Monster werden stärker.", "Le temps passe et les monstres se renforcent.");
        }

        private bool RaiseWildLevels(int levels)
        {
            bool raised = false;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Boss || creature.Health <= 0 || creature.Actor.Level >= HighestActorLevel ||
                    !IsTowerMonster(creature.Actor.Species) || creature.Actor == _fallenKewneActor) continue;
                int health = creature.Health;
                SetActorLevel(creature.Actor, creature.Actor.Level + levels, ref health);
                creature.Health = health;
                creature.Actor.Hp = StatByte(health);
                _creatures[i] = creature;
                raised = true;
            }
            return raised;
        }

        // ------------------------------------------------------------------ eggs and starting items
        // Hikewne only comes from the end of the story.
        private static int SeedEggSpecies(SeedSalt salt, int a, int b)
        {
            const int first = (int)MonsterSpecies.KEWNE, last = (int)MonsterSpecies.MAXIMUM;
            return EggForm(first + Seed.Pick(last - first + 1, salt, a, b)); // evolved monsters have no egg: the first form comes
        }

        /// <summary>The egg table of a floor, with the seed's species in place of the game's.</summary>
        private int SeedFloorEgg(int species, int choice) =>
            Seed.Is(SeedOption.RandomEggs) ? SeedEggSpecies(SeedSalt.Eggs, _floor, choice) : species;

        private static readonly byte[] SeedStarterSwords = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, SeedStarterWands = { 1, 3, 4, 5, 6, 7, 8, 9, 11 },
            SeedStarterShields = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, SeedStarterBalls = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13, 14, 17 };

        /// <summary>Weapon, shield, ball and egg of the tutorial floor (0..3), or null for the usual one.</summary>
        internal static DungeonItemEntry SeedStarterItem(int slot)
        {
            if (!Seed.Is(SeedOption.RandomStarterItems)) return null;
            byte One(byte[] list) => list[Seed.Pick(list.Length, SeedSalt.StarterItems, slot)];
            switch (slot)
            {
                case 0:
                    bool wand = Seed.Pick(3, SeedSalt.StarterItems, 9) == 0;
                    return TowerItemTrapManager.CreateTowerEquipment(wand ? ItemKind.Wand : ItemKind.Sword, One(wand ? SeedStarterWands : SeedStarterSwords), roll: 184);
                case 1: return TowerItemTrapManager.CreateTowerEquipment(ItemKind.Shield, One(SeedStarterShields), roll: 184);
                case 2: return CreateSeedItem(ItemKind.Ball, One(SeedStarterBalls), 0);
                default:
                    return MonsterEgg.Encode((byte)SeedEggSpecies(SeedSalt.StarterItems, 3, 0),
                        color: Seed.Pick(8, SeedSalt.StarterItems, 4), identified: false, heat: 80);
            }
        }

        // ------------------------------------------------------------------ survival
        // kind, id, how many. 60 items: the floor holds 64, and up to four belong to the story.
        private static readonly (byte Kind, byte Id, int Count)[] SurvivalStock =
        {
            (ItemKind.Sword, 4, 1), (ItemKind.Sword, 5, 1), (ItemKind.Sword, 6, 1), (ItemKind.Sword, 7, 1),
            (ItemKind.Wand, 1, 1), (ItemKind.Wand, 6, 1), (ItemKind.Wand, 7, 1), (ItemKind.Wand, 8, 1),
            (ItemKind.Shield, 4, 1), (ItemKind.Shield, 5, 1), (ItemKind.Shield, 6, 1), (ItemKind.Shield, 8, 1),
            (ItemKind.Shield, 9, 1), (ItemKind.Shield, 10, 1),
            (ItemKind.Ball, 1, 1), (ItemKind.Ball, 3, 1), (ItemKind.Ball, 4, 1), (ItemKind.Ball, 6, 1), (ItemKind.Ball, 7, 1),
            (ItemKind.Ball, 9, 1), (ItemKind.Ball, 12, 1), (ItemKind.Ball, 17, 1),
            (ItemKind.Herb, 1, 5), (ItemKind.Herb, 2, 1), (ItemKind.Herb, 4, 1), (ItemKind.Herb, 5, 2), (ItemKind.Herb, 16, 1),
            (ItemKind.Fruit, 1, 3), (ItemKind.Fruit, 2, 2), (ItemKind.Fruit, 3, 1), (ItemKind.Fruit, 4, 1), (ItemKind.Fruit, 6, 1),
            (ItemKind.Scroll, 1, 1), (ItemKind.Scroll, 3, 1), (ItemKind.Scroll, 4, 2), (ItemKind.Scroll, 5, 1),
            (ItemKind.Crystal, 1, 1), (ItemKind.Crystal, 2, 2), (ItemKind.Crystal, 3, 2),
            (9, 1, 1), (9, 5, 1), (8, 1, 1), (10, 1, 1), (10, 2, 1), (10, 3, 1)
        };

        private void PlaceSurvivalItems()
        {
            var cells = new List<Vector2Int>();
            var hall = RetailTowerFloor.SurvivalHall;
            // Every other tile, so there is always a way between two items.
            for (int y = hall.y; y < hall.yMax; y++)
            for (int x = hall.x; x < hall.xMax; x++)
            {
                var cell = new Vector2Int(x, y);
                if ((x + y) % 2 != 0 || TileDistance(cell, _towerFloorLayout.StairsUpCell) < 2 ||
                    TileDistance(cell, RetailTowerFloor.SurvivalDoor) < 3 || !_towerFloorLayout.IsWalkable(x, y)) continue;
                cells.Add(cell);
            }
            void Place(DungeonItemEntry item)
            {
                if (cells.Count == 0) return;
                int index = RollSpawnRange(cells.Count);
                _towerItemTraps.TryPlaceItem(cells[index], item);
                cells.RemoveAt(index);
            }
            // Later floors hold nothing: the story's items wait here while they are needed.
            var flags = TownRetailScriptFlags.CreatePersistent();
            if (!HasBlueCollar) Place(new DungeonItemEntry(ItemSystem.Id.BlueCollar, CollarKind, 0, 0));
            if (ShouldPlaceGurusOilPot()) Place(new DungeonItemEntry(GurusOilPotId, QuestItemKind, 0, 0));
            if (!flags.IsFlagSet(TavernQuestCompleteFlag) && !OwnsTowerQuestItem(BlueCapeId)) Place(new DungeonItemEntry(BlueCapeId, QuestItemKind, 0, 0));
            if (TownSaveVariables.GetInt(StoryPrefix + "cherrl.stage") >= CherrlHerbAvailable && !TownSaveVariables.GetBool(CherrlHealingQuestCompleted) &&
                !OwnsTowerQuestItem(ItemSystem.Id.HealingHerb, ItemKind.Herb))
                Place(ItemSystem.CreateFloorItem(ItemSystem.Id.HealingHerb, ItemKind.Herb, 0));
            foreach (var stock in SurvivalStock)
                for (int i = 0; i < stock.Count; i++) Place(CreateSeedItem(stock.Kind, stock.Id, i));
            byte[] eggs = { 0, 1, 2 };
            foreach (byte egg in eggs) Place(MonsterEgg.CreateTowerSpawn((byte)SeedEggSpecies(SeedSalt.Survival, TownSaveVariables.GetInt(SeedRules.VisitsKey), egg),
                identified: true, color: RollSpawnRange(8), heat: 60));
        }

        // ------------------------------------------------------------------ portable elevator
        internal static bool IsPortableElevator(DungeonItemEntry item) => item?.Kind == CollarKind && item.Subtype == PortableElevatorSubtype;

        private bool CanUsePortableElevator => _area == Area.Tower && CanAscendFromFloor && !BossLocksElevator && !InTowerTutorial &&
            !IsCaptured(_playerActor);

        private void UsePortableElevator()
        {
            PlayTrapSound("614", CellPosition(_playerCell));
            SpawnFx(_fxMagic, CellPosition(_playerCell));
            _trapAnimationSpeed = TowerAnimationSpeed;
            _trapGoUp = true; // the same way up as the trap, at the end of this turn
        }

        private void CountCarriedElevators()
        {
            int count = 0;
            if (_runInventory != null)
                foreach (var item in _runInventory.DungeonItems)
                    if (IsPortableElevator(item)) count++;
            SecondTowerItems.CarriedElevators = count;
        }

        // ------------------------------------------------------------------ lifting
        // Bosses, story duellists and obstacles stay where they are.
        private bool SeedAllowsHandling(ActorRecord actor) => Seed.Is(SeedOption.AllLiftable) && !IsBoss(actor) &&
            (actor.Species is > 0 and <= (byte)MonsterSpecies.FROG || IsGuestMonster(actor.Species));

        // ------------------------------------------------------------------ traps
        internal static SeedOption TrapOption(TowerTrapEffect effect)
        {
            for (var option = SeedOption.TrapWarp; option < SeedOption.MonsterDen; option++)
                if (SeedTrapEffect(option) == effect) return option;
            return SeedOption.TrapCrack;
        }

        /// <summary>0 = off, then 1 (less), 2 (average), 4 (more).</summary>
        internal static int TrapWeight(TowerTrapEffect effect) => Seed[TrapOption(effect)] switch { 1 => 0, 2 => 1, 4 => 4, _ => 2 };

        internal static bool CustomTraps
        {
            get
            {
                for (var option = SeedOption.TrapWarp; option < SeedOption.MonsterDen; option++)
                    if (Seed[option] != 3) return true;
                return false;
            }
        }

        internal static int ScaleByRate(SeedOption rate, int count) => Seed[rate] == 3 ? count : Mathf.RoundToInt(count * SeedRateFactor(Seed[rate]));

        /// <summary>Off removes the floor's den, less keeps half of them, more adds one on about one floor in six.</summary>
        private bool TryPlanSeedDen(out int room, out Vector2Int trigger, out int attempts)
        {
            room = -1; trigger = default; attempts = 0;
            if (Seed[SeedOption.MonsterDen] != 4 || RollSpawnRange(6) != 0) return false;
            var dungeon = _towerFloorLayout.Dungeon;
            room = RollSpawnRange(dungeon.RoomCount);
            if (room == BellRoomAt(_playerCell) && dungeon.RoomCount > 1) room = (room + 1) % dungeon.RoomCount;
            var cells = MonsterDenCells(room);
            cells.Remove(_playerCell);
            if (cells.Count == 0) return false;
            trigger = cells[RollSpawnRange(cells.Count)];
            attempts = MonsterDenAttempts(dungeon.Rooms[room].Width * dungeon.Rooms[room].Height, RollSpawnRange(8));
            return true;
        }

        // ------------------------------------------------------------------ seeded tower
        /// <summary>Builds the floor with numbers that depend only on the seed, the floor and the visit.</summary>
        private void BuildTowerFloor()
        {
            var rng = _towerRun?.Rng;
            if (!Seed.Is(SeedOption.SeededTower) || rng == null) { BuildTowerFloorCore(); return; }
            uint later = rng.Seed; // what happens after arriving is not repeated from visit to visit
            int eggs = _eggFindCounter, pitas = _pitaFindCounter;
            try
            {
                RestartSeededFloor();
                BuildTowerFloorCore();
            }
            finally
            {
                if (_towerRun?.Rng == rng) rng.Seed = later;
                _eggFindCounter = eggs;
                _pitaFindCounter = pitas;
            }
        }

        private void RestartSeededFloor()
        {
            if (!Seed.Is(SeedOption.SeededTower) || _towerRun?.Rng == null) return;
            int visit = TownSaveVariables.GetInt(SeedRules.VisitsKey);
            _towerRun.Rng.Seed = SeedRules.Mix(Seed.Number, SeedSalt.Floor, _floor, visit);
            // Counters and groups that would bring the previous floors in.
            _eggFindCounter = Seed.Pick(0x180, SeedSalt.Floor, _floor, visit, 1);
            _pitaFindCounter = Seed.Pick(0x180, SeedSalt.Floor, _floor, visit, 2);
            _secondTowerGroupsFloor = -1;
        }

        // ------------------------------------------------------------------ blacksmith
        private static (byte Kind, byte Subtype, int Price, int Floor)[] _fullBlacksmithStock;

        /// <summary>Everything the blacksmith does not already sell. Price 0 = twice what the shops pay.</summary>
        internal static (byte Kind, byte Subtype, int Price, int Floor)[] FullBlacksmithStock
        {
            get
            {
                if (_fullBlacksmithStock != null) return _fullBlacksmithStock;
                var stock = new List<(byte, byte, int, int)>();
                foreach (var (kind, last) in new[] { (ItemKind.Sword, 16), (ItemKind.Shield, 14), (ItemKind.Ball, 21) })
                    for (byte id = 1; id <= last; id++)
                    {
                        if (kind == ItemKind.Sword && id == SeraphimKeepsake) continue; // the Seraphim Sword record without attack
                        if (Array.Exists(BarryStock, offer => offer.Kind == kind && offer.Subtype == id)) continue;
                        stock.Add((kind, id, 0, 0));
                    }
                return _fullBlacksmithStock = stock.ToArray();
            }
        }

        private static (byte Kind, byte Subtype, int Price, int Floor) BarryOffer(int row) =>
            row < BarryStock.Length ? BarryStock[row] : FullBlacksmithStock[row - BarryStock.Length];

        private static int FullBlacksmithPrice(byte kind, byte id)
        {
            if (kind == ItemKind.Sword && id is SeraphimSword or SeraphimKeepsake) return 50000; // no shop buys Guy's sword
            var item = CreateSeedItem(kind, id, 0);
            int resale = Inventory.IsGear(item) ? BarryResalePrice(item) : 0;
            if (resale <= 0) resale = NativeResalePrice(item);
            return resale > 0 ? resale * 2 : kind == ItemKind.Ball ? 1000 : 10000;
        }
    }
}
