using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Walking near monsters without stop-and-go (owner, 2026-12-30). The order of decisions is unchanged:
    // Koh, familiars, monsters. When Koh only walks, the monsters decide as soon as his step is committed
    // (already against the tile he is going to) and everyone is drawn walking together. A monster that acts
    // from a distance is drawn acting after he arrives. PlanMonstersWithKohsStep says when this is not
    // possible; then the monsters decide on his arrival and, if they only walk, their views follow him.
    public sealed partial class TowerGameController
    {
        private const float NearStepFactor = 0.8f; // about 150 ms a tile at the tower's animation speed
        private bool _nearWalkStep;

        // Logical tile of every creature when the phase was planned: a trailing view still stands on an
        // older tile, so what a monster stepped on cannot be read from it.
        private readonly Dictionary<ActorRecord, Vector2Int> _creatureFromCells = new();
        private readonly Dictionary<ActorRecord, Vector2Int> _trailMids = new();
        private readonly Dictionary<ActorRecord, Vector3> _trailLast = new();
        private bool _trailMonsters; // the tick now resolving leaves monster views where they are
        private bool _trailing;
        private float _trailElapsed;

        private float TrailDuration => _turnDuration * NearStepFactor;

        private bool CreatureEntered(CreatureState creature) =>
            _creatureFromCells.TryGetValue(creature.Actor, out var from) && from != creature.Cell;

        /// <summary>The tile a two-tile walk goes through, so its view does not cut the corner.</summary>
        private bool TryWalkMiddle(ActorRecord actor, Vector2Int cell, out Vector2Int middle) =>
            _thiefMidCells.TryGetValue(actor, out middle) ||
            (_trailMids.TryGetValue(actor, out middle) && TileDistance(middle, cell) == 1);

        private bool MonstersAct() => SequentialPhaseHasEffects() || _deferredAct ||
            _jumpBlue || _jumpRed || _runningNyuel != null || _specialPresentationDuration > 0f ||
            _pendingSpineWalls.Count > 0 || _pendingMonsterStatuses.Count > 0 || _pendingAttackDowns.Count > 0 ||
            _turnEvasions.Count > 0 || // a missed blow may have no sprite action of its own (Guy, Ghosh)
            _speciesActionMessages != null;

        private bool MonsterEntersTrap()
        {
            for (int i = 0; i < _creatures.Count; i++)
                if (CreatureEntered(_creatures[i]) && TrapAt(_creatures[i].Cell) is { IsActive: true }) return true;
            return false;
        }

        private bool MonstersOnlyWalk() => _partyWalkingTurn && !_finishSequentialImmediately && !_uBoatChasing &&
            !MonstersAct() && !MonsterEntersTrap();

        // ---- Monsters walking in the same step as Koh ----
        private bool _planningEarly;   // monsters are deciding before Koh is drawn moving
        private bool _walkingTogether; // the phase now drawn starts with everybody's walk
        private bool _deferredAct;
        private readonly List<System.Action> _deferredShows = new();

        private float WalkStepDuration => _turnDuration * (_towerRunningStep ? RunStepFactor :
            _quickTowerStep ? QuietStepFactor : _nearWalkStep ? NearStepFactor : 1f);

        private bool ActiveTrapUnderFamiliars() =>
            (_familiar && TrapAt(_familiarCell) is { IsActive: true }) ||
            (_blueCollarAlly?.View && TrapAt(_blueCollarAlly.Cell) is { IsActive: true });

        /// <summary>Koh's phase holds nothing but walking whose end is already known.</summary>
        private bool CanPlanMonstersEarly()
        {
            if (!_turnBusy || !_partyWalkingTurn || _towerActionPhase != TowerActionPhase.Koh || _uBoatChasing ||
                _releasedView || _failedLiftTurn || _pendingUseItem || _pendingItemCommand != null || MonstersAct() ||
                !EnteredTowerCell(_playerFrom, _playerCell) ||
                IsSapphireIceTile(_playerCell) || // he slides on: his tile is only known on arrival
                TrapAt(_playerCell) is { IsActive: true } || ActiveTrapUnderFamiliars() ||
                (_pushedEggAlly != null && _pushedEggAlly != _blueCollarAlly)) return false;
            for (int i = 0; i < _thrownEggs.Count; i++)
                if (_thrownEggs[i] != _blueCollarAlly) return false;
            bool living = false;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                // Bosses and story opponents show some of their moves the moment they decide on them.
                if (creature.Boss || creature.Actor.Species == (byte)BeldoBossSpecies || CreatureEntered(creature)) return false;
                living |= creature.Health > 0;
            }
            return living && !_ghoshDuelActive && !MonsterBesideParty(quickOnly: false);
        }

        /// <summary>A monster able to act stands beside the party: its blow starts from Koh's arrival.</summary>
        private bool MonsterBesideParty(bool quickOnly)
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0 || ItemImmobilized(creature.Actor) || creature.Actor.Species is >= 0x33 and <= 0x36 ||
                    (quickOnly && !TakesQuickMonsterTurn(creature))) continue;
                if (TileDistance(creature.Cell, _playerCell) <= 1 ||
                    (_familiar && _familiarHealth > 0 && TileDistance(creature.Cell, _familiarCell) <= 1) ||
                    (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 &&
                        TileDistance(creature.Cell, _blueCollarAlly.Cell) <= 1)) return true;
            }
            return false;
        }

        private void PlanMonstersWithKohsStep()
        {
            if (!CanPlanMonstersEarly()) return;
            while (true)
            {
                // Nothing of this phase is left to show or apply, so the next group can decide now.
                _messageBeforeSpellResolution = _message;
                _planningEarly = true;
                try { ResolveTowerTurnEffects(); }
                finally { _planningEarly = false; }
                if (!_turnBusy) return;
                _walkingTogether = true;
                for (int i = 0; i < _creatures.Count; i++)
                {
                    var creature = _creatures[i];
                    if (creature.View && CreatureEntered(creature) && !_thiefMidCells.ContainsKey(creature.Actor) &&
                        EnteredTowerCell(creature.View.transform.position, _creatureFromCells[creature.Actor]))
                        _trailMids[creature.Actor] = _creatureFromCells[creature.Actor];
                }
                // A hasted monster's second walk joins in too; a second decision beside the party waits.
                if (FinalTowerActionPhase || MonstersAct() || MonsterEntersTrap() || MonsterBesideParty(quickOnly: true)) break;
            }
            PresentTurnLocomotion(0f);
        }

        /// <summary>Draws the shared walk. False while it lasts; afterwards the phase goes on as usual.</summary>
        private bool AdvanceWalkTogether(ref float deltaTime, out bool onlyWalk)
        {
            onlyWalk = false;
            float duration = Mathf.Max(0.02f, WalkStepDuration);
            float t = Mathf.Clamp01(_turnElapsed / duration);
            if (_player) _player.transform.position = TowerStepPosition(_playerFrom, _playerCell, t);
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].View) _creatures[i].View.transform.position = CreaturePresentationPosition(_creatures[i],
                    _pendingEnemyThefts.Contains(_creatures[i].Actor) ? 0f : t);
            if (_familiar) _familiar.transform.position = TowerStepPosition(_familiarFrom, _familiarCell, t);
            if (_blueCollarAlly?.View)
                _blueCollarAlly.View.transform.position = TowerStepPosition(_blueFamiliarFrom, _blueCollarAlly.Cell, t);
            PresentTurnLocomotion(t);
            PresentCarry(t);
            if (t < 1f) return false;
            _walkingTogether = false;
            EndTrail();
            _thiefMidCells.Clear();
            // Everyone has arrived: what follows is a phase in which nobody walks.
            _playerFrom = CellPosition(_playerCell);
            if (_familiar) _familiarFrom = CellPosition(_familiarCell);
            if (_blueCollarAlly?.View) _blueFamiliarFrom = CellPosition(_blueCollarAlly.Cell);
            for (int i = 0; i < _creatures.Count; i++) _creatureFroms[_creatures[i].Actor] = CellPosition(_creatures[i].Cell);
            _turnHopState = 0;
            onlyWalk = !MonstersAct();
            if (!onlyWalk)
            {
                deltaTime = Mathf.Max(0f, _turnElapsed - duration);
                _turnElapsed = deltaTime;
            }
            FlushDeferredShows();
            return true;
        }

        // Apart from their callers on purpose: a lambda that captures parameters allocates on every entry of its method.
        private void DeferSound(RetailSfx sound, float gain, Vector3? at) =>
            _deferredShows.Add(() => PlayRetailSound(sound, gain, at));

        private void DeferFx(GameObject prefab, Vector3 position, float? animationSpeed) =>
            _deferredShows.Add(() => SpawnFx(prefab, position, animationSpeed));

        private void DeferAction(GameObject actor, Vector2Int direction, bool casting, int? targetHeight, RetailSfx? sound, bool silent)
        {
            _deferredAct = true;
            _deferredShows.Add(() => QueueMonsterSpriteAction(actor, direction, casting, targetHeight, sound, silent));
        }

        private void DeferKiller(GameObject actor, Vector2Int direction)
        {
            _deferredAct = true;
            _deferredShows.Add(() => BeginKillerPresentation(actor, direction));
        }

        private void DeferGolem(GameObject actor, Vector2Int from, Vector2Int direction)
        {
            _deferredAct = true;
            _deferredShows.Add(() => BeginGolemPresentation(actor, from, direction));
        }

        private void FlushDeferredShows()
        {
            FlushDeferredGlows();
            _deferredAct = false;
            for (int i = 0; i < _deferredShows.Count; i++) _deferredShows[i]();
            _deferredShows.Clear();
        }

        /// <summary>Resolves a walk-only monster phase now; the views catch up while play goes on.</summary>
        private void ResolveMonsterWalk()
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (!creature.View || !CreatureEntered(creature)) continue;
                if (_thiefMidCells.TryGetValue(creature.Actor, out var planned)) _trailMids[creature.Actor] = planned;
                // A hasted monster's second walk starts on a tile its view has not reached yet.
                else if (EnteredTowerCell(creature.View.transform.position, _creatureFromCells[creature.Actor]))
                    _trailMids[creature.Actor] = _creatureFromCells[creature.Actor];
            }
            _trailMonsters = true;
            TickTurnPresentation(_turnDuration * 2f);
            _trailMonsters = false;
        }

        private void BeginTrail()
        {
            _trailing = true;
            _trailElapsed = 0f;
            _trailLast.Clear();
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].View) _trailLast[_creatures[i].Actor] = _creatures[i].View.transform.position;
        }

        // The next phase starts from wherever the views are now.
        private void AbsorbTrail()
        {
            if (_trailing && _trailElapsed >= TrailDuration * 0.5f) _trailMids.Clear();
            _trailing = false;
        }

        private void EndTrail()
        {
            _trailing = false;
            _trailMids.Clear();
        }

        /// <summary>Finishes the monsters' walk when Koh does not take another step.</summary>
        private void TickTrailingMonsters(float deltaTime)
        {
            if (!_trailing) return;
            if (_area != Area.Tower) { EndTrail(); return; }
            if (_turnBusy && !_spellPresentationStarted) return;
            _trailElapsed += deltaTime;
            float t = Mathf.Clamp01(_trailElapsed / TrailDuration);
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (!creature.View || !_trailLast.TryGetValue(creature.Actor, out var last)) continue;
                // Lifted, warped or placed by something else meanwhile: that position wins.
                if (creature.View.transform.position != last) { _trailLast.Remove(creature.Actor); continue; }
                var delta = CreaturePresentationDelta(creature, t);
                if (delta.sqrMagnitude <= 0.000001f) continue;
                creature.View.transform.position = CreaturePresentationPosition(creature, t);
                _trailLast[creature.Actor] = creature.View.transform.position;
                if (creature.Locomotion) creature.Locomotion.Present(delta, t, t < 1f);
            }
            if (t >= 1f) EndTrail();
        }

        // Held walking no longer has gaps near monsters, so it pauses for a moment when something the player
        // should react to happens. A new press or another direction walks on at once.
        private const float HeldWalkPauseSeconds = 0.25f;
        private const float HeldWalkHitCooldown = 2f;
        private readonly HashSet<ActorRecord> _noticedMonsters = new();
        private bool _kohStruck;
        private float _heldWalkPauseUntil, _heldWalkHitReady;
        private Vector2 _heldWalkPauseDirection;

        private void NoticeWalkDanger(Vector2 held)
        {
            bool danger = false;
            if (_kohStruck && Time.time >= _heldWalkHitReady)
            {
                danger = true;
                _heldWalkHitReady = Time.time + HeldWalkHitCooldown;
            }
            _kohStruck = false;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0 || creature.Actor.Species is >= 0x33 and <= 0x36 ||
                    TileDistance(creature.Cell, _playerCell) > CombatMovementRadius ||
                    _noticedMonsters.Contains(creature.Actor) || IsInvisible(creature.Actor) || IsSubmerged(creature.Actor) ||
                    !MinimapHasSight(creature.Cell)) continue;
                _noticedMonsters.Add(creature.Actor);
                danger = true;
            }
            if (!danger || held.sqrMagnitude < 0.5f) return;
            _heldWalkPauseDirection = held.normalized;
            _heldWalkPauseUntil = Time.time + HeldWalkPauseSeconds;
        }

        private bool HeldWalkPaused(Vector2 direction)
        {
            if (_heldWalkPauseUntil <= 0f) return false;
            if (Time.time < _heldWalkPauseUntil && direction.sqrMagnitude >= 0.5f &&
                Vector2.Dot(direction.normalized, _heldWalkPauseDirection) > 0.9f) return true;
            _heldWalkPauseUntil = 0f;
            return false;
        }

        private void ClearWalkTogether()
        {
            EndTrail();
            _walkingTogether = _deferredAct = false;
            _deferredShows.Clear();
            _trailLast.Clear();
            _creatureFromCells.Clear();
            _noticedMonsters.Clear();
            _nearWalkStep = _kohStruck = false;
            _heldWalkPauseUntil = 0f;
        }
    }
}
