using System;
using System.Collections.Generic;
using UnityEngine;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;
using CoreItem = AzureDreams.Core.DungeonItemEntry;
using CoreItems = AzureDreams.Core.ItemSystem;
using CoreRng = AzureDreams.Core.RetailRng;

namespace AzureDreamsReimagined
{
    internal enum TowerTrapEffect
    {
        Slam, Rust, Poison, Frog, Blind, Chaos, Prison, Bomb, Bump, Crack,
        GoUp, Reversal, Seal, Sleep, Slow, Upheaval, Warp, GoDown, Stench
    }

    public sealed class TowerTrapState
    {
        public bool IsRevealed { get; private set; }
        public bool IsActive { get; private set; } = true;
        public bool FirstActivation { get; private set; } = true;
        // Kept as a read-only compatibility alias for existing saved-run tests.
        public bool FirstTime => FirstActivation;
        internal TowerTrapEffect Effect { get; set; }
        internal bool IsRevealedOnMinimap => IsRevealed && !_minimapRevealDeferred;
        private bool _minimapRevealDeferred;

        internal void Reveal()
        {
            IsRevealed = true;
            _minimapRevealDeferred = false;
        }

        internal bool RevealByAttack(out bool awardExperience)
        {
            awardExperience = false;
            if (IsRevealed) return false;
            // Preserve the retail-style first-activation state before consuming it.
            // An already-activated trap grants the attack-discovery bonus.
            awardExperience = !FirstActivation;
            Reveal();
            FirstActivation = false;
            return true;
        }

        internal bool Spring(bool deferMinimapReveal = false)
        {
            if (!IsActive) return false;
            if (!deferMinimapReveal) Reveal();
            else if (!IsRevealed)
            {
                IsRevealed = true;
                _minimapRevealDeferred = true;
            }
            IsActive = false;
            FirstActivation = false;
            return true;
        }

        internal bool Disarm(out bool awardExperience)
        {
            awardExperience = false;
            if (!IsRevealed || !IsActive) return false;
            // A trap disabled before it ever springs awards the disarm bonus.
            awardExperience = FirstActivation;
            IsActive = false;
            FirstActivation = false;
            return true;
        }

        internal bool Rearm()
        {
            if (!IsRevealed || IsActive) return false;
            IsActive = true;
            return true;
        }
    }

    /// <summary>Tracks items and traps for the current dungeon and uses the run RNG to place them.</summary>
    public sealed class TowerItemTrapManager
    {
        private const int RetailMaxTrapsPerFloor = 32;
        private readonly TowerFloorManager _floor;
        private CoreRng _rng;
        private readonly List<int> _pickedIndices = new List<int>();
        private readonly HashSet<Vector2Int> _triggeredTraps = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, TowerTrapState> _traps = new();
        private readonly Dictionary<Vector2Int, int> _cellToSlot = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<Vector2Int, CoreDungeon.TileType> _trapTerrain = new Dictionary<Vector2Int, CoreDungeon.TileType>();

        private CoreDungeon _trackedDungeon;

        private void EnsureFloor()
        {
            if (ReferenceEquals(_trackedDungeon, _floor.Dungeon)) return;
            _trackedDungeon = _floor.Dungeon;
            _pickedIndices.Clear();
            _triggeredTraps.Clear();
            _traps.Clear();
            _cellToSlot.Clear();
            _trapTerrain.Clear();
        }

        private bool IsElevatorCell(Vector2Int cell) =>
            cell == _floor.StairsDownCell || cell == _floor.StairsUpCell ||
            (_floor.CurrentFloor == 2 && cell == TowerGameController.SecondTowerElevatorCell) ||
            (_floor.Retail?.VolcanicLavaCells.Contains(cell) ?? false) ||
            (_floor.Retail?.CrystalIceCells.Contains(cell) ?? false) ||
            (_floor.Retail?.ForestWaterCells.Contains(cell) ?? false);

