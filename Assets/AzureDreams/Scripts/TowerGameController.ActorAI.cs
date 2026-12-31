using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using CoreAction = AzureDreams.Core.MonsterAI.ActionType;
using CoreTurns = AzureDreams.Core.TurnSystem;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;

namespace AzureDreamsReimagined
{
    // Positioning and action decisions of tower actors, ported from the retail dungeon overlay:
    // update_actor_proximity_flag, get_rounded_facing_and_rounding_flag, choose_and_step_actor_path,
    // select_actor_route_target, choose_best_eligible_entry and choose_usable_ability_or_attack.
    public sealed partial class TowerGameController
    {
        private const int AwarenessGainDistance = 3; // contact is restored below this distance
        private const int AwarenessLossDistance = 6; // and lost from this one when no room is shared

        private sealed class ActorMind
        {
            internal bool Aware;
            internal bool SpellGateRolled, SpellGateEnabled;
            internal int Heading = -1; // DirStep index
            internal bool MinusFirst;
            internal int RouteRoom = -1;
            internal Vector2Int? RouteExit;
            internal int RouteTurns; // spent walking to RouteExit
        }

        private readonly Dictionary<ActorRecord, ActorMind> _actorMinds = new();
        private readonly List<int> _creatureOrder = new();
        private readonly List<Vector2Int> _roomExits = new();
        private readonly List<(int X, int Y, CoreDungeon.TileType Tile)> _openedCorners = new();
        private bool _planningTurn;
        // Order in which the retail step loop tries headings, in 45 degree units.
        private static readonly int[] HeadingTurns = { 0, 1, -1, 2, -2, 3, -3, 4 };

        private ActorMind MindOf(ActorRecord actor)
        {
            if (!_actorMinds.TryGetValue(actor, out var mind)) _actorMinds.Add(actor, mind = new ActorMind());
            return mind;
        }

        private int RollActorRange(int count) =>
            _towerRun?.Rng != null ? RollSpawnRange(count) : UnityEngine.Random.Range(0, count);

        // get_tile_chebyshev_distance: a diagonal neighbour is one tile away.
        private static int TileDistance(Vector2Int from, Vector2Int to) =>
            Mathf.Max(Mathf.Abs(from.x - to.x), Mathf.Abs(from.y - to.y));

        private static bool IsAligned(Vector2Int from, Vector2Int to)
        {
            var delta = to - from;
            return delta.x == 0 || delta.y == 0 || Mathf.Abs(delta.x) == Mathf.Abs(delta.y);
        }

        private int ActorRoomAt(Vector2Int cell) => UsesManagedTowerLayout ? BellRoomAt(cell) : -1;

        // Idempotent for unchanged positions, so menus may query it between turns.
        private bool UpdateAwareness(ActorRecord actor, Vector2Int cell, Vector2Int kohCell)
        {
            // update_actor_proximity_flag.c: blindness clears contact and route.
            var mind = MindOf(actor);
            if (Combat.HasStatus(actor, StatusId.BLIND))
            {
                mind.Aware = false;
                mind.RouteExit = null;
                return false;
            }
            int distance = TileDistance(cell, kohCell);
            int room = ActorRoomAt(cell);
            bool sharesRoom = room >= 0 && room == ActorRoomAt(kohCell);
            if (mind.Aware)
            {
                if (!sharesRoom && distance >= AwarenessLossDistance)
                {
                    mind.Aware = false;
                    mind.RouteExit = null;
                }
            }
            else if (sharesRoom || distance < AwarenessGainDistance) mind.Aware = true;
            return mind.Aware;
        }

        // Any of the eight neighbours, less than two blocks of height and no wall beside a diagonal.
        private bool CanStrike(Vector2Int from, Vector2Int target) =>
            InsideMap(target) && CanStrikeAtHeight(from, target, TowerTileHeight(target));

