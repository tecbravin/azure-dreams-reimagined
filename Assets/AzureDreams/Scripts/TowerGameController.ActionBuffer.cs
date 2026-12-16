using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum BufferedTowerAction { None, Attack, Lift }
        private BufferedTowerAction _bufferedTowerAction;
        private float _bufferedTowerDeadline;
        private int _bufferedTowerFloor;
        private Vector2Int _bufferedTowerFacing;

        private void ClearTowerActionBuffer() => _bufferedTowerAction = BufferedTowerAction.None;

        private bool TowerActionBufferAllowed => _area == Area.Tower && _health > 0 && !_applicationUnfocused &&
            !_inventoryOpen && _inventoryMenu == InventoryMenu.Closed && !_settingsOpen &&
            _checkpointMenu == CheckpointMenu.Closed && !_groundItemPrompt.HasValue && _mapView != MapView.Full && !MonsterDenPlaying &&
            !_elevatorAscending && !KohSkipsAction && !KohIsAsleep && !LevelUpCelebrationBlocksTurn &&
            _tutorialDialogue == 0 && (!IsTowerEventFloor || _visitorStage is VisitorStage.Waiting or VisitorStage.Finished) &&
            _beldoScene == BeldoScene.None && !_kohCollapsePlaying && !_returnMagicPlaying &&
            !_towerArrivalPlaying && !_goUpTransition && !_goDownTransition && !_pullingFamiliarFromBag &&
            !_pickupView && !_fusionPlaying && _familiarEvolutionsPlaying == 0;

        private void CaptureTowerActionBuffer()
        {
            if (!TowerActionBufferAllowed || _inventoryAction?.WasPressedThisFrame() == true ||
                _settingsAction?.WasPressedThisFrame() == true || _mapAction?.WasPressedThisFrame() == true ||
                _interact?.WasPressedThisFrame() == true || _cancel?.WasPressedThisFrame() == true)
            { ClearTowerActionBuffer(); return; }
            if (!_turnBusy) return;
            var action = _liftAction?.WasPressedThisFrame() == true ? BufferedTowerAction.Lift :
                _attackAction?.WasPressedThisFrame() == true ? BufferedTowerAction.Attack : BufferedTowerAction.None;
            if (action == BufferedTowerAction.None) return;
            // One intention, never a queue. Earlier presses expire before the turn ends.
            _bufferedTowerAction = action; _bufferedTowerDeadline = Time.unscaledTime + .1f;
            _bufferedTowerFacing = _towerFacing; _bufferedTowerFloor = _floor;
        }

        private bool ConsumeTowerActionBuffer()
        {
            if (_bufferedTowerAction == BufferedTowerAction.None) return false;
            var action = _bufferedTowerAction;
            ClearTowerActionBuffer();
            if (!TowerActionBufferAllowed || _turnBusy || _floor != _bufferedTowerFloor ||
                Time.unscaledTime > _bufferedTowerDeadline) return false;
            if (action == BufferedTowerAction.Attack) return TryTowerAttack(_bufferedTowerFacing);
            TryTowerFace(_bufferedTowerFacing);
            return TryTowerLift();
        }
    }
}