        private List<Vector2Int> PlacementCandidates(bool allowCorridors)
        {
            var cells = new List<Vector2Int>();
            const CoreDungeon.TileFlag occupied = CoreDungeon.TileFlag.HasItem | CoreDungeon.TileFlag.HasTrap |
                CoreDungeon.TileFlag.HasActor | CoreDungeon.TileFlag.Blocked | CoreDungeon.TileFlag.Door;
            for (int y = 0; y < _floor.SideLength; y++)
            for (int x = 0; x < _floor.SideLength; x++)
            {
                var cell = new Vector2Int(x, y);
                var terrain = _floor.Dungeon.Grid[y, x];
                if (terrain != CoreDungeon.TileType.Floor && !(allowCorridors && terrain == CoreDungeon.TileType.Corridor)) continue;
                if (IsElevatorCell(cell)) continue;
                if ((_floor.Dungeon.GetFlags(x, y) & (ushort)occupied) != 0) continue;
                if (_cellToSlot.ContainsKey(cell) || _traps.ContainsKey(cell) || _triggeredTraps.Contains(cell)) continue;
                cells.Add(cell);
            }
            return cells;
        }

        private Vector2Int TakeCandidate(List<Vector2Int> cells)
        {
            int index = _rng.Next() % cells.Count;
            var cell = cells[index];
            cells.RemoveAt(index);
            return cell;
        }

        public TowerItemTrapManager(TowerFloorManager floor, int seed)
        {
            if (floor == null) throw new ArgumentNullException(nameof(floor));
            _floor = floor;
            _rng = new CoreRng((uint)seed);
            RegisterExistingItems();
        }

        public TowerItemTrapManager(TowerFloorManager floor, CoreRng rng)
        {
            if (floor == null) throw new ArgumentNullException(nameof(floor));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            _floor = floor;
            _rng = rng;
            RegisterExistingItems();
        }

        /// <summary>Use the run's RNG stream for deterministic spawns.</summary>
        public void UseRunRng(CoreRng rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            _rng = rng;
        }

        /// <summary>Number of floor item slots.</summary>
        public int Capacity => CoreDungeon.MaxFloorItems;

        /// <summary>Current floor manager this manager operates on.</summary>
        public TowerFloorManager Floor => _floor;

        internal const int CherrlHealingHerbFloor = 28;

        internal static bool IsCherrlHealingHerb(CoreItem item) =>
            item != null && item.Kind == CoreItems.Kind.Herb && item.Subtype == CoreItems.Id.HealingHerb;

        internal void ConfigureCherrlHealingHerb(bool questCompleted)
        {
            RegisterExistingItems();
            var items = _floor.Dungeon.FloorItems;
            for (int i = 0; i < items.Length; i++)
                if (IsCherrlHealingHerb(items[i])) items[i] = CoreItems.CreateFloorItem(1, CoreItems.Kind.Herb, 20);

            if (_floor.CurrentFloor != CherrlHealingHerbFloor || questCompleted) return;
            var herb = CoreItems.CreateFloorItem(CoreItems.Id.HealingHerb, CoreItems.Kind.Herb, 0);
            TryPlaceGeneratedRoomItem(herb, seedSalt: 0x28C4);
        }

        internal void TryPlaceGeneratedRoomItem(CoreItem item, int seedSalt)
        {
            var candidates = PlacementCandidates(allowCorridors: false);
            if (candidates.Count == 0) return;
            var random = new System.Random(_floor.Seed ^ seedSalt);
            TryPlaceItem(candidates[random.Next(candidates.Count)], item);
        }

        internal void ClearGeneratedLoot()
        {
            var dungeon = _floor.Dungeon;
            Array.Clear(dungeon.FloorItems, 0, dungeon.FloorItems.Length);
            for (int y = 0; y < _floor.SideLength; y++)
            for (int x = 0; x < _floor.SideLength; x++)
                dungeon.Flags[y, x] &= unchecked((ushort)~(ushort)CoreDungeon.TileFlag.HasItem);
            _cellToSlot.Clear();
        }

