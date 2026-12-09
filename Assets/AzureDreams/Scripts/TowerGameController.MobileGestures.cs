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
            Vector2 direction = CameraRelativeMovement(new Vector2(swipe, 0f));
            if (_area == Area.Tower)
            {
                ResetTowerPushHold();
                FaceTowerDirection(direction);
            }
            else
            {
                if (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle) return false;
                _townFacing = direction.normalized;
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