        private bool CanStrikeAtHeight(Vector2Int from, Vector2Int target, int height)
        {
            if (TileDistance(from, target) != 1 ||
                Mathf.Abs(height - TowerTileHeight(from)) >= TowerFloorManager.TerrainBlockHeight * 2)
                return false;
            var step = target - from;
            if (step.x == 0 || step.y == 0) return !CrossesClosedTowerDoor(from, step);
            var horizontal = new Vector2Int(step.x, 0);
            var vertical = new Vector2Int(0, step.y);
            return !IsDiagonalSideWall(from + horizontal, from) && !IsDiagonalSideWall(from + vertical, from) &&
                !CrossesClosedTowerDoor(from, horizontal) && !CrossesClosedTowerDoor(from, vertical) &&
                !CrossesClosedTowerDoor(from + horizontal, vertical) && !CrossesClosedTowerDoor(from + vertical, horizontal);
        }

        private static Vector2Int HeadingStep(int heading)
        {
            var (x, y) = DirStep.Step(heading & 7);
            return new Vector2Int(x, y);
        }

        // Nearest of the eight headings, plus the side the exact angle was rounded away from.
        private static (int Heading, bool MinusFirst) RoundedHeading(Vector2Int from, Vector2Int to)
        {
            var delta = to - from;
            int angle = Mathf.RoundToInt(Mathf.Atan2(delta.y, delta.x) * (2048f / Mathf.PI)) & 0xFFF;
            return (((angle + 0x100) >> 9) & 7, (angle & 0x1FF) >= 0x100);
        }

        // Try the wanted heading, then 45, 90, 135 and 180 degrees to either side.
        private Vector2Int TurnedStep(ActorRecord actor, int heading, Func<Vector2Int, bool> open, bool holdPastRightAngle = false)
        {
            var mind = MindOf(actor);
            mind.Heading = heading & 7;
            for (int i = 0; i < HeadingTurns.Length; i++)
            {
                int trial = (heading + (mind.MinusFirst ? -HeadingTurns[i] : HeadingTurns[i])) & 7;
                var step = HeadingStep(trial);
                if (!open(step)) continue;
                if (i >= 3 && holdPastRightAngle) break;
                mind.Heading = trial;
                return step;
            }
            return Vector2Int.zero;
        }

        private Vector2Int ApproachStep(ActorRecord actor, Vector2Int from, Vector2Int goal,
            Func<Vector2Int, bool> open, bool holdPastRightAngle = false)
        {
            if (from == goal) return Vector2Int.zero;
            var (heading, minusFirst) = RoundedHeading(from, goal);
            MindOf(actor).MinusFirst = minusFirst;
            return TurnedStep(actor, heading, open, holdPastRightAngle);
        }

        private int CurrentHeading(ActorRecord actor)
        {
            var mind = MindOf(actor);
            if (mind.Heading < 0) mind.Heading = RollActorRange(8);
            return mind.Heading;
        }

        private bool IsFloorAt(Vector2Int cell) => InsideMap(cell) && !_walls.Contains(cell);

        // sample_terrain_surface_height from the actor's own height: a block too high to climb is no floor to it.
        private bool IsFloorFor(Vector2Int from, int heading)
        {
            var next = from + HeadingStep(heading);
            return IsFloorAt(next) && CanClimbTowerHeight(from, next);
        }

        // Doorways: the corridor tile just outside the room, as pick_relative_room_edge_point records them (x = width or
        // -1). Aiming at the last tile inside made every monster turn to another door instead of leaving.
        private CoreDungeon _indexedDungeon;
        private int _indexedRoomCount;
        private readonly Dictionary<Vector2Int, int> _roomByCell = new();
        private readonly Dictionary<int, List<Vector2Int>> _exitsByRoom = new();

        private void EnsureRoomIndex(CoreDungeon dungeon)
        {
            if (_indexedDungeon == dungeon && _indexedRoomCount == dungeon.RoomCount) return;
            _indexedDungeon = dungeon;
            _indexedRoomCount = dungeon.RoomCount;
            _roomByCell.Clear();
            _exitsByRoom.Clear();
            for (int i = 0; i < dungeon.RoomCount; i++)
            {
                var area = dungeon.Rooms[i];
                for (int y = area.Y; y < area.Y + area.Height; y++)
                    for (int x = area.X; x < area.X + area.Width; x++)
                        _roomByCell.TryAdd(new Vector2Int(x, y), i); // First rectangle wins.
            }
        }