        internal void PopulateRetailFloorItems()
        {
            if (_floor.Retail == null || _floor.Retail.IsFixedLayout) return;
            // dungeon/level/spawn.c populate_floor_item_records: one room gets 8..15
            // item slots; other random floors get floor(room count / 2) + 0..3.
            int rooms = _floor.Dungeon.RoomCount;
            int count = rooms == 1 ? 8 + (_rng.Next() & 7) : rooms / 2 + (_rng.Next() & 3);
            var rules = SeedRules.Active;
            if (rules[SeedOption.ItemRate] == 1) return;
            SpawnItems(TowerGameController.ScaleByRate(SeedOption.ItemRate, count));
            // generate.c ItemRoom premarks extra item positions independently of the base roll.
            foreach (var cell in _floor.Retail.RoomItems)
            {
                // Seeding can fill the floor: keep slots for its gold, story items and starting gear.
                if (SeedRules.HasSeed && _cellToSlot.Count >= CoreDungeon.MaxFloorItems - 20) break;
                if (!IsElevatorCell(cell) && GetItemAt(cell) == null) TryPlaceItem(cell, SelectItem());
            }
        }

        internal static CoreItem CreateTowerEquipment(byte kind, byte subtype, int roll)
        {
            // The equipment data is recorded in 1/1024 probability steps.
            // Swords/shields: -1 184/1024, 0 728/1024, +1/+2 56/1024 each.
            // Wands: -1 128/1024, otherwise 0.
            int sample = Mathf.Clamp(roll, 0, 1023);
            // Reimagined: Jorda's blessing (TowerGameController.PriestBlessed) moves ~5% of the
            // cursed -1 roll to +0. The Dark Sword below stays cursed regardless.
            int blessing = TowerGameController.PriestBlessed ? TowerGameController.BlessedCurseReduction : 0;
            sbyte modifier = kind == CoreItems.Kind.Wand
                ? sample < 128 - blessing ? (sbyte)-1 : (sbyte)0
                : sample < 184 - blessing ? (sbyte)-1
                : sample < 912 ? (sbyte)0
                : sample < 968 ? (sbyte)1
                : (sbyte)2;
            byte flags = Inventory.UnrevealedEquipmentFlag;
            if (modifier == -1 || (kind == CoreItems.Kind.Sword && subtype == TowerGameController.DarkSword) ||
                (kind == CoreItems.Kind.Shield && subtype == TowerGameController.DarkShield))
                flags |= Inventory.CursedEquipmentFlag;
            return new CoreItem(subtype, kind, modifier, flags);
        }

