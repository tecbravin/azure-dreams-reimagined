using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Controls;
using Screen = UnityEngine.Device.Screen;

namespace AzureDreamsReimagined
{
    // Official Input System on-screen controls feed a dedicated device. Keyboard and
    // physical gamepad overrides therefore cannot change or duplicate touch actions.
    public sealed class MobileControlsOverlay : MonoBehaviour
    {
        [SerializeField] private RectTransform _safe, _navigation, _actions;
        [SerializeField] private RectTransform _stickBase;
        [SerializeField] private OnScreenStick _stick;
        [SerializeField, Tooltip("Navigation displacement while a dialogue/menu is open, in Canvas units.")]
        private Vector2 _menuNavigationOffset = new Vector2(0, 230);
        [SerializeField, Range(.1f, 1f), Tooltip("Stick intensity at which walking becomes running.")]
        private float _runThreshold = .75f;
        [SerializeField, Range(.05f, 1f), Tooltip("Intensity below which running returns to walking (hysteresis).")]
        private float _walkThreshold = .6f;
        private bool _analogRunning;
        private MobileTouchGestures _gestures;
        public MobileTouchGestures Gestures => _gestures;
        public bool MenuMode => _menu;
        public float StickMagnitude => _stick && _stick.control is StickControl control
            ? Mathf.Clamp01(control.ReadUnprocessedValue().magnitude) : 0f;
        public bool StickEngaged => !_menu && StickMagnitude > .05f;
        public bool StickRequestsRun
        {
            get
            {
                if (_menu) return _analogRunning = false;
                float threshold = _analogRunning ? Mathf.Min(_walkThreshold, _runThreshold) : _runThreshold;
                _analogRunning = StickMagnitude >= threshold;
                return _analogRunning;
            }
        }
        private Vector2 _navigationDefaultMin, _navigationDefaultMax;
        private bool _built;
        private GameObject _ownedEventSystem;
        private Font _font;
        private Rect _lastSafe;
        private int _width, _height;
        private bool _menu;
        private OnScreenButton[] _buttons;
        private OnScreenButton _waitBikeButton;
        private bool _waitBikeAuthoredVisible;
        private RectTransform[] _hitTargets;

        public bool Ready => _stick && _stick.control != null;

        public void Build(Func<string, string, string> text)
        {
            if (_built) return;
            MobileGameInputDevice.EnsureRegistered();
            // Prefab references preserve authored RectTransforms, images and labels.
            if (!_safe) CreateDefaultLayout(text);
            _navigationDefaultMin = _navigation.offsetMin;
            _navigationDefaultMax = _navigation.offsetMax;
            CacheControls(text);
            _gestures = GetComponent<MobileTouchGestures>();
            if (!_gestures) _gestures = gameObject.AddComponent<MobileTouchGestures>();
            _gestures.Initialize(this);
            _built = true;
        }

        // Used once to author the initial prefabs, or if an asset is unavailable.
        // Build never regenerates a prefab's existing hierarchy.
        public void CreateDefaultLayout(Func<string, string, string> text)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            _safe = Rect("Safe area", transform);
            _navigation = Rect("Navigation", _safe);
            _actions = Rect("Gameplay actions", _safe);
            Stretch(_navigation); Stretch(_actions);

            var basePad = Image("Stick base", _navigation, new Vector2(130, 120), new Vector2(180, 180));
            basePad.color = new Color(.08f, .12f, .2f, .55f);
            basePad.raycastTarget = false;
            _stickBase = (RectTransform)basePad.transform;
            var handle = Image("Move", _navigation, new Vector2(130, 120), new Vector2(90, 90));
            Label(handle.transform, "+", 36);
            _stick = handle.gameObject.AddComponent<OnScreenStick>();
            _stick.movementRange = 55;
            _stick.controlPath = "<AzureMobileControls>/stick";
            // No PlayerInput/control-scheme switching: the UI pointer remains touch.
            Button(_navigation, "confirm", text("OK", "OK"), 82, 122, true);
            Button(_navigation, "cancel", text("Back / Jump", "Voltar / Pular"), 180, 52, true);
            Button(_actions, "attack", text("Attack", "Atacar"), 180, 192, true);
            Button(_actions, "inventory", text("Items", "Itens"), 278, 122, true);
            Button(_actions, "lift", text("Lift", "Levantar"), 82, 264, true);
            Button(_actions, "waitTurn", text("Wait / Bike", "Turno / Moto"), 180, 264, true);
            Button(_actions, "face", text("Face", "Virar"), 278, 264, true);
            Button(_actions, "run", text("Run", "Correr"), 270, 58, false);
            Button(_actions, "familiar", text("Follow / Stay", "Seguir / Parar"), 380, 58, false);
            Button(_actions, "map", text("Map", "Mapa"), 82, 52, true);
            Button(_actions, "settings", text("Menu", "Menu"), 278, 52, true);
            Button(_actions, "cameraLeft", "Cam <", 474, 192, true);
            Button(_actions, "cameraRight", "Cam >", 376, 192, true);
            Button(_actions, "zoomIn", "Zoom +", 474, 264, true);
            Button(_actions, "zoomOut", "Zoom -", 376, 264, true);
        }

