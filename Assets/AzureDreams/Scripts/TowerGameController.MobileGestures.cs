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

        private void TickMobileGestures()
        {
            if (_mobileControls && _mobileControls.Gestures)
                _mobileControls.Gestures.Tick(!_applicationUnfocused && !_mobileControls.MenuMode);
        }
    }
}