        private void CollectRoomExits(int room)
        {
            _roomExits.Clear();
            var dungeon = _towerFloorLayout?.Dungeon;
            if (dungeon == null || room < 0 || room >= dungeon.RoomCount) return;
            EnsureRoomIndex(dungeon);
            if (_exitsByRoom.TryGetValue(room, out var exits))
            {
                _roomExits.AddRange(exits);
                return;
            }
            var area = dungeon.Rooms[room];
            for (int y = area.Y; y < area.Y + area.Height; y++)
                for (int x = area.X; x < area.X + area.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!IsFloorAt(cell)) continue;
                    for (int heading = 0; heading < 8; heading += 2)
                    {
                        var next = cell + HeadingStep(heading);
                        if (!IsFloorAt(next) || ActorRoomAt(next) == room) continue;
                        _roomExits.Add(next);
                        break;
                    }
                }
            // The caller filters the working list in place.
            _exitsByRoom.Add(room, new List<Vector2Int>(_roomExits));
        }

        private const int StalledRouteTurns = 24;
        private readonly Queue<Vector2Int> _pathOpen = new();
        private readonly Queue<(Vector2Int Cell, Vector2Int FirstStep)> _bossRoomOpen = new();
        private readonly HashSet<Vector2Int> _pathSeen = new();

        /// <summary>First heading of the shortest walk from a tile of the room to its doorway, or -1.</summary>
        private int PathHeading(Vector2Int from, Vector2Int exit, int room)
        {
            _pathOpen.Clear();
            _pathSeen.Clear();
            _pathOpen.Enqueue(exit);
            _pathSeen.Add(exit);
            while (_pathOpen.Count > 0) // backwards from the doorway, so the step that reaches the actor is the answer
            {
                var cell = _pathOpen.Dequeue();
                for (int heading = 0; heading < 8; heading++)
                {
                    var step = HeadingStep(heading);
                    var previous = cell - step;
                    if (_pathSeen.Contains(previous) || ActorRoomAt(previous) != room || !IsFloorAt(previous) ||
                        previous == _stairCell || !CanTowerStep(previous, step)) continue;
                    if (previous == from) return heading;
                    _pathSeen.Add(previous);
                    _pathOpen.Enqueue(previous);
                }
            }
            return -1;
        }

        private static bool PointsBack(int heading, int forward) => ((heading - forward - 3) & 7) <= 2;

        // Wandering of an actor that lost track of Koh: cross rooms from doorway to doorway and
        // follow one side of the corridors.
        private Vector2Int RouteStep(ActorRecord actor, Vector2Int from, Func<Vector2Int, bool> open)
        {
            var mind = MindOf(actor);
            int heading = CurrentHeading(actor);
            int room = ActorRoomAt(from);
            if (room < 0)
            {
                mind.RouteExit = null;
                int side = (heading - 1) & 7;
                if (IsFloorFor(from, side)) heading = side;
                return TurnedStep(actor, heading, open);
            }
            bool arrived = mind.RouteRoom == room && mind.RouteExit == from;
            if (mind.RouteExit == null || mind.RouteRoom != room || arrived)
            {
                CollectRoomExits(room);
                mind.RouteRoom = room;
                mind.RouteTurns = 0;
                // Skip the doorway the actor stands at (the one it came through or just reached).
                int choices = 0;
                for (int i = 0; i < _roomExits.Count; i++)
                    if (TileDistance(_roomExits[i], from) >= 2) _roomExits[choices++] = _roomExits[i];
                if (choices > 0)
                {
                    mind.RouteExit = _roomExits[RollActorRange(choices)];
                    var (toward, minusFirst) = RoundedHeading(from, mind.RouteExit.Value);
                    heading = toward;
                    mind.MinusFirst = minusFirst;
                }
                else mind.RouteExit = null;
            }
            else
            {
                var (toward, minusFirst) = RoundedHeading(from, mind.RouteExit.Value);
                mind.MinusFirst = minusFirst;
                // Remake guard: the greedy headings can circle a pit or a tall block forever. A walk far longer than
                // the distance continues along the real shortest path to that doorway.
                if (++mind.RouteTurns > StalledRouteTurns)
                {
                    int found = PathHeading(from, mind.RouteExit.Value, room);
                    if (found < 0) mind.RouteExit = null;
                    else if (open(HeadingStep(found)))
                    {
                        mind.Heading = found;
                        return HeadingStep(found);
                    }
                    return TurnedStep(actor, toward, open);
                }
                for (int i = 0; i < HeadingTurns.Length; i++)
                {
                    int trial = (toward + (minusFirst ? -HeadingTurns[i] : HeadingTurns[i])) & 7;
                    if (PointsBack(trial, heading) || PointsBack(trial, toward) || !IsFloorFor(from, trial)) continue;
                    heading = trial;
                    break;
                }
            }
            return TurnedStep(actor, heading, open);
        }

