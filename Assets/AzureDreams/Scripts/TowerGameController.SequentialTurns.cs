using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum TowerActionPhase { Koh, Familiars, Monsters, QuickMonsters }
        private TowerActionPhase _towerActionPhase;
        private bool _sequentialExecuteCommands, _sequentialFamiliarCasting;
        private Vector2Int? _sequentialSummonCell;
        private ActorRecord _sequentialMixCaster;
        private bool _finishSequentialImmediately;
        private bool _partyWalkingTurn;
        private bool FamiliarActionPhase => _towerActionPhase == TowerActionPhase.Familiars ||
            (_towerActionPhase == TowerActionPhase.Koh && _partyWalkingTurn);
        private int _towerActionTurnNumber;
        private Vector3 _towerTurnPlayerFrom;

        // Hasted monsters (Speed status, Picket, Quick talent) take a second full decision after every
        // monster has acted (native: speed adds a pending turn update, the actor runs its selector again).
        // A custom-cadence boss opts out so its requested act/rest rhythm stays exact.
        private bool _quickMonsterPhasePending;
        private bool FinalTowerActionPhase => _towerActionPhase == TowerActionPhase.QuickMonsters ||
            (_towerActionPhase == TowerActionPhase.Monsters && !_quickMonsterPhasePending);

        private bool TakesQuickMonsterTurn(CreatureState creature) =>
            creature.Health > 0 && creature.Actor.Hp > 0 && MovementSpeedTurns(creature.Actor) > 0 &&
            !HasCustomBossCadence(creature.Actor) && !IsNyuelBoss(creature.Actor) && creature.Actor != _snowBlue && creature.Actor != _snowRed &&
            !_enemyStolenItems.ContainsKey(creature.Actor) && creature.Actor != _landingMonster &&
            creature.Actor.Species != RockSpecies && !(_uBoatChasing && creature.Actor == _selfiEncounterMonster) &&
            (_holyBellTurns <= 0 || creature.Boss);

        private bool AnyQuickMonster()
        {
            for (int i = 0; i < _creatures.Count; i++)
                if (TakesQuickMonsterTurn(_creatures[i])) return true;
            return false;
        }

        private void BeginSequentialTowerTurn(bool executeCommands, bool familiarCasting, Vector2Int? summonCell)
        {
            // Per-phase snapshots are overwritten while resolving familiars/monsters.
            // Arrival pickup must retain the position at the start of Koh's action.
            _towerTurnPlayerFrom = _player.transform.position;
            _towerActionPhase = TowerActionPhase.Koh;
            _sequentialExecuteCommands = executeCommands;
            _sequentialFamiliarCasting = familiarCasting;
            _sequentialSummonCell = summonCell;
            _sequentialMixCaster = null;
            _finishSequentialImmediately = false;
            _partyWalkingTurn = false;
            _quickMonsterPhasePending = false;
            _wokenByPartyThisTurn.Clear();
        }

        private void AdvanceSequentialTowerTurn()
        {
            ClearSpellPresentation();
            float movementCarry = _turnCarry;
            bool distantMovementOnly = _partyWalkingTurn && (_quickTowerStep || _towerRunningStep) &&
                !HasNearbyPartyMonster(_playerCell);
            _towerActionPhase = _towerActionPhase switch
            {
                TowerActionPhase.Koh when !_partyWalkingTurn => TowerActionPhase.Familiars,
                TowerActionPhase.Monsters => TowerActionPhase.QuickMonsters,
                _ => TowerActionPhase.Monsters
            };
            if (_towerActionPhase == TowerActionPhase.Monsters) _quickMonsterPhasePending = AnyQuickMonster();
            // Previous effects and deaths have already been resolved. Only surviving actors
            // are present when the next phase plans its actions and spends its MP.
            CommitTowerTurnPhase(Vector2Int.zero, null, Vector2Int.zero,
                _sequentialFamiliarCasting, _sequentialSummonCell, continuing: true);
            if (_planningEarly) return; // drawn together with Koh's step (PlanMonstersWithKohsStep)
            if (_finishSequentialImmediately && _turnBusy) TickTurnPresentation(float.MaxValue);
            else if (_turnBusy && MonstersOnlyWalk())
            {
                // Nothing to wait for: Koh can already take his next step.
                ResolveMonsterWalk();
                if (!_turnBusy) _turnCarry = movementCarry;
            }
            else if (_turnBusy && (!SequentialPhaseHasPresentation() ||
                (distantMovementOnly && !HasNearbyPartyMonster(_playerCell) &&
                    !SequentialPhaseHasEffects())))
            {
                // Distant monsters still take their logical turn, but do not stall held walking.
                // A hasted one (Picket, Quick) far away adds its second decision silently as well.
                TickTurnPresentation(_turnDuration * 2f);
                if (!_turnBusy && _partyWalkingTurn) _turnCarry = movementCarry;
            }
        }

        // Actor presence alone does not justify a pause (Stay, sleep, blocked movement).
        // Resolve even a silent phase normally so its effects/deaths/counters are preserved.
        private bool SequentialPhaseHasPresentation()
        {
            if (SequentialPhaseHasEffects()) return true;
            if (_familiar && _familiarFrom != CellPosition(_familiarCell)) return true;
            if (_blueCollarAlly?.View && _blueFamiliarFrom != CellPosition(_blueCollarAlly.Cell)) return true;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].View && CreatureTurnOrigin(_creatures[i]) != CellPosition(_creatures[i].Cell)) return true;
            // Damage may lack a view in isolated tests or during a streamed sprite swap.
            return _pendingPlayerDamage != 0 || _pendingFamiliarDamage != 0 || _pendingBlueCollarDamage != 0 ||
                HasSeenCreatureHit();
        }
        private bool SequentialPhaseHasEffects() =>
            _monsterSpriteActions.Count > 0 || _kewneActions.Count > 0 || _spellCues.Count > 0 ||
            _pendingEnemyThefts.Count > 0 || _pendingSpeciesEffects.Count > 0 ||
            _pendingIceBoulders.Count > 0 || _pendingRocks.Count > 0 ||
            _pendingPlayerDamage != 0 || _pendingFamiliarDamage != 0 || _pendingBlueCollarDamage != 0 ||
            HasSeenCreatureHit();

        // Use tile distance and include both collars: a monster beside a lagging familiar is still nearby.
        private bool HasNearbyPartyMonster(Vector2Int kohDestination)
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0 || creature.Actor.Hp == 0 || creature.Actor.Species is >= 0x33 and <= 0x36) continue;
                var cell = creature.Cell;
                if (TileDistance(cell, _playerCell) <= CombatMovementRadius ||
                    TileDistance(cell, kohDestination) <= CombatMovementRadius ||
                    (_familiar && _familiarHealth > 0 && TileDistance(cell, _familiarCell) <= CombatMovementRadius) ||
                    (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 &&
                        TileDistance(cell, _blueCollarAlly.Cell) <= CombatMovementRadius)) return true;
                for (int j = 0; j < _thrownEggs.Count; j++)
                    if (_thrownEggs[j].View && _thrownEggs[j].Actor.Hp > 0 &&
                        TileDistance(cell, _thrownEggs[j].Cell) <= CombatMovementRadius) return true;
            }
            return false;
        }
    }
}
