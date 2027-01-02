using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string BgmVolumePref = "ad_settings_bgm";
        private const string SfxVolumePref = "ad_settings_sfx";
        private const string AutorunPref = "ad_settings_autorun";
        private const int LowHealthRow = 10, CriticalFlashesRow = 11, SpatialSoundRow = 12, TextSpeedRow = 13, CameraShakeRow = 14, FootstepsRow = 15, NarrationRow = 16, DamageScaleRow = 17, HighContrastRow = 18, ReduceMotionRow = 19, TransferRow = 20, SeedMenuRow = 21, ReturnTitleRow = 22, CloseOptionsRow = 23;
        private const string LowHealthPref = "ad_settings_low_health_border";
        private const string CriticalFlashesPref = "ad_settings_critical_flashes";
        private const string TextSpeedPref = "ad_settings_text_speed";
        private const string CameraShakePref = "ad_settings_camera_shake";
        private const string FootstepsPref = "ad_settings_footsteps";
        private const string DamageScalePref = "ad_settings_damage_scale";
        private const string HighContrastPref = "ad_settings_high_contrast_text";
        private const string ReduceMotionPref = "ad_settings_reduce_motion";
        private bool _lowHealthBorderEnabled = true, _criticalFlashesEnabled = true, _footstepsEnabled = true;
        private int _textSpeed, _cameraShake, _damageScale;
        internal static bool HighContrastTextEnabled { get; private set; }
        internal static bool ReduceMotionEnabled { get; private set; }
        private float DamageNumberScale => _damageScale == 1 ? 1.25f : _damageScale >= 2 ? 1.5f : 1f;
        private float DialogueCharsPerSecond => _textSpeed == 1 ? 84f : 42f;
        private bool InstantDialogueText => _textSpeed >= 2;
        private float CameraShakeScale => ReduceMotionEnabled ? 0f : _cameraShake == 1 ? 0.4f : _cameraShake >= 2 ? 0f : 1f;
        private int DialogueVisibleLength(string line, float started) =>
            string.IsNullOrEmpty(line) ? 0
            : InstantDialogueText ? line.Length
            : Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - started) * DialogueCharsPerSecond), 0, line.Length);
        private bool IsDialogueStillTyping(string line, float started) =>
            !string.IsNullOrEmpty(line) && !InstantDialogueText &&
            (Time.unscaledTime - started) * DialogueCharsPerSecond < line.Length;
        private void RevealFullDialogue(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _dialogueStarted = Time.unscaledTime - (line.Length + 1) / DialogueCharsPerSecond;
        }
        private const string AutoPickingPref = "ad_settings_auto_picking";
        private const string OnScreenButtonsPref = "ad_settings_on_screen_buttons";
        private const float DefaultMusicVolume = 0.32f;
        private const float MappingRowHeight = 36.4f;
        private float _bgmVolume = 1f, _sfxVolume = 1f;
        private bool _autorun = true;
        private bool _autoPicking = true;
        private bool _onScreenButtons, _onScreenButtonsExplicit;
        private bool OnScreenButtonsDefault => Application.platform == RuntimePlatform.WebGLPlayer ||
            RuntimeDeviceProfile.IsMobile() || (Application.isEditor && _previewMobileControls);
        private bool OnScreenButtonsEnabled => _onScreenButtonsExplicit ? _onScreenButtons : OnScreenButtonsDefault;
        private bool _audioSettingsDirty, _settingsOpen, _mappingOpen, _graphicsSettingsOpen;
        private bool _returnTitleConfirmation;
        private bool _settingsToggleNeedsRelease;
        private int _returnTitleChoice = 1;
        private int _settingsRow, _mappingRow, _rebindingRow = -1, _rebindStartFrame;
        private string _mappingNotice;
        private Vector2 _mappingScroll;
        private Vector2 _settingsScroll;
        private GUIStyle _settingsHeadingStyle, _settingsLineStyle, _settingsTooltipStyle;
        private float _settingsContentWidth;
        private InputAction _attackAction, _returnAction, _faceAction, _rotateLeftAction, _rotateRightAction;
        private InputAction[] _settingsOwnedActions;

        private bool MenuDirectionPressed(int binding) => binding switch
        {
            1 => _menuPressedY > 0, 2 => _menuPressedY < 0,
            3 => _menuPressedX < 0, 4 => _menuPressedX > 0, _ => false
        };

        private void InitializeSettings()
        {
            GameLanguage.Initialize();
            LoadSavedLanguage();
            _bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumePref, 1f));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePref, 1f));
            _autorun = PlayerPrefs.GetInt(AutorunPref, 1) != 0;
            _lowHealthBorderEnabled = PlayerPrefs.GetInt(LowHealthPref, 1) != 0;
            _criticalFlashesEnabled = PlayerPrefs.GetInt(CriticalFlashesPref, 1) != 0;
            _spatialSound = PlayerPrefs.GetInt(SpatialSoundPref, 1) != 0;
            _textSpeed = Mathf.Clamp(PlayerPrefs.GetInt(TextSpeedPref, 0), 0, 2);
            _cameraShake = Mathf.Clamp(PlayerPrefs.GetInt(CameraShakePref, 0), 0, 2);
            _footstepsEnabled = PlayerPrefs.GetInt(FootstepsPref, 1) != 0;
            _damageScale = Mathf.Clamp(PlayerPrefs.GetInt(DamageScalePref, 0), 0, 2);
            HighContrastTextEnabled = PlayerPrefs.GetInt(HighContrastPref, 0) != 0;
            ReduceMotionEnabled = PlayerPrefs.GetInt(ReduceMotionPref, 0) != 0;
            _narrationEnabled = PlayerPrefs.GetInt(NarrationPref, 1) != 0;
            ApplyNarrationSetting();
            _autoPicking = PlayerPrefs.GetInt(AutoPickingPref, 1) != 0;
            _onScreenButtonsExplicit = PlayerPrefs.HasKey(OnScreenButtonsPref);
            _onScreenButtons = PlayerPrefs.GetInt(OnScreenButtonsPref, OnScreenButtonsDefault ? 1 : 0) != 0;
            InitializeOnScreenJoystick();
            ApplyAudioSettings();

            _attackAction = new InputAction("Attack", InputActionType.Button, "<Keyboard>/f");
            _returnAction = new InputAction("Return to town", InputActionType.Button, "<Keyboard>/numpad9"); // debug only (editor): return from the tower
            _faceAction = new InputAction("Face direction", InputActionType.Button, "<Keyboard>/c");
            _rotateLeftAction = new InputAction("Rotate left", InputActionType.Button, "<Keyboard>/k");
            _rotateRightAction = new InputAction("Rotate right", InputActionType.Button, "<Keyboard>/l");
            _settingsAction = new InputAction("Settings", InputActionType.Button, "<Keyboard>/o");
            _zoomInAction = new InputAction("Zoom in", InputActionType.Button, "<Mouse>/scroll/up");
            _zoomOutAction = new InputAction("Zoom out", InputActionType.Button, "<Mouse>/scroll/down");
            _settingsOwnedActions = new[] { _attackAction, _returnAction, _faceAction, _rotateLeftAction, _rotateRightAction,
                _settingsAction, _zoomInAction, _zoomOutAction };
            InitializeDualInput();
            InitializeMouseMenu();
            foreach (var action in _settingsOwnedActions) action.Enable();
        }

        private string CancelKey => BindingLabel(_cancel, "Q");
        // Mobile shows the touch buttons themselves; no "[Back / Jump]" key hints.
        private string WithCancelHint(string en, string pt) => _mobileControls && !_usingGamepad ? T(en, pt) : $"{T(en, pt)} [{CancelKey}]";
        private string InteractKey => BindingLabel(_interact, "E");
        private string WithInteractHint(string en, string pt) => _mobileControls && !_usingGamepad ? T(en, pt) : $"{T(en, pt)} [{InteractKey}]";

        private void SetAutorun(bool value)
        {
            if (value == _autorun) return;
            _autorun = value;
            PlayerPrefs.SetInt(AutorunPref, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void SetCombatVisual(int row, bool value)
        {
            bool border = row == LowHealthRow;
            if ((border ? _lowHealthBorderEnabled : _criticalFlashesEnabled) == value) return;
            if (border) _lowHealthBorderEnabled = value;
            else _criticalFlashesEnabled = value;
            PlayerPrefs.SetInt(border ? LowHealthPref : CriticalFlashesPref, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void DrawCombatVisualOption(int index, string label, string help, bool active)
        {
            if (!HudFormRow(SettingsRowHeight, out var row)) return;
            int pick = SettingsSwitch(row, label, active, _settingsRow == index);
            HudFormTooltip(row, help);
            if (pick < 0) return;
            _settingsRow = index;
            SetCombatVisual(index, pick == 0);
        }

        private void SetAutoPicking(bool value)
        {
            if (value == _autoPicking) return;
            _autoPicking = value;
            PlayerPrefs.SetInt(AutoPickingPref, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void SetTextSpeed(int value)
        {
            value = Mathf.Clamp(value, 0, 2);
            if (value == _textSpeed) return;
            _textSpeed = value;
            PlayerPrefs.SetInt(TextSpeedPref, value);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void SetCameraShake(int value)
        {
            value = Mathf.Clamp(value, 0, 2);
            if (value == _cameraShake) return;
            _cameraShake = value;
            PlayerPrefs.SetInt(CameraShakePref, value);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void SetFootsteps(bool value)
        {
            if (value == _footstepsEnabled) return;
            _footstepsEnabled = value;
            PlayerPrefs.SetInt(FootstepsPref, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void SetOnScreenButtons(bool value)
        {
            if (_onScreenButtonsExplicit && value == _onScreenButtons) return;
            _onScreenButtons = value;
            _onScreenButtonsExplicit = true;
            PlayerPrefs.SetInt(OnScreenButtonsPref, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyOnScreenControlSettings();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void ApplyAudioSettings()
        {
            SetAreaMusicVolume();
            if (_levelUpMusic) _levelUpMusic.volume = DefaultMusicVolume * _bgmVolume;
            if (_entranceAudio) _entranceAudio.volume = _sfxVolume;
            if (_elevatorAudio) _elevatorAudio.volume = _sfxVolume;
            if (_gameplayAudio) _gameplayAudio.volume = _sfxVolume;
            if (_beldoVoice) _beldoVoice.volume = _sfxVolume;
            if (_narrationSource) _narrationSource.volume = _sfxVolume;
            if (_beldoSealAudio) _beldoSealAudio.volume = _sfxVolume * 0.65f;
            if (_homecomingRain) _homecomingRain.volume = _sfxVolume * 0.16f;
            if (_auraBikeAudio) _auraBikeAudio.volume = _sfxVolume * 0.38f;
            for (int i = 0; i < _spatialVoices.Count; i++)
                if (_spatialVoices[i] && _spatialVoices[i].isPlaying && _sfxVolume <= 0f)
                    _spatialVoices[i].Stop();
        }

        private void SetAudioSettings(float bgm, float sfx)
        {
            if (bgm == _bgmVolume && sfx == _sfxVolume) return;
            _bgmVolume = bgm;
            _sfxVolume = sfx;
            PlayerPrefs.SetFloat(BgmVolumePref, bgm);
            PlayerPrefs.SetFloat(SfxVolumePref, sfx);
            _audioSettingsDirty = true;
            ApplyAudioSettings();
        }

        private void SaveAudioSettings()
        {
            if (!_audioSettingsDirty) return;
            PlayerPrefs.Save();
            _audioSettingsDirty = false;
        }

        private void ReleaseSettings()
        {
            CloseSettings();
            if (_settingsOwnedActions == null) return;
            foreach (var action in _settingsOwnedActions) action.Dispose();
            _settingsOwnedActions = null;
            _inputMapping = null;
        }

        private void ResetSettingsInput()
        {
            _rebindingRow = -1;
            SaveAudioSettings();
            if (_settingsOwnedActions == null) return;
            foreach (var action in _settingsOwnedActions) action.Reset();
        }

        private void OpenSettings()
        {
            _returnTitleConfirmation = false;
            _settingsOpen = true;
            _settingsToggleNeedsRelease = true;
            _settingsOpeningPointer = Mouse.current?.leftButton.isPressed == true ||
                Touchscreen.current?.primaryTouch.press.isPressed == true;
            _settingsOpeningPointerFrame = Time.frameCount;
            _mobileTapConsumedFrame = Time.frameCount;
            _settingsRow = 0;
            _touchSettingsTooltip = null;
            _settingsTooltipPage = -1;
            _settingsScroll = Vector2.zero;
            _towerInteractPending = false;
            ResetTowerPushHold();
            if (_area == Area.Town)
            {
                ResetPush();
                if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            }
        }

        private void CloseSettings()
        {
            if (_transfer != TransferPage.Closed) ExitTransfer();
            _seedPage = SeedPage.Closed;
            _settingsOpen = _mappingOpen = _graphicsSettingsOpen = _languageListOpen = false;
            _returnTitleConfirmation = false;
            _rebindingRow = -1;
            SaveAudioSettings();
            FinishJordaControlsMapping();
        }

        private bool ConsumeSettingsTogglePress(bool pressed, bool held, bool pointerHeld)
        {
            if (!_settingsToggleNeedsRelease) return pressed;
            if (!pressed && !held && !pointerHeld) _settingsToggleNeedsRelease = false;
            return false;
        }

        private bool HandleSettingsInput()
        {
            if (HandleBindingCapture()) return true;
            if (_settingsOpen && _seedPage == SeedPage.Text) { HandleSeedInput(); return true; } // keys are letters here
            bool settingsPressed = _settingsAction?.WasPressedThisFrame() == true && !NameKeyboardOpen; // Start ends the name
            // Hiding on-screen controls releases their shared event buffer. Intermediate
            // states can replay the gear bit: require a quiet release before toggling again.
            bool pointerHeld = Mouse.current?.leftButton.isPressed == true ||
                Touchscreen.current?.primaryTouch.press.isPressed == true;
            settingsPressed = ConsumeSettingsTogglePress(settingsPressed,
                _settingsAction?.IsPressed() == true, pointerHeld);
            if (!_settingsOpen)
            {
                if (_checkpointMenu == CheckpointMenu.SaveSlots && _transfer != TransferPage.Closed)
                {
                    HandleTransferInput();
                    return true;
                }
                if (!settingsPressed) return false;
                OpenSettings();
                PlayRetailSound(RetailSfx.Confirm);
                return true;
            }
            if (settingsPressed) { PlayRetailSound(RetailSfx.Cancel); CloseSettings(); return true; }
            if (_transfer != TransferPage.Closed) { HandleTransferInput(); return true; }
            if (_seedPage != SeedPage.Closed) { HandleSeedInput(); return true; }
            if ((_cancel?.WasPressedThisFrame() == true))
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (_languageListOpen) _languageListOpen = false;
                else if (_returnTitleConfirmation) _returnTitleConfirmation = false;
                else if (_rebindingRow >= 0) _rebindingRow = -1;
                else if (_mappingOpen) CloseInputMapping();
                else if (_graphicsSettingsOpen) _graphicsSettingsOpen = false;
                else CloseSettings();
                return true;
            }
            if (_languageListOpen) { HandleLanguageListInput(ConfirmPressed); return true; }
            if (_graphicsSettingsOpen) { ReadFormNavigation(); return true; }

            int vertical = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            bool confirm = ConfirmPressed;
            if (_returnTitleConfirmation)
            {
                int direction = vertical != 0 ? vertical : MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
                if (direction != 0)
                {
                    _returnTitleChoice = Mathf.Clamp(_returnTitleChoice + direction, 0, 1);
                    PlayRetailSound(RetailSfx.Cursor);
                }
                if (confirm) ResolveReturnTitleConfirmation(_returnTitleChoice == 0);
                return true;
            }
            if (_mappingOpen)
            {
                int horizontal = MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
                if (horizontal != 0) _mappingSlot = Mathf.Clamp(_mappingSlot + horizontal, 0, 1);
                if (Keyboard.current?.deleteKey.wasPressedThisFrame == true && _mappingRow < _inputMapping.Entries.Count) ClearMappedSlot(_mappingRow, _mappingSlot);
                if (vertical != 0)
                {
                    int previous = _mappingRow;
                    _mappingRow = Mathf.Clamp(_mappingRow + vertical, 0, _inputMapping.Entries.Count + 3);
                    if (UseCompactMobileHud && _mappingRow == _inputMapping.Entries.Count) _mappingRow += vertical;
                    _mappingScroll.y = Mathf.Max(0, _mappingRow - 1) * MappingRowHeight;
                    if (_mappingRow != previous) PlayRetailSound(RetailSfx.Cursor);
                }
                if (confirm)
                {
                    PlayRetailSound(RetailSfx.Confirm);
                    ActivateMappingSelection();
                }
            }
            else
            {
                int previous = _settingsRow;
                _settingsRow = Mathf.Clamp(_settingsRow + vertical, 0, CloseOptionsRow);
                // "Return to title screen" is not offered while the title screen is underneath.
                if (_settingsRow == ReturnTitleRow && !SettingsOfferReturnToTitle)
                    _settingsRow = vertical < 0 ? SeedMenuRow : CloseOptionsRow;
                // Scrolling (only when the row is off screen) is done when drawing: forcing the scroll
                // here moved every row up whenever the cursor passed Autorun, even if all rows fit.
                if (_settingsRow != previous) PlayRetailSound(RetailSfx.Cursor);
                int horizontal = MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
                if (_settingsRow == 0 && horizontal != 0)
                {
                    SetAudioSettings(Mathf.Clamp01(_bgmVolume + horizontal * 0.05f), _sfxVolume);
                    PlayRetailSound(RetailSfx.Cursor);
                }
                if (_settingsRow == 1 && horizontal != 0)
                {
                    SetAudioSettings(_bgmVolume, Mathf.Clamp01(_sfxVolume + horizontal * 0.05f));
                    PlayRetailSound(RetailSfx.Cursor);
                }
                if (_settingsRow == 2 && (horizontal != 0 || confirm))
                {
                    PlayRetailSound(RetailSfx.Confirm);
                    OpenLanguageList();
                }
                if (_settingsRow == 3 && (horizontal != 0 || confirm))
                {
                    PlayRetailSound(RetailSfx.Confirm);
                    AssetMode.Toggle();
                }
                if (_settingsRow == 4 && (horizontal != 0 || confirm)) SetAutorun(!_autorun);
                if (_settingsRow == 7 && (horizontal != 0 || confirm)) SetAutoPicking(!_autoPicking);
                if (_settingsRow == 8 && (horizontal != 0 || confirm)) SetOnScreenButtons(!OnScreenButtonsEnabled);
                if (_settingsRow == 9 && (horizontal != 0 || confirm)) SetOnScreenJoystick(!OnScreenJoystickEnabled);
                if (_settingsRow == LowHealthRow && (horizontal != 0 || confirm)) SetCombatVisual(LowHealthRow, !_lowHealthBorderEnabled);
                if (_settingsRow == CriticalFlashesRow && (horizontal != 0 || confirm)) SetCombatVisual(CriticalFlashesRow, !_criticalFlashesEnabled);
                if (_settingsRow == SpatialSoundRow && (horizontal != 0 || confirm)) SetSpatialSound(!_spatialSound);
                if (_settingsRow == TextSpeedRow && (horizontal != 0 || confirm))
                    SetTextSpeed(horizontal != 0 ? (_textSpeed + horizontal + 3) % 3 : (_textSpeed + 1) % 3);
                if (_settingsRow == CameraShakeRow && (horizontal != 0 || confirm))
                    SetCameraShake(horizontal != 0 ? (_cameraShake + horizontal + 3) % 3 : (_cameraShake + 1) % 3);
                if (_settingsRow == FootstepsRow && (horizontal != 0 || confirm)) SetFootsteps(!_footstepsEnabled);
                if (_settingsRow == NarrationRow && (horizontal != 0 || confirm)) SetNarration(!_narrationEnabled);
                if (_settingsRow == DamageScaleRow && (horizontal != 0 || confirm))
                    SetDamageScale(horizontal != 0 ? (_damageScale + horizontal + 3) % 3 : (_damageScale + 1) % 3);
                if (_settingsRow == HighContrastRow && (horizontal != 0 || confirm)) SetHighContrastText(!HighContrastTextEnabled);
                if (_settingsRow == ReduceMotionRow && (horizontal != 0 || confirm)) SetReduceMotion(!ReduceMotionEnabled);
                if (confirm && (_settingsRow == 5 || _settingsRow == 6 || _settingsRow == ReturnTitleRow && SettingsOfferReturnToTitle)) PlayRetailSound(RetailSfx.Confirm);
                if (_settingsRow == 5 && confirm) OpenGraphicsSettings();
                if (_settingsRow == 6 && confirm) OpenInputMapping();
                if (_settingsRow == TransferRow && confirm) { PlayRetailSound(RetailSfx.Confirm); OpenTransfer(); }
                if (_settingsRow == SeedMenuRow && confirm) { PlayRetailSound(RetailSfx.Confirm); OpenSeedCreator(); }
                if (_settingsRow == ReturnTitleRow && confirm && SettingsOfferReturnToTitle) OpenReturnTitleConfirmation();
                if (_settingsRow == CloseOptionsRow && confirm) CloseSettings();
            }
            return true;
        }

        private void OpenGraphicsSettings()
        {
            _settingsRow = 5;
            _graphicsScroll = Vector2.zero;
            ResetFormNavigation();
            _graphicsSettingsOpen = true;
        }

        private void OpenInputMapping()
        {
            _settingsRow = 6;
            if (UseCompactMobileHud && UnityEngine.InputSystem.Gamepad.current == null) return;
            _touchSettingsTooltip = null;
            _mappingOpen = true;
            _mappingDevice = (UseCompactMobileHud || _usingGamepad) ? PlayerInputMapping.Device.Gamepad : PlayerInputMapping.Device.KeyboardMouse;
            _mappingRow = 0;
            _mappingScroll = Vector2.zero;
            _mappingNotice = null;
        }

        private void BeginRebinding(int row) => BeginRebinding(row, _mappingSlot);

        private void BeginRebinding(int row, int slot)
        {
            _mappingRow = _rebindingRow = row;
            _mappingSlot = _rebindingSlot = slot;
            _mappingNotice = null;
            _bindingCaptureArmed = false;
            _rebindStartFrame = Time.frameCount;
            _bindingCaptureDeadline = Time.unscaledTime + 10f;
        }

        private void ActivateMappingSelection()
        {
            int count = _inputMapping.Entries.Count;
            if (_mappingRow < count) BeginRebinding(_mappingRow);
            else if (_mappingRow == count) SwitchMappingDevice();
            else if (_mappingRow == count + 1) ClearMappedSlot(Mathf.Clamp(_lastMappingActionRow, 0, count - 1), _mappingSlot);
            else if (_mappingRow == count + 2) RestoreDefaultBindings();
            else CloseInputMapping();
        }

        private int _lastMappingActionRow;
        private void SwitchMappingDevice()
        {
            if (UseCompactMobileHud) { _mappingDevice = PlayerInputMapping.Device.Gamepad; return; }
            _mappingDevice = _mappingDevice == PlayerInputMapping.Device.Gamepad ? PlayerInputMapping.Device.KeyboardMouse : PlayerInputMapping.Device.Gamepad;
            _mappingNotice = null;
        }

        private void RestoreDefaultBindings()
        {
            _inputMapping.RestoreDefaults(_mappingDevice);
            PlayerPrefs.Save();
            _rebindingRow = -1;
            _mappingNotice = T("Defaults restored for this device.", "Padrões restaurados para este dispositivo.");
        }

        // Settings, graphics and input mapping are drawn with the HUD-style form (HudForm.cs):
        // no GUILayout areas, so every label and control is crisp (CrispLabel) at any resolution.
        private const float SettingsRowHeight = 31f; // + HudRowGap = 35, the step HandleSettingsInput scrolls by.
        private float _settingsContentHeight, _graphicsContentHeight, _mappingContentHeight;

        private void DrawSettingsPanel(float width, float height)
        {
            // The city gear occupies the same corner as this panel's close door.
            // Its opening gesture belongs to the gear through pointer-up, even after
            // the on-screen canvas hides and no longer blocks that screen point.
            if (Event.current.isMouse && (_settingsOpeningPointer || _settingsOpeningPointerFrame == Time.frameCount))
            {
                Event.current.Use();
                return;
            }
            if (_transfer != TransferPage.Closed) { DrawTransfer(width, height); return; }
            if (_seedPage != SeedPage.Closed) { DrawSeedMenu(width, height); return; }
            if (_languageListOpen) { DrawLanguageList(width, height); return; }
            if (_returnTitleConfirmation)
            {
                DrawReturnTitleConfirmation(width, height);
                return;
            }
            var panel = new Rect(0f, 0f, _graphicsSettingsOpen ? width * .5f : width, height);
            DrawHudPanel(panel);
            DrawHudFill(new Rect(10f, 10f, panel.width - 20f, 40f), new Color(.06f,.23f,.39f,.66f));
            DrawHudFill(new Rect(18f, 50f, panel.width - 36f, 1f), HudGold);
            _settingsReveal.Paint(panel, _mappingOpen ? 2 : _graphicsSettingsOpen ? 1 : 0);
            var closeDoor = new Rect(panel.xMax - 31f, panel.y + 4f, 27f, 26f);
            bool closeClicked = DrawInventoryButton(closeDoor, string.Empty);
            DrawDoorIcon(closeDoor); // the shops' animated door instead of an "X"
            if (closeClicked)
            {
                PlayRetailSound(RetailSfx.Cancel);
                CloseSettings();
                return;
            }
            int tooltipPage = _mappingOpen ? 2 : _graphicsSettingsOpen ? 1 : 0;
            if (_settingsTooltipPage != tooltipPage) { _touchSettingsTooltip = null; _settingsTooltipPage = tooltipPage; }
            _hudFormTooltip = null;
            var area = new Rect(panel.x + 24f, panel.y + 18f, panel.width - 48f, panel.height - 36f - WindowDesignSystem.Footer);
            string heading = _mappingOpen ? T("Input Mapping", "Mapeamento de controles") :
                _graphicsSettingsOpen ? T("Graphics Effects", "Efeitos gráficos") : T("Settings", "Configurações");
            _settingsHeadingStyle ??= new GUIStyle(GUI.skin.label) { fontSize = MinTextSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _settingsLineStyle ??= new GUIStyle(_bodyStyle) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _settingsContentWidth = area.width;
            DrawHudText(new Rect(area.x, area.y, area.width, 30f), heading, _settingsHeadingStyle, dialogue: true);
            string activeSeed = _titlePage == TitlePage.Closed && !_mappingOpen && !_graphicsSettingsOpen
                ? TownSaveVariables.GetString(SeedRules.CodeKey) : null;
            float headerBottom = area.y + 31f;
            if (!string.IsNullOrEmpty(activeSeed))
            {
                var seedRow = new Rect(area.x, area.y + 30f, area.width, 22f);
                if (Event.current.type == EventType.Repaint)
                    DrawSaveSeedIcon(new Rect(seedRow.x, seedRow.y + 1f, 20f, 20f));
                DrawInventoryFittedText(new Rect(seedRow.x + 24f, seedRow.y, seedRow.width - 24f, seedRow.height),
                    $"Seed: {activeSeed}", _settingsLineStyle);
                headerBottom = seedRow.yMax + 2f;
            }
            if (Event.current.type == EventType.Repaint)
                DrawHudFill(new Rect(area.x, headerBottom, area.width, 1f), new Color(0.38f, 0.78f, 1f, 0.55f));
            var body = new Rect(area.x, headerBottom + 5f, area.width, area.yMax - (headerBottom + 5f) - (UseCompactMobileHud ? 82f : 0f));
            if (_mappingOpen) DrawInputMappingRows(body);
            else if (_graphicsSettingsOpen)
            {
                var back = new Rect(body.x, body.yMax - SettingsRowHeight, body.width, SettingsRowHeight);
                DrawGraphicsSettings(new Rect(body.x, body.y, body.width, body.height - SettingsRowHeight - 8f));
                if (Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(body.x, back.y - 4f, body.width, 1f), new Color(0.38f, 0.78f, 1f, 0.45f));
                bool backClicked = HudFormButton(back, string.Empty, confirmSound: false);
                DrawDoorIcon(back);
                if (backClicked)
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _graphicsSettingsOpen = false;
                }
            }
            else DrawMainSettings(body);
            DrawSettingsTooltip(panel.width, height);
        }

        private void SetDamageScale(int value)
        {
            _damageScale = Mathf.Clamp(value, 0, 2);
            PlayerPrefs.SetInt(DamageScalePref, _damageScale);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void SetHighContrastText(bool enabled)
        {
            HighContrastTextEnabled = enabled;
            PlayerPrefs.SetInt(HighContrastPref, enabled ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void SetReduceMotion(bool enabled)
        {
            ReduceMotionEnabled = enabled;
            PlayerPrefs.SetInt(ReduceMotionPref, enabled ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Cursor);
        }

        private bool SettingsOfferReturnToTitle => _titlePage == TitlePage.Closed;

        private void DrawSettingsSectionHeader(string title)
        {
            if (!HudFormRow(22f, out var row)) return;
            if (Event.current.type == EventType.Repaint)
                DrawHudFill(new Rect(row.x, row.yMax - 2f, row.width, 1f), new Color(0.76f, 0.61f, 0.32f, 0.55f));
            var prev = GUI.color;
            GUI.color = prev * new Color(0.96f, 0.84f, 0.50f, 1f);
            DrawInventoryFittedText(new Rect(row.x, row.y, row.width, row.height - 2f), title, _bodyStyle);
            GUI.color = prev;
        }

        private readonly string[] _singleLanguageChoice = new string[1];

        private void DrawMainSettings(Rect viewport)
        {
            KeepSettingsRowVisible(viewport.height);
            BeginHudForm(viewport, _settingsScroll.y, _settingsContentHeight);
            DrawSettingsSectionHeader(T("Audio", "Áudio"));
            if (HudFormRow(SettingsRowHeight, out var row))
                SetAudioSettings(DrawVolumeSlider(row, 0, T("BGM", "Música"), _bgmVolume), _sfxVolume);
            if (HudFormRow(SettingsRowHeight, out row))
                {
                SetAudioSettings(_bgmVolume, DrawVolumeSlider(row, 1, T("SFX", "Efeitos sonoros"), _sfxVolume));
                HudFormTooltip(row,T("Sound effect volume.", "Volume dos efeitos sonoros."));
            }
            DrawSettingsSectionHeader(T("Display & Style", "Idioma e estilo"));
            if (HudFormRow(SettingsRowHeight, out row))
            {
                _singleLanguageChoice[0] = GameLanguage.DisplayName;
                int pick = HudFormChoice(row, T("Language", "Idioma"), 180f, _settingsRow == 2,
                    _singleLanguageChoice, 0);
                HudFormTooltip(row, T("Choose the language used by menus and dialogue.", "Escolhe o idioma dos menus e diálogos."));
                if (pick >= 0) { _settingsRow = 2; OpenLanguageList(); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = HudFormChoice(row, T("Game style", "Estilo do jogo"), 180f, _settingsRow == 3,
                    new[] { AssetModeLabel(ArtStyle.Reimagined), AssetModeLabel(ArtStyle.Classic) },
                    AssetMode.Current == ArtStyle.Reimagined ? 0 : 1);
                HudFormTooltip(row, SettingsArtTooltip);
                if (pick >= 0) { _settingsRow = 3; AssetMode.Select(pick == 0 ? ArtStyle.Reimagined : ArtStyle.Classic); }
            }
            DrawSettingsSectionHeader(T("Controls", "Controles"));
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Autorun", "Correr automático"), _autorun, _settingsRow == 4);
                HudFormTooltip(row, SettingsAutorunTooltip);
                if (pick >= 0 && (pick == 0) != _autorun) { _settingsRow = 4; SetAutorun(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row) && FocusedHudButton(row, T("Graphics Effects", "Efeitos gráficos"), _settingsRow == 5))
                OpenGraphicsSettings();
            if (HudFormRow(SettingsRowHeight, out row) && FocusedHudButton(row, (UseCompactMobileHud && UnityEngine.InputSystem.Gamepad.current == null ? T("Connect a gamepad to map buttons", "Conecte um controle para mapear botões") : T("Input Mapping", "Mapeamento de controles")), _settingsRow == 6))
                OpenInputMapping();
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Auto-picking", "Auto-picking"), _autoPicking, _settingsRow == 7);
                HudFormTooltip(row, T("Try to collect tower items when stepping onto them.",
                    "Tenta coletar itens da torre ao pisar sobre eles."));
                if (pick >= 0) { _settingsRow = 7; SetAutoPicking(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("On-screen buttons", "Botões na tela"), OnScreenButtonsEnabled, _settingsRow == 8);
                HudFormTooltip(row, T("Show action buttons independently of the movement joystick.",
                    "Mostra os botões de ação independentemente do direcional de movimento."));
                if (pick >= 0) { _settingsRow = 8; SetOnScreenButtons(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("On-screen joystick", "Joystick na tela"), OnScreenJoystickEnabled, _settingsRow == 9);
                HudFormTooltip(row, T("Show the movement joystick independently of the other touch buttons.",
                    "Mostra o direcional de movimento independentemente dos outros botões de toque."));
                if (pick >= 0) { _settingsRow = 9; SetOnScreenJoystick(pick == 0); }
            }
            DrawSettingsSectionHeader(T("Combat & Comfort", "Combate e conforto"));
            DrawCombatVisualOption(LowHealthRow, T("Low HP border", "Borda de vida baixa"),
                T("Pulse the screen border red below 25% HP.", "A borda pisca em vermelho quando Koh tem menos de 25% de vida."), _lowHealthBorderEnabled);
            DrawCombatVisualOption(CriticalFlashesRow, T("Critical flashes", "Flashes de crítico"),
                T("Flash the screen, target and HP bar on critical hits.", "Faz a tela, o alvo e a barra de vida piscarem em golpes críticos."), _criticalFlashesEnabled);
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Spatial sound", "Som espacial"), _spatialSound, _settingsRow == SpatialSoundRow);
                HudFormTooltip(row, T("Effects come from their side of the screen; the Redesigned tower echoes. Best with headphones.",
                    "Os efeitos vêm do lado certo da tela, e a torre do Redesenhado tem eco. Melhor com fones."));
                if (pick >= 0) { _settingsRow = SpatialSoundRow; SetSpatialSound(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = HudFormChoice(row, T("Text speed", "Velocidade do texto"), 240f, _settingsRow == TextSpeedRow,
                    new[] { T("Normal", "Normal"), T("Fast", "Rápido"), T("Instant", "Instantâneo") }, _textSpeed);
                HudFormTooltip(row, T("Controls how fast dialogue lines appear on screen.",
                    "Controla a velocidade com que as falas aparecem na tela."));
                if (pick >= 0) { _settingsRow = TextSpeedRow; SetTextSpeed(pick); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = HudFormChoice(row, T("Camera shake", "Tremor de câmera"), 240f, _settingsRow == CameraShakeRow,
                    new[] { T("Normal", "Normal"), T("Reduced", "Reduzido"), T("Off", "Desligado") }, _cameraShake);
                HudFormTooltip(row, T("Adjusts or disables camera shake on heavy hits and tower quakes.",
                    "Ajusta ou desliga o tremor de câmera em golpes fortes e tremores da torre."));
                if (pick >= 0) { _settingsRow = CameraShakeRow; SetCameraShake(pick); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Footsteps", "Passos"), _footstepsEnabled, _settingsRow == FootstepsRow);
                HudFormTooltip(row, T("Swimming strokes and hoofbeats at the racetrack in the Redesigned style.",
                    "Som das braçadas e dos cascos na pista de corrida no estilo Redesenhado."));
                if (pick >= 0) { _settingsRow = FootstepsRow; SetFootsteps(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Narration", "Narração"), _narrationEnabled, _settingsRow == NarrationRow);
                HudFormTooltip(row, T("Characters speak their lines with the Japanese voices of the original game.",
                    "Os personagens falam com as vozes em japonês do jogo original."));
                if (pick >= 0) { _settingsRow = NarrationRow; SetNarration(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = HudFormChoice(row, T("Damage numbers", "Números de dano"), 240f, _settingsRow == DamageScaleRow,
                    new[] { T("Normal", "Normal"), T("Large", "Grande"), T("Extra", "Extra") }, _damageScale);
                HudFormTooltip(row, T("Size of floating combat damage numbers.", "Tamanho dos números flutuantes de dano em combate."));
                if (pick >= 0) { _settingsRow = DamageScaleRow; SetDamageScale(pick); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("High-contrast text", "Texto alto contraste"), HighContrastTextEnabled, _settingsRow == HighContrastRow);
                HudFormTooltip(row, T("Adds a stronger dark outline around HUD and dialogue text.",
                    "Adiciona um contorno escuro reforçado nos textos da interface e diálogos."));
                if (pick >= 0) { _settingsRow = HighContrastRow; SetHighContrastText(pick == 0); }
            }
            if (HudFormRow(SettingsRowHeight, out row))
            {
                int pick = SettingsSwitch(row, T("Reduce motion", "Reduzir movimento"), ReduceMotionEnabled, _settingsRow == ReduceMotionRow);
                HudFormTooltip(row, T("Disables camera shake, full-screen flashes and extra squash/stretch.",
                    "Desativa tremor de câmera, clarões de tela inteira e deformações extras."));
                if (pick >= 0) { _settingsRow = ReduceMotionRow; SetReduceMotion(pick == 0); }
            }
            DrawSettingsSectionHeader(T("System", "Sistema"));
            if (HudFormRow(SettingsRowHeight, out row) && FocusedHudButton(row, TransferTitle, _settingsRow == TransferRow))
                OpenTransfer();
            if (HudFormRow(SettingsRowHeight, out row) && FocusedHudButton(row, SeedCreateLabel, _settingsRow == SeedMenuRow))
                OpenSeedCreator();
            if (SettingsOfferReturnToTitle && HudFormRow(SettingsRowHeight, out row) && FocusedHudButton(row,
                T("Return to title screen", "Voltar à tela de título"), _settingsRow == ReturnTitleRow))
                OpenReturnTitleConfirmation();
            bool closeRow = false;
            if (HudFormRow(SettingsRowHeight, out row))
            {
                closeRow = HudFormButton(row, string.Empty, _settingsRow == CloseOptionsRow, confirmSound: false);
                if (_settingsRow == CloseOptionsRow) DrawHudFocusMarker(row);
                DrawDoorIcon(row);
            }
            if (closeRow)
            {
                PlayRetailSound(RetailSfx.Cancel);
                CloseSettings();
            }
            _settingsScroll.y = EndHudForm(out _settingsContentHeight);
        }

        private int _settingsRowShown = -1;

        /// <summary>Scrolls only when the keyboard/gamepad cursor lands on a row outside the viewport.</summary>
        private void KeepSettingsRowVisible(float viewportHeight)
        {
            if (_settingsRowShown == _settingsRow) return;
            _settingsRowShown = _settingsRow;
            const float step = SettingsRowHeight + HudRowGap;
            const float headerStep = 22f + HudRowGap;
            int visual = _settingsRow > ReturnTitleRow && !SettingsOfferReturnToTitle ? _settingsRow - 1 : _settingsRow;
            int headersAbove = 1
                + (_settingsRow >= 2 ? 1 : 0)
                + (_settingsRow >= 4 ? 1 : 0)
                + (_settingsRow >= LowHealthRow ? 1 : 0)
                + (_settingsRow >= TransferRow ? 1 : 0);
            float top = visual * step + headersAbove * headerStep, bottom = top + SettingsRowHeight;
            float scroll = Mathf.Clamp(_settingsScroll.y, Mathf.Max(0f, bottom - viewportHeight), top);
            float max = Mathf.Max(0f, _settingsContentHeight - viewportHeight);
            _settingsScroll.y = Mathf.Clamp(scroll, 0f, max);
        }

        // Highlighted button plus the margin marker; the label text never changes with focus.
        private bool FocusedHudButton(Rect row, string text, bool focused)
        {
            bool clicked = HudFormButton(row, text, focused);
            if (focused) DrawHudFocusMarker(row);
            return clicked;
        }

        private void OpenReturnTitleConfirmation()
        {
            _settingsRow = ReturnTitleRow;
            _returnTitleChoice = 1;
            _returnTitleConfirmation = true;
        }

        private void ResolveReturnTitleConfirmation(bool confirmed)
        {
            _returnTitleConfirmation = false;
            PlayRetailSound(confirmed ? RetailSfx.Confirm : RetailSfx.Cancel);
            if (confirmed) ReturnToTitleScreen();
        }

        private void DrawReturnTitleConfirmation(float width, float height)
        {
            FlexBegin(T("Return to title screen?", "Voltar à tela de título?"));
            FlexText(T("Unsaved progress may be lost.", "Progresso não salvo pode ser perdido."));
            FlexPair(0, T("Yes", "Sim"), 1, T("No", "Não"), selectedIndex: _returnTitleChoice);
            float panelWidth = Mathf.Min(500f, width - 24f);
            int picked = FlexShow((width - panelWidth) * .5f, panelWidth, height);
            if (picked >= 0) ResolveReturnTitleConfirmation(picked == 0);
        }

        private string SettingsArtTooltip => T("Sets the game's appearance and music to the PSX version or recreated versions.",
            "Define a aparência e músicas do jogo entre versão PSX ou recriadas.");

        private string SettingsAutorunTooltip => T("If on, Koh runs in town. Hold the Run button to walk.",
            "Se estiver ligado, Koh corre na cidade. Segure o botão de correr para andar.");

        private void DrawSettingsTooltip(float width, float height)
        {
            string tooltip = UseCompactMobileHud ? (_touchSettingsTooltip ?? _hudFormTooltip) :
                (!string.IsNullOrEmpty(_hudFormTooltip) ? _hudFormTooltip : GUI.tooltip);
            if (string.IsNullOrEmpty(tooltip) || tooltip == T("Close", "Fechar")) return;
            _settingsTooltipStyle ??= new GUIStyle(_messageStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            float boxWidth = Mathf.Min(560f, width - 48f);
            float boxHeight = CachedTextHeight(_settingsTooltipStyle, tooltip, boxWidth - 20f) + 16f;
            var box = new Rect((width - boxWidth) * .5f, height - boxHeight - 20f, boxWidth, boxHeight);
            DrawHudPanel(box);
            DrawHudText(new Rect(box.x + 10f, box.y + 8f, box.width - 20f, box.height - 16f), tooltip, _settingsTooltipStyle);
        }

        private float DrawVolumeSlider(Rect row, int index, string label, float volume)
        {
            float updated = HudFormSlider(row, label, volume, 0f, 1f, $"{Mathf.RoundToInt(volume * 100f)}%",
                180f, _settingsRow == index);
            if (!Mathf.Approximately(updated, volume)) _settingsRow = index;
            return updated;
        }

        private void DrawInputMappingRows(Rect body)
        {
            if (_inputMapping == null) return;
            if (UseCompactMobileHud)
            {
                _mappingDevice = PlayerInputMapping.Device.Gamepad;
                if (UnityEngine.InputSystem.Gamepad.current == null)
                {
                    _rebindingRow = -1;
                    HudFormLabel(body, T("Connect a gamepad to configure controls.", "Conecte um controle para configurar os botões."));
                    return;
                }
            }
            int count = _inputMapping.Entries.Count;
            if (_mappingRow < count) _lastMappingActionRow = _mappingRow;
            float half = (body.width - 6f) * .5f;
            GUI.enabled = _rebindingRow < 0;
            if (!UseCompactMobileHud && HudFormButton(new Rect(body.x, body.y, half, 28f), T("Keyboard / mouse", "Teclado / mouse"), _mappingDevice == PlayerInputMapping.Device.KeyboardMouse))
                _mappingDevice = PlayerInputMapping.Device.KeyboardMouse;
            if (HudFormButton(new Rect(UseCompactMobileHud ? body.x : body.x + half + 6f, body.y, UseCompactMobileHud ? body.width : half, 28f), T("Gamepad", "Controle"), _mappingDevice == PlayerInputMapping.Device.Gamepad))
                _mappingDevice = PlayerInputMapping.Device.Gamepad;
            GUI.enabled = true;
            HudFormLabel(new Rect(body.x, body.y + 30f, body.width, 28f), _mappingNotice ?? (_rebindingRow >= 0
                ? T("Release, then press a button (10s). Esc cancels.", "Solte e pressione um botão (10s). Esc cancela.")
                : T("Choose slot 1 or 2. Left/right switches slots.", "Escolha o atalho 1 ou 2. Esquerda/direita alterna.")));
            var viewport = new Rect(body.x, body.y + 60f, body.width, body.height - 60f);
            BeginHudForm(viewport, _mappingScroll.y, _mappingContentHeight);
            for (int i = 0; i < count; i++)
            {
                if (!HudFormRow(MappingRowHeight - HudRowGap, out var row)) continue;
                if (Event.current.type == EventType.Repaint && GUI.enabled && row.Contains(Event.current.mousePosition))
                    DrawHudFill(row, new Color(0.16f, 0.26f, 0.52f, 0.20f));
                var entry = _inputMapping.Entries[i];
                float slotWidth = Mathf.Min(120f, row.width * .25f);
                float labelWidth = row.width - slotWidth * 2f - 12f;
                HudFormLabel(new Rect(row.x, row.y, labelWidth, row.height), T(entry.English, entry.Portuguese), i == _mappingRow);
                for (int slot = 0; slot < 2; slot++)
                {
                    bool capturing = i == _rebindingRow && slot == _rebindingSlot;
                    string binding = capturing ? "…" : _inputMapping.Display(entry, _mappingDevice, slot);
                    var slotRect = new Rect(row.x + labelWidth + 6f + slot * (slotWidth + 6f), row.y, slotWidth, row.height);
                    GUI.enabled = _rebindingRow < 0;
                    if (HudFormButton(slotRect, (slot + 1) + ": " + binding, i == _mappingRow && slot == _mappingSlot))
                        BeginRebinding(i, slot);
                    GUI.enabled = true;
                    if (capturing && Event.current.type == EventType.Repaint)
                    {
                        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                        DrawHudBorder(slotRect, new Color(1f, 0.88f, 0.35f, pulse), 2f);
                    }
                }
            }
            GUI.enabled = _rebindingRow < 0;
            if (!UseCompactMobileHud && HudFormRow(SettingsRowHeight, out var deviceRow) && HudFormButton(deviceRow, T("Switch device", "Alternar dispositivo"), _mappingRow == count)) SwitchMappingDevice();
            if (HudFormRow(SettingsRowHeight, out var clearRow) && HudFormButton(clearRow, T("Clear selected slot", "Limpar atalho selecionado"), _mappingRow == count + 1)) ClearMappedSlot(_lastMappingActionRow, _mappingSlot);
            if (HudFormRow(SettingsRowHeight, out var restoreRow) && HudFormButton(restoreRow, T("Restore this device", "Restaurar este dispositivo"), _mappingRow == count + 2)) RestoreDefaultBindings();
            if (HudFormRow(SettingsRowHeight, out var backRow))
            {
                bool back = HudFormButton(backRow, string.Empty, _mappingRow == count + 3);
                DrawDoorIcon(backRow);
                if (back) CloseInputMapping();
            }
            GUI.enabled = true;
            _mappingScroll.y = EndHudForm(out _mappingContentHeight);
        }

        private string ControlsHint()
        {
            string move = string.Join("/", BindingLabel(_move, direction: 1), BindingLabel(_move, direction: 3),
                BindingLabel(_move, direction: 2), BindingLabel(_move, direction: 4));
            string interact = InteractKey;
            string inventory = BindingLabel(_inventoryAction);
            string wait = BindingLabel(_cancel);
            string skip = BindingLabel(_skipAction);
            string run = BindingLabel(_runAction);
            string lift = BindingLabel(_liftAction);
            string attack = BindingLabel(_attackAction);
            string map = BindingLabel(_mapAction);
            string familiar = BindingLabel(_familiarCommand);
            string turn = BindingLabel(_faceAction);
            string settings = BindingLabel(_settingsAction, "O");
            string zoom = BindingLabel(_zoomInAction) + "/" + BindingLabel(_zoomOutAction);
            string rotate = BindingLabel(_rotateLeftAction) + "/" + BindingLabel(_rotateRightAction);
            return _area == Area.Town
                ? T($"{move}: move   {interact}: interact   {wait}: jump\n{run}: run   {lift}: lift   {inventory}: inventory\n{zoom}: zoom   {rotate}: rotate camera\n{settings}: settings",
                    $"{move}: mover   {interact}: interagir   {wait}: pular\n{run}: correr   {lift}: levantar   {inventory}: inventário\n{zoom}: zoom   {rotate}: girar câmera\n{settings}: configurações")
                : T($"{move}: move   {interact} or {turn} + direction: face\n{attack}: attack   {skip}: pass turn   {interact}: interact\n{map}: map   {lift}: lift   {inventory}: inventory   {familiar}: familiar\nHold toward an enemy to push; hold {interact} too to stay in place\nHold {run}+{lift} to pass turns   {settings}: settings",
                    $"{move}: mover   {interact} ou {turn} + direção: virar\n{attack}: atacar   {skip}: passar turno   {interact}: interagir\n{map}: mapa   {lift}: levantar   {inventory}: inventário   {familiar}: familiar\nSegure na direção do inimigo para empurrar. Segure {interact} junto para ficar no lugar\nSegure {run}+{lift} para passar turnos   {settings}: opções");
        }
    }
}