        /// <summary>
        /// Spawn a fresh set of items on the current floor using the run RNG.
        /// Returns the list of (cell, item) placements.
        /// </summary>
        public List<(Vector2Int cell, CoreItem item)> SpawnItems(int count)
        {
            var result = new List<(Vector2Int, CoreItem)>();
            if (_floor.Dungeon == null) return result;
            RegisterExistingItems();
            if (count < 0) count = 0;
            if (count > CoreDungeon.MaxFloorItems) count = CoreDungeon.MaxFloorItems;

            var candidates = PlacementCandidates(allowCorridors: false);
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                var cell = TakeCandidate(candidates);
                var item = SelectItem();
                if (item == null) continue;
                int idx = FirstFreeSlot();
                if (idx < 0) break;
                _floor.Dungeon.FloorItems[idx] = item;
                _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasItem);
                _cellToSlot[cell] = idx;
                result.Add((cell, item));
            }
            return result;
        }

        private static readonly TowerTrapEffect[] GeneratedTrapEffects =
        {
            TowerTrapEffect.Slam, TowerTrapEffect.Blind, TowerTrapEffect.Poison,
            TowerTrapEffect.Frog, TowerTrapEffect.Rust, TowerTrapEffect.Chaos,
            TowerTrapEffect.Prison, TowerTrapEffect.Bomb, TowerTrapEffect.Bump,
            TowerTrapEffect.Crack, TowerTrapEffect.Upheaval, TowerTrapEffect.Seal,
            TowerTrapEffect.Sleep, TowerTrapEffect.Slow, TowerTrapEffect.Warp,
            TowerTrapEffect.Reversal, TowerTrapEffect.GoUp, TowerTrapEffect.GoDown, TowerTrapEffect.Stench
        };

        private static bool ForbidsGoDownTrap(int floor) => floor > TowerFloorRules.BeldoFloor && (floor - TowerFloorRules.BeldoFloor) % 10 == 1;
        private static TowerTrapEffect GeneratedTrapEffect(int floor, int index)
        {
            if (floor <= 2) return TowerTrapEffect.Slam;
            var effect = GeneratedTrapEffects[((floor - 3) * 5 + index) % GeneratedTrapEffects.Length];
            // The second tower starts at internal floor 41, displayed as floor 1.
            // Preserve the existing first-tower floors 1-3 and Beldo exclusions.
            if (effect == TowerTrapEffect.GoDown && (floor == 3 || floor == TowerFloorRules.BeldoFloor ||
                ForbidsGoDownTrap(floor)))
                return TowerTrapEffect.Slam;
            if (effect == TowerTrapEffect.GoUp && ForbidsGoUpTrap(floor)) return TowerTrapEffect.Slam;
            return effect;
        }

        /// <summary>Second tower floors 10, 20... (internal 50, 60...) have no Go up traps: boss floors.</summary>
        internal static bool ForbidsGoUpTrap(int floor) =>
            floor > TowerFloorRules.BeldoFloor && ((floor - TowerFloorRules.BeldoFloor) % 10 == 0 ||
                floor - TowerFloorRules.BeldoFloor == TowerGameController.ChaosFloor && TowerGameController.GuestMonstersAppear);

        private const int FloorChangeTrapCut = 15; // percent of Go up traps that become something else
        private const int GoDownTrapCut = 30; // 15% base + 15% extra reduction for Go down traps

        // Filter after choosing the cell so seeded runs keep the same RNG sequence
        // and never substitute a trap disabled by the player's rules.
        private bool SkipSeededGoDown(TowerTrapEffect effect, Vector2Int cell) =>
            effect == TowerTrapEffect.GoDown && _floor.CurrentFloor > TowerFloorRules.BeldoFloor &&
            SeedRules.HasSeed && SeedRules.Mix((uint)_floor.Seed, SeedSalt.Floor, _floor.CurrentFloor, cell.x, cell.y) % 100 < 30;

        private TowerTrapEffect ThinFloorChangeTraps(TowerTrapEffect effect)
        {
            // Tower 2 keeps 70% of the previous 70% of Go Down rolls.
            int cut = effect == TowerTrapEffect.GoDown
                ? (_floor.CurrentFloor > TowerFloorRules.BeldoFloor ? 51 : GoDownTrapCut)
                :
                effect == TowerTrapEffect.GoUp ? FloorChangeTrapCut : 0;
            if (cut == 0 || SeedRules.HasSeed || _rng.Next() % 100 >= cut) return effect;
            do effect = GeneratedTrapEffects[_rng.Next() % GeneratedTrapEffects.Length];
            while (effect is TowerTrapEffect.GoUp or TowerTrapEffect.GoDown);
            return effect;
        }

        // Seeding, "Off / Less / Average / More" per trap. Trap rooms keep half of the "Less" ones.
        private bool KeepsSeedTrap(TowerTrapEffect effect) =>
            TowerGameController.TrapWeight(effect) is var weight && weight > 1 || weight == 1 && (_rng.Next() & 1) == 0;

        private bool TryRollSeedTrap(int floor, out TowerTrapEffect effect)
        {
            int Weight(TowerTrapEffect trap)
            {
                if (floor <= 2 && trap != TowerTrapEffect.Slam || trap == TowerTrapEffect.GoUp && ForbidsGoUpTrap(floor) ||
                    trap == TowerTrapEffect.GoDown && (floor == 3 || ForbidsGoDownTrap(floor))) return 0;
                return TowerGameController.TrapWeight(trap);
            }
            int total = 0;
            foreach (var trap in GeneratedTrapEffects) total += Weight(trap);
            effect = default;
            if (total == 0) return false;
            int pick = _rng.Next() % total;
            foreach (var trap in GeneratedTrapEffects)
                if ((pick -= Weight(trap)) < 0) { effect = trap; break; }
            return true;
        }

        // Original names/rarity: SLUS_006.14 RAM0x80072CD0,20rows*12bytes.
        internal static bool TryRetailTrapEffect(int id, out TowerTrapEffect effect)
        {
            effect = id switch
            {
                1 => TowerTrapEffect.Reversal, 2 => TowerTrapEffect.Slow, 3 => TowerTrapEffect.Warp,
                4 => TowerTrapEffect.GoUp, 5 => TowerTrapEffect.Chaos, 7 => TowerTrapEffect.Bomb,
                8 => TowerTrapEffect.Slam, 9 => TowerTrapEffect.Sleep, 10 => TowerTrapEffect.Blind,
                11 => TowerTrapEffect.Poison, 12 => TowerTrapEffect.Prison, 13 => TowerTrapEffect.Frog,
                14 => TowerTrapEffect.Bump, 15 => TowerTrapEffect.Crack, 16 => TowerTrapEffect.Upheaval,
                17 => TowerTrapEffect.Seal, 18 => TowerTrapEffect.Rust, 20 => TowerTrapEffect.Stench, _ => default
            };
            // ID20 is the remake Stench addition; retail IDs stay unchanged.
            return (id >= 1 && id <= 18 && id != 6) || id == 20;
        }

        /// <summary>
        /// Spawn traps on the current floor. Returns placed trap cells.
        /// </summary>
        public List<Vector2Int> SpawnTraps(int count)
        {
            var result = new List<Vector2Int>();
            if (_floor.Dungeon == null) return result;
            count = Mathf.Clamp(TowerGameController.ScaleByRate(SeedOption.TrapRate, count), 0, RetailMaxTrapsPerFloor);
            if (SeedRules.Active[SeedOption.TrapRate] == 1) return result;
            bool custom = TowerGameController.CustomTraps;

            RegisterExistingItems();
            // RetailTowerFloor.Feature already rolls4/256 with the shared1/2/4 lock.
            // Consume those records directly: a second roll would change the PDF's floor odds.
            if (_floor.Retail != null)
                foreach (var record in _floor.Retail.RoomTraps)
                {
                    var cell = record.Cell;
                    if (!TryRetailTrapEffect(record.Kind, out var effect) ||
                        (effect == TowerTrapEffect.GoDown && ForbidsGoDownTrap(_floor.CurrentFloor)) ||
                        (effect == TowerTrapEffect.GoUp && ForbidsGoUpTrap(_floor.CurrentFloor)) ||
                        !_floor.IsWalkable(cell.x, cell.y) || IsElevatorCell(cell) ||
                        _cellToSlot.ContainsKey(cell) || _traps.ContainsKey(cell) || _traps.Count >= RetailMaxTrapsPerFloor) continue;
                    if (custom && !KeepsSeedTrap(effect)) continue;
                    effect = ThinFloorChangeTraps(effect);
                    if (SkipSeededGoDown(effect, cell)) continue;
                    _trapTerrain[cell] = _floor.Dungeon.Grid[cell.y, cell.x];
                    _floor.Dungeon.Grid[cell.y, cell.x] = CoreDungeon.TileType.Trap;
                    _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasTrap);
                    _traps.Add(cell, new TowerTrapState { Effect = effect });
                    result.Add(cell);
                }
            // Room traps occupy the low object slots before the ordinary pass (PDF p4).
            count = Mathf.Max(0, count - _traps.Count);
            var candidates = PlacementCandidates(allowCorridors: true);
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                TowerTrapEffect effect;
                if (!custom) effect = ThinFloorChangeTraps(GeneratedTrapEffect(_floor.CurrentFloor, i));
                else if (!TryRollSeedTrap(_floor.CurrentFloor, out effect)) break;
                var cell = TakeCandidate(candidates);
                if (SkipSeededGoDown(effect, cell)) continue;
                _trapTerrain[cell] = _floor.Dungeon.Grid[cell.y, cell.x];
                _floor.Dungeon.Grid[cell.y, cell.x] = CoreDungeon.TileType.Trap;
                _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasTrap);
                _traps.Add(cell, new TowerTrapState { Effect = effect });
                result.Add(cell);
            }
            return result;
        }

        /// <summary>
        /// Attempt to pick up the item on the given cell. Returns the item if
        /// picked (and clears the slot/flag), else null.
        /// </summary>
        public CoreItem TryPickup(Vector2Int cell) => TakeItem(cell, true);

        internal bool IsCorridor(Vector2Int cell) =>
            _trapTerrain.TryGetValue(cell, out var terrain) ? terrain == CoreDungeon.TileType.Corridor :
                _floor.Dungeon.Grid[cell.y, cell.x] == CoreDungeon.TileType.Corridor;

        internal CoreItem GetItemAt(Vector2Int cell)
        {
            EnsureFloor();
            return _cellToSlot.TryGetValue(cell, out int slot) ? _floor.Dungeon.FloorItems[slot] : null;
        }

        internal bool HasEggInArea(RectInt area)
        {
            EnsureFloor();
            if (_floor.Dungeon == null) return false;
            foreach (var entry in _cellToSlot)
                if (area.Contains(entry.Key) && _floor.Dungeon.FloorItems[entry.Value]?.Kind == AzureDreams.Core.ItemKind.Egg)
                    return true;
            return false;
        }

        internal CoreItem TakeItem(Vector2Int cell, bool countPickup = false)
        {
            if (_floor.Dungeon == null) return null;
            RegisterExistingItems();
            if (cell.x < 0 || cell.y < 0 || cell.x >= _floor.SideLength || cell.y >= _floor.SideLength) return null;
            if ((_floor.Dungeon.GetFlags(cell.x, cell.y) & (ushort)CoreDungeon.TileFlag.HasItem) == 0) return null;
            if (!_cellToSlot.TryGetValue(cell, out int slot)) return null;

            var it = _floor.Dungeon.FloorItems[slot];
            if (it == null) return null;
            _floor.Dungeon.FloorItems[slot] = null;
            _floor.Dungeon.Flags[cell.y, cell.x] &= (ushort)~CoreDungeon.TileFlag.HasItem;
            _cellToSlot.Remove(cell);
            if (countPickup) _pickedIndices.Add(slot);
            return it;
        }

        internal bool TryPlaceItem(Vector2Int cell, CoreItem item)
        {
            RegisterExistingItems();
            if (!_floor.IsWalkable(cell.x, cell.y) || IsElevatorCell(cell) || _cellToSlot.ContainsKey(cell)) return false;
            int slot = FirstFreeSlot();
            if (slot < 0) return false;
            _floor.Dungeon.FloorItems[slot] = item;
            _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasItem);
            _cellToSlot.Add(cell, slot);
            return true;
        }

        /// <summary>
        /// Trigger the trap on the given cell if present and not already triggered.
        /// Returns true if a trap was triggered.
        /// </summary>
        public bool TryTriggerTrap(Vector2Int cell) => TryTriggerTrap(cell, deferMinimapReveal: false);

        internal bool TryTriggerTrap(Vector2Int cell, bool deferMinimapReveal)
        {
            if (TrapAt(cell)?.Spring(deferMinimapReveal) != true) return false;
            _triggeredTraps.Add(cell);
            _floor.Dungeon.Grid[cell.y, cell.x] = _trapTerrain.TryGetValue(cell, out var original)
                ? original : CoreDungeon.TileType.Floor;
            _floor.Dungeon.Flags[cell.y, cell.x] &= (ushort)~CoreDungeon.TileFlag.HasTrap;
            return true;
        }

        public TowerTrapState TrapAt(Vector2Int cell)
        {
            EnsureFloor();
            if (_traps.TryGetValue(cell, out var trap)) return trap;
            if (_floor.Dungeon == null || cell.x < 0 || cell.y < 0 ||
                cell.x >= _floor.SideLength || cell.y >= _floor.SideLength ||
                _floor.Dungeon.Grid[cell.y, cell.x] != CoreDungeon.TileType.Trap) return null;
            trap = new TowerTrapState();
            _traps.Add(cell, trap);
            return trap;
        }

        internal bool PlaceDebugDisarmedTrap(Vector2Int cell, TowerTrapEffect effect)
        {
            EnsureFloor();
            if (_floor.Dungeon == null || !_floor.IsWalkable(cell.x, cell.y)) return false;
            if (TrapAt(cell) != null) RemoveTrapAt(cell);
            _trapTerrain[cell] = _floor.Dungeon.Grid[cell.y, cell.x];
            var trap = new TowerTrapState { Effect = effect };
            trap.Reveal();
            trap.Disarm(out _);
            _traps[cell] = trap;
            _floor.Dungeon.Grid[cell.y, cell.x] = CoreDungeon.TileType.Trap;
            _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasTrap);
            return true;
        }

        public void RemoveTrapAt(Vector2Int cell)
        {
            EnsureFloor();
            if (TrapAt(cell) == null) return;
            _traps.Remove(cell);
            _triggeredTraps.Remove(cell);
            _floor.Dungeon.Grid[cell.y, cell.x] = _trapTerrain.TryGetValue(cell, out var original)
                ? original : CoreDungeon.TileType.Floor;
            _floor.Dungeon.Flags[cell.y, cell.x] &= (ushort)~CoreDungeon.TileFlag.HasTrap;
            _trapTerrain.Remove(cell);
        }

        public bool TryRearmTrap(Vector2Int cell)
        {
            if (TrapAt(cell)?.Rearm() != true) return false;
            _floor.Dungeon.Grid[cell.y, cell.x] = CoreDungeon.TileType.Trap;
            _floor.Dungeon.SetFlag(cell.x, cell.y, CoreDungeon.TileFlag.HasTrap);
            return true;
        }

        public bool TryDisarmTrap(Vector2Int cell, out bool awardExperience)
        {
            var trap = TrapAt(cell);
            if (trap == null) { awardExperience = false; return false; }
            return trap.Disarm(out awardExperience);
        }

        /// <summary>Whether a trap on this cell has already been triggered.</summary>
        public bool IsTrapTriggered(Vector2Int cell) { EnsureFloor(); return _triggeredTraps.Contains(cell); }

        /// <summary>Number of items picked up this floor.</summary>
        public int PickedCount { get { EnsureFloor(); return _pickedIndices.Count; } }

        /// <summary>Number of traps triggered this floor.</summary>
        public int TriggeredTrapCount { get { EnsureFloor(); return _triggeredTraps.Count; } }

        /// <summary>Reset counters; preserve ownership of live items/traps on the same dungeon.</summary>
        public void ResetFloor()
        {
            EnsureFloor();
            _pickedIndices.Clear();
            _triggeredTraps.Clear();
        }

        private void RegisterExistingItems()
        {
            EnsureFloor();
            if (_floor.Dungeon == null) return;
            var usedSlots = new HashSet<int>(_cellToSlot.Values);
            for (int y = 0; y < _floor.SideLength; y++)
            for (int x = 0; x < _floor.SideLength; x++)
            {
                var cell = new Vector2Int(x, y);
                if (_cellToSlot.ContainsKey(cell)) continue;
                if ((_floor.Dungeon.GetFlags(x, y) & (ushort)CoreDungeon.TileFlag.HasItem) == 0) continue;
                int slot = -1;
                for (int i = 0; i < CoreDungeon.MaxFloorItems; i++)
                {
                    if (usedSlots.Contains(i)) continue;
                    if (_floor.Dungeon.FloorItems[i] != null) { slot = i; break; }
                }
                if (slot < 0) break;
                _cellToSlot[cell] = slot;
                usedSlots.Add(slot);
            }
        }

        private int FirstFreeSlot()
        {
            if (_floor.Dungeon == null) return -1;
            for (int i = 0; i < CoreDungeon.MaxFloorItems; i++)
                if (_floor.Dungeon.FloorItems[i] == null) return i;
            return -1;
        }

        // dungeon/level/spawn.c select_weighted_floor_item: the disc's rarity-weighted table (mode 0 here;
        // the second tower rerolls with its mode-2 table in ApplySecondTowerLoot). random16 % total.
        private CoreItem SelectItem() =>
            SecondTowerItems.RollLoot(count => (_rng.Next() & 0xFFFF) % count, secondTower: false);
    }
}
