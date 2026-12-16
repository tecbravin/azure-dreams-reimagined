using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool RunButtonHeld => _runAction?.IsPressed() == true;
        private bool RunRequested => RunButtonHeld || (_mobileControls && _mobileControls.StickRequestsRun);
        // Touch stick intensity defines walk/run even if keyboard autorun is enabled.
        private bool TownRunRequested => _mobileControls && _mobileControls.StickEngaged
            ? RunRequested : _autorun ? !RunButtonHeld : RunButtonHeld;

        private bool HandleMobileFacingSwipe()
        {
            if (!_mobileControls || !_mobileControls.Gestures) return false;
            int swipe = _mobileControls.Gestures.ConsumeFacingSwipe();
            if (swipe == 0 || !_player || _ridingAuraBike) return false;
            if (_area == Area.Tower)
            {
                ResetTowerPushHold();
                // Turn one octant relative to Koh, independently of the camera; facing costs no turn.
                float angle = Mathf.Atan2(_towerFacing.x, _towerFacing.y) + swipe * Mathf.PI / 4f;
                TryTowerFace(new Vector2Int(Mathf.RoundToInt(Mathf.Sin(angle)), Mathf.RoundToInt(Mathf.Cos(angle))));
            }
            else
            {
                if (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle) return false;
                _townFacing = CameraRelativeMovement(new Vector2(swipe, 0f)).normalized;
                _townMomentum = Vector2.zero;
                if (_kohSprite) _kohSprite.SetFacing(_townFacing);
                PresentCarry(0f);
            }
            return true;
        }

        private void TickMobileGestures()
        {
            if (_mobileControls && _mobileControls.Gestures)
                _mobileControls.Gestures.Tick(!_applicationUnfocused && (!_mobileControls.MenuMode || (_inventoryOpen && !_settingsOpen)));
        }
    }
}
