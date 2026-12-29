using System;
using System.Collections.Generic;
using UnityEngine;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Playable bridge to the Architect's generated layout. Generation itself
    /// retains its documented non-retail fallbacks; this does not invent spawns.
    /// </summary>
    public sealed partial class TowerGameController
    {
        [SerializeField] private bool _useGeneratedTowerFloors;
        private TowerFloorManager _towerFloorLayout;
        private TowerItemTrapManager _towerItemTraps;
        private readonly Dictionary<Vector2Int, GameObject> _itemMarkers = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int, GameObject> _trapMarkers = new Dictionary<Vector2Int, GameObject>();

        private void ConsumeFloorMarker(Dictionary<Vector2Int, GameObject> markers, Vector2Int cell)
        {
            if (!markers.TryGetValue(cell, out var marker)) return;
            markers.Remove(cell);
            if (!marker) return;
            marker.SetActive(false);
            RemoveGenerated(marker);
        }
        private const int BlueCollarFloor = 12;
        private const int GurusOilPotFloor = 15;
        private const int BlueCapeFloor = 20;
        private const int WaterMedalFloor = 25;
        // The combat unit has a separate ID from Beldo's vision.
        private const AzureDreams.Core.MonsterSpecies BeldoBossSpecies = (AzureDreams.Core.MonsterSpecies)56;
        private const byte QuestItemKind = 0x0D;
        private const byte GurusOilPotId = 1;
        private const byte BlueCapeId = 6;
        private const byte WaterMedalId = 2;
        // F_okami_give_cape and F_wata_mizu_medaru in the retail script symbols.
        private const int WindmillQuestCompleteFlag = 0x1460; // Ftt_fkoya_isaku_scene01_ok
        private const int TavernQuestCompleteFlag = 4806;
        private const int PoolQuestCompleteFlag = 150;
        private bool UsesManagedTowerLayout => _useGeneratedTowerFloors || _floor >= SecondTowerFirstFloor || _floor is 2 or BlueCollarFloor or GurusOilPotFloor or BlueCapeFloor or WaterMedalFloor or 31 or TowerFloorRules.BeldoFloor;
        private int ActiveMapSize => _area == Area.Tower && UsesManagedTowerLayout ? (_towerFloorLayout?.SideLength ?? CoreDungeon.GridSize) : MapSize;
        private int TowerTileHeight(Vector2Int cell) => _area == Area.Tower && UsesManagedTowerLayout &&
            _towerFloorLayout != null ? _towerFloorLayout.GroundHeight(cell.x, cell.y) : 0;
        private float TowerGroundY(Vector2Int cell) => TowerTileHeight(cell) / 64f;

        public void ConfigureGeneratedTowerFloors(bool enabled)
        {
            if (_area != Area.Town || _turnBusy)
                throw new InvalidOperationException("Change floor layout mode in town, not during a run.");
            _useGeneratedTowerFloors = enabled;
        }

        private const string WindCrystalFindProtection = "wind crystal find protection";

        private void ApplyWindCrystalFindProtection()
        {
            // populate_floor_item_records: mode 0 only, while Koh carries fewer than two Wind Crystals.
            if (_runInventory == null || InSecondTower) return;
            int count = 0;
            foreach (var item in _runInventory.DungeonItems)
                if (item.Kind == AzureDreams.Core.ItemSystem.Kind.Crystal && item.Subtype == 3) count++;
            if (count >= 2) return;

            var random = new System.Random(_towerFloorLayout.Seed ^ WindCrystalFindProtection.Length);
            if (random.Next(4) == 0)
                _towerItemTraps.TryPlaceGeneratedRoomItem(new AzureDreams.Core.DungeonItemEntry(
                    3, AzureDreams.Core.ItemSystem.Kind.Crystal, 0, 0), seedSalt: 0x5743);
        }

        private void BuildManagedTowerFloor()
        {
            ClearGenerated();
            if (_towerFloorLayout == null) _towerFloorLayout = new TowerFloorManager();
            if (InTowerTutorial)
            {
                var tutorialMap = AssetMode.Load<TextAsset>("Town/Retail/tutorial_floor");
                if (tutorialMap && tutorialMap.bytes is { Length: CoreDungeon.GridSize * CoreDungeon.GridSize * 6 } terrain)
                    _towerFloorLayout.GenerateTutorial(terrain, TutorialEntrance, TutorialElevator);
                else
                {
                    Debug.LogWarning("Tutorial terrain is unavailable. Generating a regular first floor.");
                    _tutorialRun = false;
                }
            }
            if (!InTowerTutorial) _towerFloorLayout.Generate(_floor, _towerRun.Rng.Next());
            if (_floor == 1) PrepareManagedTowerEntrance();
            _towerItemTraps = new TowerItemTrapManager(_towerFloorLayout, _towerRun.Rng);
            if (InTowerTutorial) PlaceTutorialContents();
            else if (_floor is TowerFloorRules.BeldoFloor or TowerFloorRules.GuyFloor) _towerItemTraps.ClearGeneratedLoot();
            else if (SeedSurvival)
            {
                _towerItemTraps.ClearGeneratedLoot();
                if (SeedSurvivalHall) PlaceSurvivalItems();
                else _towerItemTraps.SpawnTraps((4 + _floor) / 2);
            }
            else
            {
                CountCarriedElevators();
                _towerItemTraps.PopulateRetailFloorItems();
                if (!InSecondTower) ApplyRetailPitaFind();
                PlaceSkippedTutorialStarterGear();
                if (InSecondTower) { ApplySecondTowerLoot(); ApplyRetailPitaFind(); }
                else PlaceFloorGold(FirstTowerGoldBudget);
                bool cherrlHerbActive = TownSaveVariables.GetInt(StoryPrefix + "cherrl.stage") >= CherrlHerbAvailable;
                _towerItemTraps.ConfigureCherrlHealingHerb(!cherrlHerbActive ||
                    TownSaveVariables.GetBool(CherrlHealingQuestCompleted));
                if (_floor == GurusOilPotFloor && ShouldPlaceGurusOilPot())
                    _towerItemTraps.TryPlaceGeneratedRoomItem(new AzureDreams.Core.DungeonItemEntry(GurusOilPotId, QuestItemKind, 0, 0),
                        seedSalt: 0x15C4);
                if (_floor == BlueCapeFloor && !TownRetailScriptFlags.CreatePersistent().IsFlagSet(TavernQuestCompleteFlag))
                    _towerItemTraps.TryPlaceGeneratedRoomItem(new AzureDreams.Core.DungeonItemEntry(BlueCapeId, QuestItemKind, 0, 0),
                        seedSalt: 0x20CA);
                if (_floor == BlueCollarFloor && !HasBlueCollar)
                    _towerItemTraps.TryPlaceGeneratedRoomItem(new AzureDreams.Core.DungeonItemEntry(
                        AzureDreams.Core.ItemSystem.Id.BlueCollar, CollarKind, 0, 0), seedSalt: 0x12C4);
                ApplyWindCrystalFindProtection();
                _towerItemTraps.SpawnTraps((4 + _floor) / 2);
            }
            ResetTownNpcCellCache();
            ClearNpcCells();
            for (int y = 0; y < _towerFloorLayout.SideLength; y++)
                for (int x = 0; x < _towerFloorLayout.SideLength; x++)
                    if (!_towerFloorLayout.IsWalkable(x, y)) AddTowerWall(new Vector2Int(x, y));

            BuildManagedFloorMeshes();
            _playerCell = _towerFloorLayout.StairsDownCell;
            _stairCell = _towerFloorLayout.StairsUpCell;
            if (!_towerFloorLayout.IsWalkable(_playerCell.x, _playerCell.y) ||
                !_towerFloorLayout.IsWalkable(_stairCell.x, _stairCell.y) || _stairCell == _playerCell)
                throw new InvalidOperationException("Generated floor must have distinct walkable entry and exit stairs.");
            _player = SpawnKoh(_playerCell, "Player - generated floor");
            if (_familiarDefinition && !_familiarDefeated && !_familiarInBag)
            {
                _familiarCell = FindArrivalFamiliarCell(false);
                _familiar = SpawnFamiliar(showSummoningEffect: false); // arrives with Koh, no bag animation
                _familiarHealth = _floor == 1 ? FamiliarMaxHealth : Mathf.Min(_familiarHealth, FamiliarMaxHealth);
                _familiarActor.Hp = StatByte(_familiarHealth);
            }
            RestoreBlueCollarSummon();
            RestoreSalamanderSummons();
            _creatures.Clear();
            if (_floor == 31) PlaceBeldoVision();
            if (InTowerTutorial)
                SpawnManagedCreature(new Vector2Int(50, 44), TutorialEnemy,
                    levelOverride: 1, allowSpawnSleep: false);
            else if (_floor == TowerFloorRules.BeldoFloor && !TownSaveVariables.GetBool(BeldoClearedKey))
            {
                // The confrontation script moves Beldo twelve tiles ahead of the entrance, before the sealed egg.
                SpawnManagedCreature(_towerFloorLayout.Retail != null ? BeldoStartCell : new Vector2Int(32, 22),
                    BeldoBossSpecies);
                PrepareBeldoArena();
            }
            else if (_floor == TowerFloorRules.GuyFloor)
            {
                SpawnFloorBoss();
                _cameraYawOffset = 180f; // from the landing, with Guy ahead, as on Beldo's floor
            }
            else if (TowerFloorRules.AllowsRandomMonsters(_floor) && !SeedSurvivalHall)
            {
                // Retail spawn_initial_floor_monsters: 4..8 monsters per floor (random_dungeon_range_16(4, 8)).
                int count = ScaleMonsterCount(4 + RollSpawnRange(5));
                bool spawnMedalPicket = _floor == WaterMedalFloor &&
                    !TownRetailScriptFlags.CreatePersistent().IsFlagSet(PoolQuestCompleteFlag);
                for (int i = 0; i < count; i++)
                {
                    if (!TryFindManagedCreatureCell(false, out var cell)) break;
                    var species = RollTowerSpecies();
                    bool carriesWaterMedal = i == 0 && spawnMedalPicket;
                    SpawnManagedCreature(cell, carriesWaterMedal ? AzureDreams.Core.MonsterSpecies.PICKET : species,
                        carriesWaterMedal);
                }
                if (TryRollGoldenPicketFloorSpawn() && TryFindManagedCreatureCell(false, out var goldenPicketCell))
                    SpawnManagedCreature(goldenPicketCell, AzureDreams.Core.MonsterSpecies.PICKET,
                        levelOverride: EffectiveTowerFloor, goldenPicket: true);
                SpawnFloorBoss();
                PlaceEntranceBarong();
                _turnsUntilReinforcement = RetailSpawnInterval();
            }
            PreloadFloorMonsterArt();
            PlaceFallenKewne();
            if (_floor == 2) SpawnTowerEventNpc();
            if (!InTowerTutorial && !SeedSurvival && Seed[SeedOption.ItemRate] != 1 && _floor is not (TowerFloorRules.BeldoFloor or TowerFloorRules.GuyFloor)) PlaceGeneratedEgg();
            _hasLoot = false;
            for (int y = 0; y < _towerFloorLayout.SideLength; y++)
                for (int x = 0; x < _towerFloorLayout.SideLength; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var item = _towerItemTraps.GetItemAt(cell);
                    if (item != null) _itemMarkers[cell] = CreateGroundItemView(cell, item);
                    if (_towerItemTraps.TrapAt(cell) != null) CreateTrapMarker(cell);
                }
            PlanMonsterDen();
            if (CanUseFloorElevator) CreateTowerElevator();
            if (_floor == 2) CreateSecondTowerElevator();
            ConfigurePlayerView();
            InitializeTowerEvents();
            if (_floor == 1)
                CreateInnerTowerDoor(_towerEntranceEdge, _towerEntranceInward, _towerEntranceWidth, addThreshold: true);
            UpdateCameraFollow(snap: true);
        }

        private void AddKewneFloorHint()
        {
            if (SeedSurvival || _floor is not (BlueCollarFloor or GurusOilPotFloor or BlueCapeFloor or WaterMedalFloor
                or TowerItemTrapManager.CherrlHealingHerbFloor)) return;

            const byte kewne = (byte)AzureDreams.Core.MonsterSpecies.KEWNE;
            bool active = (_familiar && !_familiarInBag && !_familiarDefeated && _familiarActor.Hp > 0 &&
                           _familiarActor.Species == kewne) ||
                          _thrownEggs.Exists(ally => ally.View && ally.Actor.Hp > 0 && ally.Actor.Species == kewne);
            if (!active) return;

            var flags = TownRetailScriptFlags.CreatePersistent();
            bool missing = _floor switch
            {
                BlueCollarFloor => !HasBlueCollar,
                GurusOilPotFloor => !flags.IsFlagSet(WindmillQuestCompleteFlag) && !OwnsTowerQuestItem(GurusOilPotId),
                BlueCapeFloor => !flags.IsFlagSet(TavernQuestCompleteFlag) && !OwnsTowerQuestItem(BlueCapeId),
                WaterMedalFloor => !PoolRestored && !OwnsTowerQuestItem(WaterMedalId),
                TowerItemTrapManager.CherrlHealingHerbFloor => !TownSaveVariables.GetBool(CherrlHealingQuestCompleted) &&
                    !OwnsTowerQuestItem(AzureDreams.Core.ItemSystem.Id.HealingHerb, AzureDreams.Core.ItemSystem.Kind.Herb),
                _ => false
            };
            if (!missing) return;

            // Shown as Kewne's own dialogue window (portrait variant 6, the excited face) instead of a log line:
            // the log is cleared so the warning stands alone (TowerGameController.Tutorial.cs, topic 9).
            _messageStack.Clear();
            _message = string.Empty;
            _tutorialDialogue = KewneImportantTopic;
            _tutorialHintPage = 0;
            _tutorialDialogueStarted = Time.unscaledTime;
        }

        private bool OwnsTowerQuestItem(int subtype, int kind = QuestItemKind)
        {
            foreach (var item in _runInventory.DungeonItems)
                if (item.Kind == kind && item.Subtype == subtype) return true;
            foreach (var item in _townStorage.DungeonItems)
                if (item.Kind == kind && item.Subtype == subtype) return true;
            return false;
        }

        private bool TryRollGoldenPicketFloorSpawn()
        {
            // One floor-level roll in either tower. Authored floors (tutorial, 1F/2F, Beldo 40F, Guy 100F) keep their encounters unchanged.
            if (_area != Area.Tower || InTowerTutorial || _towerRun?.Rng == null ||
                _floor is 1 or 2 or TowerFloorRules.BeldoFloor or TowerFloorRules.GuyFloor ||
                !TowerFloorRules.AllowsRandomMonsters(_floor)) return false;
            return RollSpawnRange(120) == 0;
        }

        private string DropGoldenPicketReward(CreatureState creature)
        {
            if (!creature.GoldenPicket || creature.Actor?.Species != (byte)AzureDreams.Core.MonsterSpecies.PICKET ||
                _towerRun?.Rng == null) return null;

            // Exclusive 100-way table: 40% 5,000 G, followed by six 10% item bands.
            int roll = RollSpawnRange(100);
            AzureDreams.Core.DungeonItemEntry reward = roll < 40
                ? new AzureDreams.Core.DungeonItemEntry(AzureDreams.Core.ItemSystem.Id.GoldCoin,
                    AzureDreams.Core.ItemSystem.Kind.Coin, 50, 10)
                : roll < 50 ? AzureDreams.Core.ItemSystem.CreateFloorItem(7, AzureDreams.Core.ItemSystem.Kind.Fruit, 0)
                : roll < 60 ? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Wand,
                    ArchmageWandSubtype, _towerRun.Rng.Next() & 0x3ff)
                : roll < 70 ? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Sword,
                    DarkSword, _towerRun.Rng.Next() & 0x3ff)
                : roll < 80 ? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Sword,
                    10, _towerRun.Rng.Next() & 0x3ff) // Holy Sword
                : roll < 90 ? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Sword,
                    1, _towerRun.Rng.Next() & 0x3ff) // Gold Sword
                : TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Wand,
                    AzureDreams.Core.ItemSystem.Id.TrainedWand, _towerRun.Rng.Next() & 0x3ff);

            string itemName = InventoryItemName(reward);
            if (_towerItemTraps != null && DropTowerReward(creature.Cell, reward))
                return T($"Golden Picket dropped {itemName}!", $"O Picket dourado deixou {itemName}!");

            // The legacy fallback floor has no item grid. Preserve the reward there rather
            // than creating an uncollectible marker; generated retail floors always drop it.
            if (reward.Kind == AzureDreams.Core.ItemSystem.Kind.Coin)
            {
                _towerRun.AddLoot(5000);
                _runLoot = _towerRun.RunLoot;
                return T("Golden Picket dropped 5,000 G!", "O Picket dourado deixou 5.000 G!");
            }
            _runInventory ??= new Inventory();
            _runInventory.AddDungeonItem(reward);
            return T($"Golden Picket dropped {itemName}!", $"O Picket dourado deixou {itemName}!");
        }

        private bool ShouldPlaceGurusOilPot()
        {
            var flags = TownRetailScriptFlags.CreatePersistent();
            return flags.IsFlagSet(IsaacAcceptedFlag) && !flags.IsFlagSet(WindmillQuestCompleteFlag) &&
                !HasGurusOilPot(_runInventory) && !HasGurusOilPot(_townStorage);
        }

        private static bool HasGurusOilPot(Inventory inventory)
        {
            foreach (var item in inventory.DungeonItems)
                if (item.Kind == QuestItemKind && item.Subtype == GurusOilPotId) return true;
            return false;
        }

        private int _turnsUntilReinforcement;

        // Retail tick_monster_spawn_timer: (rand & 0x1F) | 0x20 = 32..63 turns.
        private int RetailSpawnInterval() => ScaleSpawnInterval(32 + RollSpawnRange(32));
        private int RollSpawnRange(int count) => RollTowerRange(_towerRun.Rng, count);

        private static int RollTowerRange(AzureDreams.Core.RetailRng rng, int count)
        {
            int limit = 32768 - 32768 % count;
            int roll;
            do { roll = rng.Next(); } while (roll >= limit);
            return roll % count;
        }

        private bool TryFindManagedCreatureCell(bool distantRoom, out Vector2Int selected)
        {
            var dungeon = _towerFloorLayout.Dungeon;
            var candidates = new List<Vector2Int>();
            for (int i = 0; i < dungeon.RoomCount; i++)
            {
                var room = dungeon.Rooms[i];
                int right = room.X + room.Width - 1;
                int top = room.Y + room.Height - 1;

                for (int y = room.Y; y <= top; y++)
                for (int x = room.X; x <= right; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (dungeon.Grid[y, x] != CoreDungeon.TileType.Floor ||
                        cell == _playerCell || cell == _stairCell || cell == _towerFloorLayout.StairsDownCell ||
                        (_beldoVision && cell == _beldoVisionCell) ||
                        (_familiar && cell == _familiarCell) || _thrownEggs.Exists(ally => ally.View && ally.Cell == cell) || CreatureAt(cell) >= 0 || IsSacredTile(cell) ||
                        (dungeon.GetFlags(x, y) & (ushort)CoreDungeon.TileFlag.HasItem) != 0)
                        continue;
                    // Retail: a random room tile more than 32 tiles (Manhattan) from Koh; none -> no spawn this time.
                    if (distantRoom && Mathf.Abs(_playerCell.x - x) + Mathf.Abs(_playerCell.y - y) <= 32) continue;
                    candidates.Add(cell);
                }
            }

            selected = candidates.Count == 0 ? default : candidates[RollSpawnRange(candidates.Count)];
            return candidates.Count > 0;
        }

        private GameObject SpawnManagedCreature(Vector2Int cell, AzureDreams.Core.MonsterSpecies species,
            bool carriesWaterMedal = false, int? levelOverride = null, bool allowSpawnSleep = true, GameObject visual = null,
            bool goldenPicket = false, MonsterPaletteVariant? paletteOverride = null)
        {
            string label = carriesWaterMedal ? "Blue Picket" : goldenPicket ? "Golden Picket" : species == BeldoBossSpecies ? "Beldo" : species.ToString();
            string name = $"Tower creature: {label} - generated floor";
            var palette = paletteOverride ?? (carriesWaterMedal ? MonsterPaletteVariant.Water : MonsterPaletteVariant.Enemy);
            var actor = CreateTowerEnemy(species, levelOverride, allowSpawnSleep);
            // Seeding: authored encounters (bosses, tutorial, quest and golden Pickets) keep their element.
            int element = carriesWaterMedal || goldenPicket || levelOverride.HasValue || paletteOverride.HasValue ||
                species == BeldoBossSpecies ? 0 : FloorGenus is var ray && ray != 0 ? ray : RollSeedElement((int)species);
            if (element != 0)
            {
                actor.Flags14 = (actor.Flags14 & ~7) | element;
                palette = MonsterPalettes.ForElement(element);
            }
            var view = SpawnActor(visual ? visual : MonsterPrefab(species), cell, name, species: (int)species, palette: palette,
                actionAtlas: EnemyTrollActionAtlas(actor));
            if (goldenPicket) view.GetComponentInChildren<MonsterTurnSpriteView>(true)?.SetGoldenPalette();
            if (species == AzureDreams.Core.MonsterSpecies.PULUNPA && actor.Level >= CollarJackLevel && palette == MonsterPaletteVariant.Enemy)
                ShowCollarJackColours(view, true);
            SetActorCell(actor, cell);
            var creature = new CreatureState
            {
                Cell = cell,
                Actor = actor,
                CarriesWaterMedal = carriesWaterMedal,
                GoldenPicket = goldenPicket,
                Health = actor.MaxHp,
                View = view,
                Locomotion = ConfigureLocomotion(view),
                Animation = view.GetComponentInChildren<AzureDreamsReimagined.Rendering.PsxSpriteRenderer>(),
            };
            Animate(creature.Animation, false);
            _creatures.Add(creature);
            if ((int)species > FrogSpecies) SeeMonster((int)species); // Tao's monsters: appearing is enough
            MaybeSpawnInvisible(creature);
            return view;
        }

        private bool TrySpawnGoldenPicketLegacy()
        {
            if (!TryRollGoldenPicketFloorSpawn()) return false;
            var candidates = new List<Vector2Int>();
            for (int x = 1; x < MapSize - 1; x++)
            for (int y = 1; y < MapSize - 1; y++)
            {
                var cell = new Vector2Int(x, y);
                if (_walls.Contains(cell) || cell == _playerCell || cell == _stairCell ||
                    (_familiar && cell == _familiarCell) ||
                    _thrownEggs.Exists(ally => ally.View && ally.Cell == cell)) continue;
                bool occupied = false;
                foreach (var other in _creatures)
                    if (cell == other.Cell) { occupied = true; break; }
                if (!occupied) candidates.Add(cell);
            }
            if (candidates.Count == 0) return false;
            var selected = candidates[RollSpawnRange(candidates.Count)];
            const AzureDreams.Core.MonsterSpecies picket = AzureDreams.Core.MonsterSpecies.PICKET;
            var actor = CreateTowerEnemy(picket, levelOverride: EffectiveTowerFloor);
            var view = SpawnActor(MonsterPrefab(picket), selected, "Tower creature: Golden Picket - editable floor",
                species: (int)picket);
            view.GetComponentInChildren<MonsterTurnSpriteView>(true)?.SetGoldenPalette();
            var state = new CreatureState
            {
                Cell = selected,
                Actor = actor,
                Health = actor.MaxHp,
                View = view,
                GoldenPicket = true,
                Locomotion = ConfigureLocomotion(view),
                Animation = view.GetComponentInChildren<AzureDreamsReimagined.Rendering.PsxSpriteRenderer>(),
            };
            Animate(state.Animation, false);
            _creatures.Add(state);
            MaybeSpawnInvisible(state);
            return true;
        }

        private void DropWaterMedal(Vector2Int origin)
        {
            if (TownRetailScriptFlags.CreatePersistent().IsFlagSet(PoolQuestCompleteFlag)) return;
            DropTowerReward(origin, new AzureDreams.Core.DungeonItemEntry(WaterMedalId, QuestItemKind, 0, 0));
        }

        private bool DropTowerReward(Vector2Int origin, AzureDreams.Core.DungeonItemEntry item)
        {
            if (PlaceInventoryItem(origin, item)) return true;

            // If the enemy fell on an occupied item tile, use the closest free tile.
            Vector2Int? nearest = null;
            int bestDistance = int.MaxValue;
            foreach (var cell in _towerFloorLayout.OpenCells)
            {
                int distance = Distance(origin, cell);
                if (distance >= bestDistance || !CanPlaceInventoryItem(cell) || _walls.Contains(cell) ||
                    _towerItemTraps.GetItemAt(cell) != null) continue;
                bestDistance = distance;
                nearest = cell;
            }
            return nearest.HasValue && PlaceInventoryItem(nearest.Value, item);
        }

        private void TickTowerReinforcements()
        {
            var run = _towerRun;
            if (_area != Area.Tower || !_useGeneratedTowerFloors || InTowerTutorial || SeedSurvivalHall ||
                !TowerFloorRules.AllowsRandomMonsters(_floor) ||
                run?.CurrentState != TowerRunManager.State.InTower || run.Rng == null ||
                _towerFloorLayout?.Dungeon == null) return;
            if (_turnsUntilReinforcement <= 0 || --_turnsUntilReinforcement > 0) return;
            _turnsUntilReinforcement = RetailSpawnInterval();
            // Retail spawn_floor_monster_from_table: nothing spawns once 32 monsters are alive.
            if (_creatures.Count >= 32) return;
            if (TryFindManagedCreatureCell(true, out var cell))
                SpawnManagedCreature(cell, RollTowerSpecies());
        }

        private Vector2Int FindManagedActorCell(Vector2Int preferred, params Vector2Int[] blocked)
        {
            var cell = _towerFloorLayout.FindOpenCell(preferred, blocked);
            if (!_towerFloorLayout.IsWalkable(cell.x, cell.y))
                throw new InvalidOperationException("No walkable actor spawn cell.");
            foreach (var occupied in blocked)
                if (cell == occupied) throw new InvalidOperationException("No distinct actor spawn cell.");
            return cell;
        }
    }
}