        private Vector2Int PlannedCell(ActorRecord actor, Vector2Int current)
        {
            if (!_planningTurn || actor == null || !_turnIntentIndex.TryGetValue(actor, out int index) ||
                index >= _turnIntents.Count) return current;
            var intent = _turnIntents[index];
            return intent.Action == CoreAction.Move
                ? current + new Vector2Int(intent.DeltaX, intent.DeltaY) : current;
        }

        // First intent of each actor (PlannedCell used to scan the whole list on every call,
        // which made each step trial O(creatures x intents)).
        private readonly Dictionary<ActorRecord, int> _turnIntentIndex = new();

        private void ClearTurnIntents()
        {
            _turnIntents.Clear();
            _turnIntentIndex.Clear();
            _creatures.ClaimsDirty = true;
            _claimByActor.Clear();
        }

        // Keep mutation tracking on the collection, including writes through IList.
        private sealed class CreatureRoster : System.Collections.ObjectModel.Collection<CreatureState>
        {
            private List<CreatureState> Entries => (List<CreatureState>)Items;
            public new List<CreatureState>.Enumerator GetEnumerator() => Entries.GetEnumerator();
            public bool Exists(System.Predicate<CreatureState> predicate) => Entries.Exists(predicate);
            public int FindIndex(System.Predicate<CreatureState> predicate) => Entries.FindIndex(predicate);
            public CreatureState Find(System.Predicate<CreatureState> predicate) => Entries.Find(predicate);
            public bool ClaimsDirty = true;
            // Moving a creature changes its claim, but preserves its roster index.
            private readonly Dictionary<ActorRecord, int> _actorIndices = new();
            private bool _indicesDirty = true;

            public int IndexOfActor(ActorRecord actor)
            {
                var entries = Entries;
                if (actor == null || entries.Count <= 4)
                {
                    for (int i = 0; i < entries.Count; ++i)
                        if (entries[i].Actor == actor) return i;
                    return -1;
                }
                if (_indicesDirty)
                {
                    for (int i = 0; i < entries.Count; ++i)
                    {
                        var key = entries[i].Actor;
                        if (key != null) _actorIndices.TryAdd(key, i); // first match, like FindIndex
                    }
                    _indicesDirty = false;
                }
                return _actorIndices.TryGetValue(actor, out int index) ? index : -1;
            }

            private void InvalidateIndices()
            {
                ClaimsDirty = true;
                if (!_indicesDirty) _actorIndices.Clear();
                _indicesDirty = true;
            }

            protected override void ClearItems() { InvalidateIndices(); base.ClearItems(); }
            protected override void InsertItem(int index, CreatureState item) { InvalidateIndices(); base.InsertItem(index, item); }
            protected override void RemoveItem(int index) { InvalidateIndices(); base.RemoveItem(index); }
            protected override void SetItem(int index, CreatureState item)
            {
                var old = Entries[index];
                if (old.Actor != item.Actor) InvalidateIndices();
                else if (old.Cell != item.Cell) ClaimsDirty = true;
                base.SetItem(index, item);
            }
        }

        private readonly Dictionary<Vector2Int, int> _claimCounts = new();
        private readonly Dictionary<ActorRecord, Vector2Int> _claimByActor = new();

