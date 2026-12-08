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
        private static int _mobileTapFrame = -1, _mobileTapConsumedFrame = -1;
        private static Vector2 _mobileTapPosition;
        private void CaptureMobileGuiTap()
        {
            // Bath dialogue already handles pointer-down (including text reveal).
            if (!_mobileControls || _homeBathDialogue || _applicationUnfocused ||
                (_mobileControls.Gestures && _mobileControls.Gestures.SuppressTap)) return;
            var touch = Touchscreen.current?.primaryTouch;
            Vector2 point;
            if (touch != null && touch.press.wasReleasedThisFrame)
                point = touch.position.ReadValue();
            else if (touch?.press.isPressed != true && Mouse.current?.leftButton.wasReleasedThisFrame == true)
                point = Mouse.current.position.ReadValue();
            else return;
            if (_mobileControls.BlocksScreenPoint(point)) return;
            _mobileTapFrame = Time.frameCount;
            _mobileTapPosition = new Vector2(point.x, UnityEngine.Device.Screen.height - point.y);
        }
        private static bool ConsumeMobileGuiTap(Rect rect, bool anywhere = false)
        {
            if (!GUI.enabled || Event.current.type != EventType.Repaint ||
                _mobileTapFrame != Time.frameCount || _mobileTapConsumedFrame == Time.frameCount) return false;
            Vector2 point = GUI.matrix.inverse.MultiplyPoint3x4(_mobileTapPosition);
            if (!anywhere && !rect.Contains(point)) return false;
            _mobileTapConsumedFrame = Time.frameCount;
            return true;
        }

        private void InitializeMobileInput()
        {
            if (_mobileControls || !ShouldShowMobileControls()) return;
            BindTouch(_move, "stick"); BindTouch(_interact, "confirm"); BindTouch(_cancel, "cancel");
            BindTouch(_attackAction, "attack"); BindTouch(_inventoryAction, "inventory");
            BindTouch(_liftAction, "lift"); BindTouch(_runAction, "run"); BindTouch(_faceAction, "face");
            BindTouch(_skipAction, "waitTurn"); BindTouch(_familiarCommand, "familiar");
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
            _mobileControls.Build(T);
            RefreshMobileBikeButton();
            root.SetActive(true);
        }
        private bool ShouldShowMobileControls() => RuntimeDeviceProfile.IsMobile() ||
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
            _mobileControls.SetMenuMode(_dialogueLine != null || _inventoryOpen || _settingsOpen ||
                _titlePage != TitlePage.Closed || _prologue != Prologue.Off);
        }
        private void RefreshMobileBikeButton()
        {
            // Same action is Wait in the tower and summon-bike in town. The
            // constant purchase key avoids allocating a concatenated string each frame.
            _mobileControls.SetWaitBikeVisible(_area == Area.Tower ||
                TownSaveVariables.GetInt(GeneralStorePurchases + ".aura_bike") > 0);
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
