using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField, Tooltip("Show touch controls in the Editor for isolated testing.")]
        private bool _previewMobileControls;
        private MobileControlsOverlay _mobileControls;
        private GameObject _mobileControlsRoot;
        private bool _mobileControlsTowerLayout;

        // One release is consumed by one GUI target; do not depend on legacy mouse emulation.
        private static int _mobileTapFrame = -1, _mobileTapConsumedFrame = -1, _mobileTapGuiFrame = -1;
        private static Vector2 _mobileTapPosition, _mobileTapGuiPosition;
        private static Matrix4x4 _mobileTapGuiMatrix;
        private bool _settingsOpeningPointer;
        private int _settingsOpeningPointerFrame = -1;

        private bool BlockSettingsOpeningPointer()
        {
            if (!_settingsOpeningPointer) return false;
            _settingsOpeningPointerFrame = Time.frameCount;
            _mobileTapConsumedFrame = Time.frameCount;
            _settingsOpeningPointer = Mouse.current?.leftButton.isPressed == true ||
                Touchscreen.current?.primaryTouch.press.isPressed == true;
            return true;
        }
        private void CaptureMobileGuiTap()
        {
            if (BlockSettingsOpeningPointer()) return;
            SampleListTouch();
            if (ListDragSuppressesClick) return;
            // Bath dialogue already handles pointer-down (including text reveal).
            if ((!_mobileControls && !UseCompactMobileHud) || _homeBathDialogue || _applicationUnfocused ||
                (_mobileControls && _mobileControls.Gestures && _mobileControls.Gestures.SuppressTap)) return;
            var touch = Touchscreen.current?.primaryTouch;
            Vector2 point;
            if (touch != null && touch.press.wasReleasedThisFrame)
                point = touch.position.ReadValue();
            else if (touch?.press.isPressed != true && Mouse.current?.leftButton.wasReleasedThisFrame == true)
                point = Mouse.current.position.ReadValue();
            else return;
            if (_mobileControls && _mobileControls.BlocksScreenPoint(point)) return;
            _mobileTapFrame = Time.frameCount;
            _mobileTapPosition = new Vector2(point.x, UnityEngine.Device.Screen.height - point.y);
        }
        private static bool ConsumeMobileGuiTap(Rect rect, bool anywhere = false)
        {
            if (ListDragSuppressesClick || !GUI.enabled || Event.current.type != EventType.Repaint ||
                _mobileTapFrame != Time.frameCount || _mobileTapConsumedFrame == Time.frameCount) return false;
            var matrix = GUI.matrix;
            if (_mobileTapGuiFrame != _mobileTapFrame || _mobileTapGuiMatrix != matrix)
            {
                _mobileTapGuiFrame = _mobileTapFrame;
                _mobileTapGuiMatrix = matrix;
                _mobileTapGuiPosition = matrix.inverse.MultiplyPoint3x4(_mobileTapPosition);
            }
            if (!anywhere && !rect.Contains(_mobileTapGuiPosition)) return false;
            _mobileTapConsumedFrame = Time.frameCount;
            return true;
        }

        private void InitializeMobileInput()
        {
            if (_mobileControls || !ShouldShowMobileControls()) return;
            BindTouch(_move, "stick"); BindTouch(_interact, "confirm"); BindTouch(_cancel, "cancel");
            BindTouch(_attackAction, "attack"); BindTouch(_inventoryAction, "inventory");
            BindTouch(_liftAction, "lift"); BindTouch(_runAction, "run"); BindTouch(_faceAction, "face");
            BindTouch(_skipAction, "waitTurn");
            // Each collar's AI coin: tap toggles follow/wait, hold opens that familiar's command list.
            _familiarRedTouch ??= new InputAction("Familiar red collar (touch)", InputActionType.Button);
            _familiarBlueTouch ??= new InputAction("Familiar blue collar (touch)", InputActionType.Button);
            BindTouch(_familiarRedTouch, "familiar"); BindTouch(_familiarBlueTouch, "familiarBlue");
            _familiarRedTouch.Enable(); _familiarBlueTouch.Enable();
            BindTouch(_mapAction, "map"); BindTouch(_settingsAction, "settings");
            BindTouch(_rotateLeftAction, "cameraLeft"); BindTouch(_rotateRightAction, "cameraRight");
            BindTouch(_zoomInAction, "zoomIn"); BindTouch(_zoomOutAction, "zoomOut");
            var root = new GameObject("Mobile controls", typeof(RectTransform));
            root.SetActive(false); root.transform.SetParent(transform, false);
            _mobileControlsRoot = root;
            _mobileControlsTowerLayout = _area == Area.Tower;
            MobileGameInputDevice.EnsureRegistered();
            string layoutPath = _mobileControlsTowerLayout ? "UI/Mobile/TowerControls" : "UI/Mobile/CityControls";
            var prefab = AssetMode.Load<GameObject>(layoutPath);
            _mobileControls = prefab
                ? Instantiate(prefab, root.transform, false).GetComponent<MobileControlsOverlay>()
                : root.AddComponent<MobileControlsOverlay>();
            _mobileControls.Build(T, _mobileControlsTowerLayout);
            _mobileControls.SetControlVisibility(OnScreenJoystickEnabled, OnScreenButtonsEnabled);
            _mobileControls.ApplyUserPreferences();
            RefreshMobileBikeButton();
            _mobileControls.SetVisible(MobileControlsWanted); // never flash over the title/videos
            root.SetActive(true);
        }
        // Shop rows and page arrows are clicked directly. The gameplay stick sits
        // over the previous-page arrow, so hide its visual AND pointer hit targets.
        private bool ShopTouchMenuOpen => _barryPage != BarryShopPage.Closed ||
            _generalStorePage != GeneralStorePage.Closed ||
            _monsterShopPage != MonsterShopPage.Closed || _constructionOpen || _octopusDumplingStallOpen ||
            _checkpointMenu != CheckpointMenu.Closed || _homeStorageOpen || _upgradeAmount != null ||
            _homePanel == HutGiftPanel || _weedyReading || _giveRecipientAction != null; // full-screen menus and pickers reach over the stick

        private bool HideControlsForTowerTransition => _elevatorAscending || _goUpTransition || _goDownTransition ||
            _returnMagicPlaying || _towerArrivalPlaying || _towerMoviePlaying;

        private void HideTowerTransitionControls()
        {
            // Called at animation start as well as the regular visibility gate, so a
            // transition begun after RefreshMobileInput cannot show one extra frame.
            if (_mobileControls) _mobileControls.SetVisible(false);
        }

        private bool MobileControlsWanted => !_towerReturnCover && !NameKeyboardOpen && !_wakingInBed && !HideControlsForTowerTransition && !ShopTouchMenuOpen && OnScreenControlsEnabled && _titlePage == TitlePage.Closed && _prologue == Prologue.Off &&
            !HomecomingPlaying && _tutorialDialogue == 0 && !IsDialogueWindowActive && // _dialogueLine keeps its last text after a talk ends
            !_settingsOpen; // the settings window is tapped directly; the stick/buttons covered (and ate) its rows
        private bool ShouldShowMobileControls() => OnScreenControlsEnabled || RuntimeDeviceProfile.IsMobile() ||
            (Application.isEditor && _previewMobileControls);

        private static void BindTouch(InputAction action, string control)
        {
            string path = "<AzureMobileControls>/" + control;
            // Switching Game/Simulator views must not accumulate bindings.
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path == path) return;
            bool enabled = action.enabled;
            if (enabled) action.Disable();
            action.AddBinding(path);
            if (enabled) action.Enable();
        }
        private void RefreshMobileInput()
        {
#if UNITY_EDITOR
            // Simulator may become active after OnEnable (or return to Game view).
            bool wanted = ShouldShowMobileControls();
            if (wanted && !_mobileControls) InitializeMobileInput();
            else if (!wanted && _mobileControls) ReleaseMobileInput();
#endif
            if (!_mobileControls) return;
            if (_mobileControlsTowerLayout != (_area == Area.Tower))
            {
                // Area changes are infrequent; release held touches before replacing
                // the layout so neither a button nor the stick remains pressed.
                ReleaseMobileInput();
                InitializeMobileInput();
                if (!_mobileControls) return;
            }
            RefreshMobileBikeButton();
            // Touch controls only during play in town or the tower: never over the title, opening videos,
            // prologue, ending or credits, and hidden while a dialogue is open (shown again when it ends).
            _mobileControls.SetControlVisibility(OnScreenJoystickEnabled, OnScreenButtonsEnabled);
            _mobileControls.SetVisible(MobileControlsWanted);
            _mobileControls.SetInventoryButtonPlacement(_inventoryOpen && _inventoryMenu == InventoryMenu.Closed &&
                _familiarReplacement == null && !_familiarPrompt.HasValue && !_itemTargetSource.HasValue &&
                InventoryCollarActor(InventoryActorCollar(_inventoryActorSlot)) == null);
            _mobileControls.SetMenuMode(IsDialogueWindowActive || _inventoryOpen || _settingsOpen ||
                _titlePage != TitlePage.Closed || _prologue != Prologue.Off);
            _mobileControls.SetCarrying(_carriedView || _heldTownPot || _carriedItem != null);
            RefreshMobileFamiliarCollars();
        }
        private int _mobileSliderControl, _mobileSliderTouchId, _mobileSliderLastFrame = -1;

        private bool TryMobileSliderPointer(int control, Rect hit, out Vector2 point)
        {
            point = default;
            if ((!_mobileControls && !UseCompactMobileHud) || Event.current.type != EventType.Repaint) return false;
            var screen = Touchscreen.current;
            if (_applicationUnfocused || !GUI.enabled || screen == null)
            { _mobileSliderControl = 0; return false; }
            if (_mobileSliderLastFrame < Time.frameCount - 1) _mobileSliderControl = 0;
            for (int i = 0; i < screen.touches.Count; i++)
            {
                var touch = screen.touches[i];
                int id = touch.touchId.ReadValue();
                var pixels = touch.position.ReadValue();
                var gui = (Vector2)GUI.matrix.inverse.MultiplyPoint3x4(
                    new Vector2(pixels.x, UnityEngine.Device.Screen.height - pixels.y));
                if (_mobileSliderControl == 0 && touch.press.wasPressedThisFrame &&
                    hit.Contains(gui) && (!_mobileControls || !_mobileControls.BlocksScreenPoint(pixels)))
                {
                    _mobileSliderControl = control;
                    _mobileSliderTouchId = id;
                }
                if (_mobileSliderControl != control || _mobileSliderTouchId != id) continue;
                _mobileSliderLastFrame = Time.frameCount;
                // A drag/release belongs to the slider, never to a neighbouring button.
                _mobileTapConsumedFrame = Time.frameCount;
                if (!touch.press.isPressed)
                {
                    _mobileSliderControl = 0;
                    return false;
                }
                point = gui;
                return true;
            }
            return false;
        }

        private void PlaceMobileInventoryButtons(Rect panel)
        {
            if (!_mobileControls || Event.current.type != EventType.Repaint) return;
            // Same shape as the gameplay buttons (138x93), as large as the space allows.
            float height = Mathf.Max(24f, panel.height - 4f), width = height * 138f / 93f;
            float x = panel.center.x - width - 6f;
            var confirm = new Rect(x, panel.center.y - height * .5f, width, height);
            var cancel = new Rect(x + width + 12f, confirm.y, width, height);
            _mobileControls.PlaceInventoryButtons(MobileGuiScreenRect(confirm), MobileGuiScreenRect(cancel));
        }

        private static Rect MobileGuiScreenRect(Rect rect)
        {
            Vector2 topLeft = GUI.matrix.MultiplyPoint3x4(rect.min);
            Vector2 bottomRight = GUI.matrix.MultiplyPoint3x4(rect.max);
            return new Rect(topLeft.x, UnityEngine.Device.Screen.height - bottomRight.y,
                bottomRight.x - topLeft.x, bottomRight.y - topLeft.y);
        }

        private void RefreshMobileBikeButton()
        {
            // Same action is Wait in the tower and summon-bike in town. The
            // purchase cache follows the active town save.
            _mobileControls.SetWaitBikeVisible(_area == Area.Tower ||
                (!_interior && TownSaveVariables.OwnsAuraBike));
        }

        private bool TryMobileBindingLabel(InputAction action, out string label)
        {
            label = action == _move ? T("Stick", "Direcional") :
                action == _interact ? "OK" : action == _cancel ? T("Back / Jump", "Voltar / Pular") :
                action == _attackAction ? T("Attack", "Atacar") : action == _inventoryAction ? T("Items", "Itens") :
                action == _liftAction ? T("Lift", "Levantar") : action == _runAction ? T("Run", "Correr") :
                action == _faceAction ? T("Face", "Virar") : action == _skipAction ? T("Wait / Bike", "Turno / Moto") :
                action == _familiarCommand ? T("Follow / Stay", "Seguir / Parar") : action == _mapAction ? T("Map", "Mapa") :
                action == _settingsAction ? "Menu" : action == _rotateLeftAction ? "Cam <" :
                action == _rotateRightAction ? "Cam >" : action == _zoomInAction ? "Zoom +" :
                action == _zoomOutAction ? "Zoom -" : null;
            return label != null;
        }
        private void ReleaseMobileInput()
        {
            if (!_mobileControls) return;
            var root = _mobileControlsRoot ? _mobileControlsRoot : _mobileControls.gameObject;
            _mobileControls.Shutdown(); _mobileControls = null;
            _mobileControlsRoot = null;
            if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
        }
    }
}
