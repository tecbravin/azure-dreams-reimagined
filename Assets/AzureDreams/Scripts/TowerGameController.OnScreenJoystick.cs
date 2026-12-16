using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string OnScreenJoystickPref = "ad_settings_on_screen_joystick";
        private bool _onScreenJoystick, _onScreenJoystickExplicit;
        private bool OnScreenJoystickDefault => RuntimeDeviceProfile.IsMobile() ||
            (Application.isEditor && _previewMobileControls);
        private bool OnScreenJoystickEnabled => _onScreenJoystickExplicit ? _onScreenJoystick : OnScreenJoystickDefault;
        private bool OnScreenControlsEnabled => OnScreenButtonsEnabled || OnScreenJoystickEnabled;

        private void InitializeOnScreenJoystick()
        {
            _onScreenJoystickExplicit = PlayerPrefs.HasKey(OnScreenJoystickPref);
            _onScreenJoystick = PlayerPrefs.GetInt(OnScreenJoystickPref, OnScreenJoystickDefault ? 1 : 0) != 0;
        }

        private void SetOnScreenJoystick(bool value)
        {
            if (_onScreenJoystickExplicit && value == _onScreenJoystick) return;
            _onScreenJoystick = value;
            _onScreenJoystickExplicit = true;
            PlayerPrefs.SetInt(OnScreenJoystickPref, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyOnScreenControlSettings();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void ApplyOnScreenControlSettings()
        {
            if (ShouldShowMobileControls()) InitializeMobileInput();
            else ReleaseMobileInput();
            if (!_mobileControls) return;
            _mobileControls.SetControlVisibility(OnScreenJoystickEnabled, OnScreenButtonsEnabled);
            _mobileControls.SetVisible(MobileControlsWanted);
        }
    }
}
