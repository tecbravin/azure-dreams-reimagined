using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly Dictionary<ActorRecord, DungeonItemEntry> _enemyStolenItems = new();
        private readonly List<ActorRecord> _pendingEnemyThefts = new();
        private const int ThiefSearchSteps = 16;
        private const int ThiefThreatRange = 24;
        private const float TheftDashSeconds = 0.45f;
        private const float TheftDashShare = 0.3f;
        private const float TheftDashReach = 0.7f;
        // Planned second tile of each escaping thief this turn (zero: only one), and the corner it walks through.
        private readonly Dictionary<ActorRecord, Vector2Int> _thiefFollowUps = new();
        private readonly Dictionary<ActorRecord, Vector2Int> _thiefMidCells = new();
        private readonly Dictionary<Vector2Int, int> _thiefKohDistance = new();
        private readonly Dictionary<Vector2Int, (Vector2Int Previous, int Steps)> _thiefPaths = new();
        private readonly Queue<Vector2Int> _thiefSearch = new();

        private static bool CanEnemyStealItem(DungeonItemEntry item) => item != null &&
            item.Kind != 0 && item.Kind != ItemSystem.Kind.Familiar &&
            (!Inventory.IsGear(item) || (item.Flags & Inventory.WornMask) == 0);

        private bool TryQueuePicketTheft(CreatureState creature, Vector2Int kohCell, bool canAct)
        {
            // Retail select_creature_action_and_target: empty-handed, next to Koh,
            // roll_actor_flag_once(..., 2), then special action 0x8009.
            if (!canAct || creature.Actor.Species != (byte)MonsterSpecies.PICKET ||
                creature.CarriesWaterMedal || creature.GoldenPicket || _enemyStolenItems.ContainsKey(creature.Actor) ||
                SpeciesDistance(creature.Cell, kohCell) != 1 || IsSacredTile(kohCell) ||
                !CanTowerStep(creature.Cell, kohCell - creature.Cell) ||
                !RollSpeciesAiOnce(creature.Actor, 2)) return false;
            _pendingEnemyThefts.Add(creature.Actor);
            QueueMonsterSpriteAction(creature.View, kohCell - creature.Cell, sound: RetailSfx.PicketDash);
            SpendMonsterMp(creature.Actor, 512); // retail spend_actor_mp(0x200) at the end of the theft
            return true;
        }

        private bool TryStealPlayerItem(ActorRecord thief)
        {
            if (thief == null || _enemyStolenItems.ContainsKey(thief)) return false;
            var items = _runInventory?.DungeonItems;
            if (items == null || items.Count == 0) return false;
            // Steal-proof familiar (is_linked_entity_flagged_80000): Koh's bag cannot be robbed.
            if (IsTraitProtected(_playerActor, StealProofTalent)) return false;
            // A protected randomly selected slot makes the attempt fail, as in move_eligible_item.
            int index = RollSpawnRange(items.Count);
            var item = items[index];
            if (!CanEnemyStealItem(item) || !_runInventory.ConsumeDungeonItem(index, item.Kind)) return false;
            _enemyStolenItems.Add(thief, item);
            PlayRetailSound(RetailSfx.Pickup, at: TowerActorPosition(thief));
            AddSpeciesMessage(T($"{TowerCombatName(thief)} stole {InventoryItemName(item)}!",
                $"{TowerCombatName(thief)} roubou {InventoryItemName(item)}!"));
            return true;
        }

        private void ResolveEnemyThefts()
        {
            foreach (var thief in _pendingEnemyThefts)
            {
                int index = CreatureIndexOf(thief);
                if (index < 0) continue;
                var cell = _creatures[index].Cell;
                if (SpeciesDistance(cell, _playerCell) != 1 || !CanTowerStep(cell, _playerCell - cell)) continue;
                if (!TryStealPlayerItem(thief))
                    AddSpeciesMessage(T($"{TowerCombatName(thief)} could not steal an item.",
                        $"{TowerCombatName(thief)} não conseguiu roubar um item."));
            }
            _pendingEnemyThefts.Clear();
        }

        // Escape (user rule): a monster that stole an item runs from Koh with its own movement and only
        // fights when cornered. It looks for a spot it can reach before Koh does, following the floor's
        // walkable paths, so it goes around corners instead of stopping at the first wall.
        private bool TryPlanThiefEscape(CreatureState thief, Vector2Int kohCell, Vector2Int? reserved,
            out Vector2Int first, out Vector2Int second)
        {
            first = second = Vector2Int.zero;
            var from = thief.Cell;
            // A hasted monster (Picket's innate Quick) covers two tiles per turn.
            int speed = MovementSpeedTurns(thief.Actor) > 0 ? 2 : 1;
            MapWalkingDistanceFromKoh(kohCell);
            // Pressed: an enemy can hit the thief where it stands, so staying is not an option.
            var best = from;
            int bestScore = ThiefIsPressed(from) ? int.MinValue : ThiefRefugeScore(from, 0);
            _thiefPaths.Clear();
            _thiefSearch.Clear();
            _thiefPaths[from] = (from, 0);
            _thiefSearch.Enqueue(from);
            while (_thiefSearch.Count > 0)
            {
                var cell = _thiefSearch.Dequeue();
                int steps = _thiefPaths[cell].Steps + 1;
                if (steps > ThiefSearchSteps) continue;
                // All eight normal movement directions; no teleport, wall or height bypass.
                foreach (var step in FormationDirections)
                {
                    var next = cell + step;
                    if (_thiefPaths.ContainsKey(next) || !CanTowerStep(cell, step) ||
                        !ThiefCanEnter(next, kohCell, reserved)) continue;
                    int koh = WalkingDistanceFromKoh(next);
                    bool safe = koh >= 2 && (steps + speed - 1) / speed <= koh - 1;
                    // It may slip past Koh in the middle of a turn, but never ends one where he catches it.
                    if (steps >= speed && !safe) continue;
                    _thiefPaths[next] = (cell, steps);
                    _thiefSearch.Enqueue(next);
                    if (!safe) continue;
                    int score = ThiefRefugeScore(next, steps);
                    if (score <= bestScore) continue;
                    best = next;
                    bestScore = score;
                }
            }
            if (best == from) return false;
            var node = best;
            while (_thiefPaths[node].Steps > 2) node = _thiefPaths[node].Previous;
            if (_thiefPaths[node].Steps == 2)
            {
                var middle = _thiefPaths[node].Previous;
                first = middle - from;
                if (speed > 1) second = node - middle;
            }
            else first = node - from;
            return true;
        }

        private void MapWalkingDistanceFromKoh(Vector2Int kohCell)
        {
            _thiefKohDistance.Clear();
            _thiefSearch.Clear();
            _thiefKohDistance[kohCell] = 0;
            _thiefSearch.Enqueue(kohCell);
            while (_thiefSearch.Count > 0)
            {
                var cell = _thiefSearch.Dequeue();
                int distance = _thiefKohDistance[cell] + 1;
                if (distance > ThiefThreatRange) continue;
                foreach (var step in FormationDirections)
                {
                    var next = cell + step;
                    if (_thiefKohDistance.ContainsKey(next) || !CanTowerStep(cell, step)) continue;
                    _thiefKohDistance[next] = distance;
                    _thiefSearch.Enqueue(next);
                }
            }
        }

        private int WalkingDistanceFromKoh(Vector2Int cell) =>
            _thiefKohDistance.TryGetValue(cell, out int distance) ? distance : ThiefThreatRange + 1;

        // Farther from Koh is better; between similar spots prefer open ground and avoid dead ends.
        private int ThiefRefugeScore(Vector2Int cell, int steps)
        {
            int exits = 0;
            foreach (var step in FormationDirections)
                if (CanTowerStep(cell, step)) exits++;
            return WalkingDistanceFromKoh(cell) * 10 + exits - steps - (exits <= 1 ? 15 : 0);
        }

        private bool ThiefCanEnter(Vector2Int cell, Vector2Int kohCell, Vector2Int? reserved) =>
            cell != kohCell && cell != reserved && cell != _stairCell && !IsSacredTile(cell) &&
            CreatureAt(cell) < 0 && !(_familiar && cell == _familiarCell) &&
            !LivingEggAllyAt(cell) && !MoveIntentEnters(cell);

        private bool LivingEggAllyAt(Vector2Int cell)
        {
            for (int i = 0; i < _thrownEggs.Count; i++)
                if (_thrownEggs[i].View && _thrownEggs[i].Actor.Hp > 0 && _thrownEggs[i].Cell == cell) return true;
            return false;
        }

        private bool MoveIntentEnters(Vector2Int cell)
        {
            for (int i = 0; i < _turnIntents.Count; i++)
            {
                var intent = _turnIntents[i];
                if (intent.Actor != _playerActor && intent.Action == AzureDreams.Core.MonsterAI.ActionType.Move &&
                    intent.Actor.TileX + intent.DeltaX == cell.x && intent.Actor.TileY + intent.DeltaY == cell.y) return true;
            }
            return false;
        }

        private bool ThiefIsPressed(Vector2Int cell) => WalkingDistanceFromKoh(cell) <= 1 ||
            (_familiar && ThiefIsWithinReach(cell, _familiarCell)) ||
            _thrownEggs.Exists(ally => ally.View && ally.Actor.Hp > 0 && ThiefIsWithinReach(cell, ally.Cell));

        // Adjacent in any of the eight directions, without a wall corner in between.
        private bool ThiefIsWithinReach(Vector2Int from, Vector2Int target) =>
            SpeciesDistance(from, target) == 1 && CanTowerStep(from, target - from);

        // Walk positions for this turn: the theft dash, or a two-tile escape that turns a corner.
        private Vector3 CreaturePresentationPosition(CreatureState creature, float progress)
        {
            var origin = CreatureTurnOrigin(creature);
            if (creature.Actor == _runningNyuel)
            {
                // Reach the last victim before settling back onto the nearest free tile.
                if (creature.Cell == _chargeImpact) return TowerStepPosition(origin, creature.Cell, progress);
                if (progress < .75f) return TowerStepPosition(origin, _chargeImpact, progress / .75f);
                float settle = (progress - .75f) * 4f;
                if (AssetMode.IsReimagined) settle = Mathf.SmoothStep(0f, 1f, settle);
                return TowerStepPosition(CellPosition(_chargeImpact), creature.Cell, settle);
            }
            if ((_jumpBlue && creature.Actor == _snowBlue) || (_jumpRed && creature.Actor == _snowRed))
            {
                float horiz = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, progress) : progress;
                return Vector3.Lerp(origin, CellPosition(creature.Cell), horiz) +
                    Vector3.up * (6f * progress * (1f - progress));
            }
            if (TryWalkMiddle(creature.Actor, creature.Cell, out var middle))
            {
                if (AssetMode.IsReimagined)
                {
                    float p = Mathf.Clamp01(progress);
                    float inv = 1f - p;
                    return inv * inv * origin + 2f * inv * p * CellPosition(middle) + p * p * CellPosition(creature.Cell);
                }
                return progress < 0.5f ? TowerStepPosition(origin, middle, progress * 2f)
                    : TowerStepPosition(CellPosition(middle), creature.Cell, progress * 2f - 1f);
            }
            bool theftDash = _pendingEnemyThefts.Contains(creature.Actor);
            // Mild ease-in/out on ordinary tile movement; keep the existing turn
            // duration, endpoints and special theft dash timings unchanged.
            float walkProgress = theftDash ? progress : SmoothMonsterStepProgress(progress);
            var position = TowerStepPosition(origin, creature.Cell, walkProgress);
            if (theftDash)
            {
                // Retail action state 0x17: a quick dash at Koh, then a slower hop back to its tile.
                float reach;
                if (progress < TheftDashShare)
                {
                    float u = progress / TheftDashShare;
                    reach = AssetMode.IsReimagined ? Mathf.Sin(u * Mathf.PI * 0.5f) : u;
                }
                else
                {
                    float u = Mathf.Clamp01((1f - progress) / (1f - TheftDashShare));
                    reach = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, u) : u;
                }
                position += (CellPosition(_playerCell) - CellPosition(creature.Cell)) * (TheftDashReach * reach);
            }
            return position;
        }

        private Vector3 CreaturePresentationDelta(CreatureState creature, float progress)
        {
            var origin = CreatureTurnOrigin(creature);
            if (creature.Actor == _runningNyuel) return CellPosition(_chargeImpact) - origin;
            if (!TryWalkMiddle(creature.Actor, creature.Cell, out var middle))
                return CellPosition(creature.Cell) - origin;
            return progress < 0.5f ? CellPosition(middle) - origin : CellPosition(creature.Cell) - CellPosition(middle);
        }

        private void DropEnemyStolenItem(ActorRecord actor, Vector2Int cell)
        {
            if (_enemyStolenItems.TryGetValue(actor, out var item) && DropTowerReward(cell, item))
                _enemyStolenItems.Remove(actor);
        }
    }
}