        private void CacheControls(Func<string, string, string> text)
        {
            _buttons = GetComponentsInChildren<OnScreenButton>(true);
            _hitTargets = new RectTransform[_buttons.Length + 1];
            _hitTargets[0] = _stickBase ? _stickBase : (RectTransform)_stick.transform;
            for (int i = 0; i < _buttons.Length; i++)
            {
                _hitTargets[i+1] = (RectTransform)_buttons[i].transform;
                LocalizeDefaultLabel(_buttons[i], text);
                if (_buttons[i].controlPath == "<AzureMobileControls>/waitTurn")
                {
                    _waitBikeButton = _buttons[i];
                    _waitBikeAuthoredVisible = _waitBikeButton.gameObject.activeSelf;
                }
            }
            if (!EventSystem.current)
            {
                _ownedEventSystem = new GameObject("Mobile input events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _ownedEventSystem.transform.SetParent(transform, false);
                _ownedEventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            UpdateSafeArea();
        }

        private static void LocalizeDefaultLabel(OnScreenButton button, Func<string, string, string> text)
        {
            var label = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
            if (!label) return;
            (string en, string pt) = button.gameObject.name switch
            {
                "confirm" => ("OK", "OK"), "cancel" => ("Back / Jump", "Voltar / Pular"),
                "attack" => ("Attack", "Atacar"), "inventory" => ("Items", "Itens"),
                "lift" => ("Lift", "Levantar"), "face" => ("Face", "Virar"),
                "run" => ("Run", "Correr"), "familiar" => ("Follow / Stay", "Seguir / Parar"),
                "map" => ("Map", "Mapa"), "waitTurn" => ("Wait / Bike", "Turno / Moto"),
                _ => (null, null)
            };
            if (en != null && (label.text == en || label.text == pt)) label.text = text(en, pt);
        }

        public void SetWaitBikeVisible(bool visible)
        {
            if (!_waitBikeButton) return;
            bool active = visible && _waitBikeAuthoredVisible;
            if (_waitBikeButton.gameObject.activeSelf == active) return;
            // Release a held control before disabling its on-screen component.
            if (!active && _waitBikeButton.control != null)
                _waitBikeButton.OnPointerUp(new PointerEventData(EventSystem.current));
            _waitBikeButton.gameObject.SetActive(active);
        }

        public void SetMenuMode(bool menu)
        {
            if (_menu == menu) return;
            _menu = menu;
            if (menu) _analogRunning = false;
            _actions.gameObject.SetActive(!menu);
            // Keep navigation above the bottom dialogue window, away from its text/input.
            _navigation.offsetMin = _navigationDefaultMin + (menu ? _menuNavigationOffset : Vector2.zero);
            _navigation.offsetMax = _navigationDefaultMax;
        }

        public bool BlocksGuiEvent(Event e)
        {
            if (e == null || !e.isMouse || _hitTargets == null) return false;
            return BlocksScreenPoint(new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y));
        }
        public bool BlocksScreenPoint(Vector2 point)
        {
            if (_hitTargets == null) return false;
            for (int i = 0; i < _hitTargets.Length; i++)
                if (_hitTargets[i].gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(_hitTargets[i], point)) return true;
            return false;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private static UnityEngine.UI.Image Image(string name, Transform parent, Vector2 at, Vector2 size, bool right = false)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(right ? 1 : 0, 0);
            rect.anchoredPosition = new Vector2(right ? -at.x : at.x, at.y);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(.12f, .2f, .32f, .8f);
            return image;
        }
        private void Label(Transform parent, string text, int size)
        {
            var rect = Rect("Label", parent); Stretch(rect);
            var label = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
            label.font = _font; label.text = text; label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter; label.color = Color.white;
            label.raycastTarget = false;
        }
        private void Button(Transform parent, string control, string text, float x, float y, bool right)
        {
            var image = Image(control, parent, new Vector2(x, y), new Vector2(92, 62), right);
            Label(image.transform, text, 17);
            var button = image.gameObject.AddComponent<OnScreenButton>();
            button.controlPath = "<AzureMobileControls>/" + control;
        }
        private void UpdateSafeArea()
        {
            _width = Mathf.Max(1, Screen.width); _height = Mathf.Max(1, Screen.height);
            _lastSafe = Screen.safeArea;
            _safe.anchorMin = new Vector2(_lastSafe.xMin / _width, _lastSafe.yMin / _height);
            _safe.anchorMax = new Vector2(_lastSafe.xMax / _width, _lastSafe.yMax / _height);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
        }
        private void Update()
        {
            if (_safe && (_width != Screen.width || _height != Screen.height || _lastSafe != Screen.safeArea)) UpdateSafeArea();
        }
        private void OnApplicationFocus(bool focused) { if (!focused) ReleasePressedControls(); }
        private void OnApplicationPause(bool paused) { if (paused) ReleasePressedControls(); }
        private void ReleasePressedControls()
        {
            _analogRunning = false;
            if (_gestures) _gestures.ResetTracking();
            // Reset the official controls' shared event buffer too. ResetDevice alone
            // leaves buffered button bits set, which the next stick event would replay.
            var pointer = new PointerEventData(EventSystem.current);
            if (_buttons != null)
                for (int i = 0; i < _buttons.Length; i++)
                    if (_buttons[i]) _buttons[i].OnPointerUp(pointer);
            if (_stick) _stick.OnPointerUp(pointer);
            if (_stick && _stick.control != null) InputSystem.ResetDevice(_stick.control.device);
        }
        public void Shutdown()
        {
            ReleasePressedControls();
            gameObject.SetActive(false); // OnScreenControl removes its virtual device on disable.
        }
    }
}