        private bool BuildClaims()
        {
            _claimCounts.Clear();
            _claimByActor.Clear();
            foreach (var creature in _creatures)
            {
                var cell = PlannedCell(creature.Actor, creature.Cell);
                // Unbound or duplicate records need the original identity comparison.
                if (creature.Actor == null || !_claimByActor.TryAdd(creature.Actor, cell)) return false;
                _claimCounts.TryGetValue(cell, out int count);
                _claimCounts[cell] = count + 1;
            }
            _creatures.ClaimsDirty = false;
            return true;
        }

        private void MoveClaim(ActorRecord actor, Vector2Int step)
        {
            if (_creatures.ClaimsDirty || step == Vector2Int.zero || !_claimByActor.TryGetValue(actor, out var cell)) return;
            _claimCounts[cell]--;
            cell += step;
            _claimByActor[actor] = cell;
            _claimCounts.TryGetValue(cell, out int count);
            _claimCounts[cell] = count + 1;
        }

        // Taken this turn: planned destinations, plus the tile of every actor still undecided.
        private bool CreatureClaims(Vector2Int cell, ActorRecord self = null)
        {
            if (_planningTurn && (!_creatures.ClaimsDirty || BuildClaims()))
            {
                if (!_claimCounts.TryGetValue(cell, out int count) || count == 0) return false;
                return count > 1 || self == null || !_claimByActor.TryGetValue(self, out var own) || own != cell;
            }
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Actor != self && PlannedCell(_creatures[i].Actor, _creatures[i].Cell) == cell) return true;
            return false;
        }

        private bool CellClaimed(Vector2Int cell, ActorRecord self)
        {
            if (CreatureClaims(cell, self)) return true;
            if (_familiar && self != _familiarActor && PlannedCell(_familiarActor, _familiarCell) == cell) return true;
            for (int i = 0; i < _thrownEggs.Count; i++)
            {
                var ally = _thrownEggs[i];
                if (ally.View && ally.Actor != self && PlannedCell(ally.Actor, ally.Cell) == cell) return true;
            }
            return false;
        }

        private bool TryChooseEnemyTarget(CreatureState creature, Vector2Int kohCell, bool soloOpponent,
            out ActorRecord target, out Vector2Int targetCell)
        {
            bool garudaBoss = !soloOpponent && creature.Boss && IsBoss(creature.Actor) &&
                creature.Actor.Species == (byte)MonsterSpecies.GARUDA;
            bool familiarInSight = garudaBoss && BossGarudaHasLivingFamiliarInSight(creature.Cell);
            ActorRecord best = null;
            Vector2Int bestCell = kohCell;
            int bestScore = int.MaxValue;
            int room = ActorRoomAt(creature.Cell);
            void Consider(ActorRecord actor, Vector2Int cell)
            {
                if (IsSacredTile(cell)) return;
                int distance = TileDistance(creature.Cell, cell);
                bool reachable = CanStrike(creature.Cell, cell);
                // Whole room, or neighbours only along corridors. A scripted duel never loses Koh.
                if (!soloOpponent && !garudaBoss && !reachable && !(room == ActorRoomAt(cell) && (room >= 0 || distance < 2))) return;
                int score = distance * 2 + (reachable ? 0 : 1);
                // On a tie the familiar draws the attack three times out of four.
                if (score > bestScore || (score == bestScore && !(best == _playerActor && RollActorRange(4) != 0))) return;
                best = actor;
                bestCell = cell;
                bestScore = score;
            }
            if (!familiarInSight) Consider(_playerActor, kohCell);
            if (!soloOpponent)
            {
                if (_familiar && _familiarHealth > 0 && _familiarActor.Hp > 0 && !IsSubmerged(_familiarActor) &&
                    !_manoevaDisguised.ContainsKey(_familiarActor))
                {
                    if (!garudaBoss || (familiarInSight && !IsInvisible(_familiarActor) && BossGarudaCanSeeFamiliar(creature.Cell, _familiarCell)))
                        Consider(_familiarActor, _familiarCell);
                }
                var blue = _blueCollarAlly;
                if (blue != null && blue.View && blue.Actor.Hp > 0 && !IsSubmerged(blue.Actor) &&
                    !_manoevaDisguised.ContainsKey(blue.Actor) &&
                    (!garudaBoss || (familiarInSight && !IsInvisible(blue.Actor) && BossGarudaCanSeeFamiliar(creature.Cell, blue.Cell)))) Consider(blue.Actor, blue.Cell);
                if (garudaBoss && familiarInSight)
                    for (int i = 0; i < _thrownEggs.Count; i++)
                    {
                        var ally = _thrownEggs[i];
                        if (ally.View && ally.Turns > 0 && ally.Actor.Hp > 0 && !IsSubmerged(ally.Actor) && !IsInvisible(ally.Actor) &&
                            BossGarudaCanSeeFamiliar(creature.Cell, ally.Cell)) Consider(ally.Actor, ally.Cell);
                    }
                if (HuntsMonsters(creature.Actor))
                    for (int i = 0; i < _creatures.Count; i++)
                        if (CanBeHunted(_creatures[i], creature.Actor))
                            Consider(_creatures[i].Actor, PlannedCell(_creatures[i].Actor, _creatures[i].Cell));
            }
            target = best;
            targetCell = bestCell;
            return best != null;
        }

        private bool BossSeesParty(CreatureState boss, Vector2Int kohCell)
        {
            if (Combat.HasStatus(boss.Actor, StatusId.BLIND)) return false;
            int room = ActorRoomAt(boss.Cell);
            bool previouslyAware = MindOf(boss.Actor).Aware;
            bool CanSee(Vector2Int target)
            {
                if (IsSacredTile(target)) return false;
                bool sharesRoom = room >= 0 && room == ActorRoomAt(target);
                if (sharesRoom) return true;
                int distance = TileDistance(boss.Cell, target);
                if (distance < AwarenessGainDistance && (CanStrike(boss.Cell, target) || FamiliarHasSight(boss.Cell, target)))
                    return true;
                return previouslyAware && distance < AwarenessLossDistance && FamiliarHasSight(boss.Cell, target);
            }
            if (CanSee(kohCell)) return true;
            if (_familiar && _familiarActor != null && _familiarHealth > 0 && _familiarActor.Hp > 0 &&
                !IsSubmerged(_familiarActor) && !IsInvisible(_familiarActor) &&
                !_manoevaDisguised.ContainsKey(_familiarActor) && CanSee(_familiarCell)) return true;
            var blue = _blueCollarAlly;
            if (blue != null && blue.View && blue.Actor != null && blue.Actor.Hp > 0 &&
                !IsSubmerged(blue.Actor) && !IsInvisible(blue.Actor) &&
                !_manoevaDisguised.ContainsKey(blue.Actor) && CanSee(blue.Cell)) return true;
            for (int i = 0; i < _thrownEggs.Count; i++)
            {
                var ally = _thrownEggs[i];
                if (ally.View && ally.Turns > 0 && ally.Actor != null && ally.Actor.Hp > 0 &&
                    !IsSubmerged(ally.Actor) && !IsInvisible(ally.Actor) && CanSee(ally.Cell)) return true;
            }
            return false;
        }

        // Bosses without sight of Koh or a familiar hold inside their room; if caught in a corridor, walk to the nearest room and stay there.
        private Vector2Int BossIdleStep(ActorRecord actor, Vector2Int from, Func<Vector2Int, bool> open)
        {
            if (!UsesManagedTowerLayout || ActorRoomAt(from) >= 0) return Vector2Int.zero;
            _bossRoomOpen.Clear();
            _pathSeen.Clear();
            _pathSeen.Add(from);
            for (int heading = 0; heading < 8; heading++)
            {
                var step = HeadingStep(heading);
                var next = from + step;
                if (!CanTowerStep(from, step, actor) || next == _stairCell || IsSacredTile(next) || next == _enemyStepKoh)
                    continue;
                if (ActorRoomAt(next) >= 0) return open(step) ? step : Vector2Int.zero;
                if (_pathSeen.Add(next)) _bossRoomOpen.Enqueue((next, step));
            }
            while (_bossRoomOpen.Count > 0)
            {
                var (cell, firstStep) = _bossRoomOpen.Dequeue();
                for (int heading = 0; heading < 8; heading++)
                {
                    var step = HeadingStep(heading);
                    var next = cell + step;
                    if (!CanTowerStep(cell, step, actor) || next == _stairCell || IsSacredTile(next) || !_pathSeen.Add(next))
                        continue;
                    if (ActorRoomAt(next) >= 0) return open(firstStep) ? firstStep : Vector2Int.zero;
                    _bossRoomOpen.Enqueue((next, firstStep));
                }
            }
            return Vector2Int.zero;
        }

        private Vector2Int EnemyMoveStep(CreatureState creature, bool hasTarget, Vector2Int targetCell, bool aware,
            Vector2Int kohCell, Vector2Int? summonCell, Vector2Int? reserved, bool confused, bool blind)
        {
            var actor = creature.Actor;
            var from = creature.Cell;
            var Open = EnemyStepTest(actor, from, kohCell, summonCell, reserved);
            if (confused)
            {
                for (int heading = 0; heading < 8; heading++)
                {
                    var neighbour = from + HeadingStep(heading);
                    if (neighbour == kohCell || CellClaimed(neighbour, actor)) return Vector2Int.zero;
                }
                return TurnedStep(actor, RollActorRange(8), Open);
            }
            if (creature.Boss && !hasTarget && !aware) return BossIdleStep(actor, from, Open);
            if (blind)
            {
                int heading = CurrentHeading(actor);
                var ahead = from + HeadingStep(heading);
                return ahead == kohCell || CellClaimed(ahead, actor) ? Vector2Int.zero : TurnedStep(actor, heading, Open);
            }
            if (hasTarget) return ApproachStep(actor, from, targetCell, Open);
            if (aware) return CanStrike(from, kohCell) ? Vector2Int.zero : ApproachStep(actor, from, kohCell, Open);
            return RouteStep(actor, from, Open);
        }

        // State for the cached delegate: a capturing lambda allocated a closure and a delegate for
        // every creature on every phase. Valid until the next actor is planned.
        private Func<Vector2Int, bool> EnemyStepTest(ActorRecord actor, Vector2Int from, Vector2Int kohCell,
            Vector2Int? summonCell, Vector2Int? reserved)
        {
            _enemyStepActor = actor;
            _enemyStepFrom = from;
            _enemyStepKoh = kohCell;
            _enemyStepSummon = summonCell;
            _enemyStepReserved = reserved;
            return _enemyStepOpen ??= EnemyStepOpen;
        }

        private ActorRecord _enemyStepActor;
        private Vector2Int _enemyStepFrom, _enemyStepKoh;
        private Vector2Int? _enemyStepSummon, _enemyStepReserved;
        private Func<Vector2Int, bool> _enemyStepOpen;

        private bool EnemyStepOpen(Vector2Int step)
        {
            var from = _enemyStepFrom;
            var next = from + step;
            return CanTowerStep(from, step, _enemyStepActor) && next != _stairCell && !IsSacredTile(next) && next != _enemyStepKoh &&
                next != _enemyStepSummon && next != _enemyStepReserved && !CellClaimed(next, _enemyStepActor);
        }

        // The prebuilt resolver rejects a diagonal that passes any unwalkable tile (only Koh is exempt).
        // Retail asks for what CanTowerStep already checks, so open those corners while it resolves.
        // While a phase is planned, blows already land but nobody has moved yet: a monster born from a blow must
        // stay out of the tiles the others are walking to, and hold its own for those planned after it.
        private bool IsReservedThisTurn(Vector2Int cell)
        {
            if (!_planningTurn) return false;
            if (_sequentialSummonCell == cell) return true;
            for (int i = 0; i < _turnIntents.Count; i++)
            {
                var intent = _turnIntents[i];
                if (intent.Action == CoreAction.Move && intent.Actor != null &&
                    intent.Actor.TileX + intent.DeltaX == cell.x && intent.Actor.TileY + intent.DeltaY == cell.y) return true;
            }
            return false;
        }

        private void ReserveSpawnTile(ActorRecord actor)
        {
            if (_planningTurn) AddIntent(actor, Vector2Int.zero, CoreTurns.PriorityMonster);
        }

        private readonly HashSet<Vector2Int> _intentOrigins = new();

        // The turn resolver refuses two actors on one tile, which would stop the game on every following turn.
        // Nothing should cause it; if something does, the later one is moved to a free tile beside it.
        private void SeparateSharedTiles()
        {
            _intentOrigins.Clear();
            bool overlap = false;
            for (int i = 0; i < _turnIntents.Count; i++)
            {
                var actor = _turnIntents[i].Actor;
                if (actor == null || _intentOrigins.Add(new Vector2Int(actor.TileX, actor.TileY))) continue;
                overlap = true;
                break;
            }
            if (!overlap) return;

            for (int i = 1; i < _turnIntents.Count; i++)
            {
                var actor = _turnIntents[i].Actor;
                int creature = actor == null ? -1 : CreatureIndexOf(actor);
                if (creature < 0) continue;
                for (int j = 0; j < _turnIntents.Count; j++)
                {
                    var other = _turnIntents[j].Actor;
                    if (j == i || other == null || other == actor || other.TileX != actor.TileX || other.TileY != actor.TileY ||
                        (j > i && CreatureIndexOf(other) >= 0)) continue;
                    var state = _creatures[creature];
                    if (NearestFreeTile(state.Cell) is not { } free) break;
                    Debug.LogWarning($"Two actors shared tile {state.Cell}; moved {TowerCombatName(actor)} to {free}.");
                    state.Cell = free;
                    _creatures[creature] = state;
                    SetActorCell(actor, free);
                    if (state.View) state.View.transform.position = CellPosition(free);
                    _creatureFroms[actor] = CellPosition(free);
                    _creatureFromCells[actor] = free;
                    break;
                }
            }
        }

        private Vector2Int? NearestFreeTile(Vector2Int from)
        {
            for (int radius = 1; radius <= 6; radius++)
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != radius) continue;
                        var cell = from + new Vector2Int(x, y);
                        if (!InsideMap(cell) || _walls.Contains(cell) || _npcCells.Contains(cell) || cell == _stairCell ||
                            BellCellOccupied(cell) || (_blueCollarAlly?.View && cell == _blueCollarAlly.Cell)) continue;
                        bool planned = false;
                        for (int i = 0; i < _turnIntents.Count && !planned; i++)
                        {
                            var intent = _turnIntents[i];
                            planned = intent.Actor != null && intent.Actor.TileX + intent.DeltaX == cell.x && intent.Actor.TileY + intent.DeltaY == cell.y;
                        }
                        if (!planned) return cell;
                    }
            return null;
        }

        private void ResolveActorTurn()
        {
            _planningTurn = false;
            SeparateSharedTiles();
            _openedCorners.Clear();
            foreach (var intent in _turnIntents)
            {
                if (intent.Action != CoreAction.Move || intent.DeltaX == 0 || intent.DeltaY == 0 ||
                    intent.Actor == _playerActor) continue;
                var from = new Vector2Int(intent.Actor.TileX, intent.Actor.TileY);
                if (!CanTowerStep(from, new Vector2Int(intent.DeltaX, intent.DeltaY))) continue;
                OpenCorner(from.x + intent.DeltaX, from.y);
                OpenCorner(from.x, from.y + intent.DeltaY);
            }
            try { CoreTurns.ResolveTurn(_turnIntents, _turnGrid, _playerActor); }
            finally
            {
                for (int i = _openedCorners.Count - 1; i >= 0; i--)
                {
                    var (x, y, tile) = _openedCorners[i];
                    _turnGrid.Grid[y, x] = tile;
                }
            }
        }

        private void OpenCorner(int x, int y)
        {
            var tile = _turnGrid.Grid[y, x];
            if (tile != CoreDungeon.TileType.Wall) return;
            _openedCorners.Add((x, y, tile));
            _turnGrid.Grid[y, x] = CoreDungeon.TileType.Floor;
        }
    }
}
