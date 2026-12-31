using System;
using System.Collections.Generic;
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
    public sealed partial class MobileControlsOverlay : MonoBehaviour, ICanvasRaycastFilter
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
        private SettingsGearVisual[] _buttonVisuals;
        private UnityEngine.UI.Image _stickPadImage;
        // Drawn joypad art at 85% (owner, 2026-12-09); the touch area and stick travel are unchanged.
        private const float StickPadVisualScale = .85f;
        private OnScreenButton _waitBikeButton;
        private bool _waitBikeAuthoredVisible;
        private OnScreenButton _confirmButton, _cancelButton;
        private bool _inventoryButtonsPlaced;
        private (Vector2 Min, Vector2 Max, Vector2 Pivot, Vector2 Position, Vector2 Size) _confirmLayout, _cancelLayout;
        private SettingsGearVisual _confirmVisual;
        private Sprite _confirmIcon, _throwIcon;
        private bool _throwMode;
        private SettingsGearVisual _familiarVisual, _familiarBlueVisual;
        private OnScreenButton _familiarButton, _familiarBlueButton;
        private MobileCoinFlip _familiarFlip, _familiarBlueFlip;
        private Sprite _followIcon, _waitIcon;
        private bool _redShown = true, _blueShown = true;
        private string _redIcon, _blueIcon;
        private bool _familiarsWaiting;
        private RectTransform[] _hitTargets;

        public bool Ready => _stick && _stick.control != null;

        public void Build(Func<string, string, string> text, bool towerLayout = false)
        {
            if (_built) return;
            MobileGameInputDevice.EnsureRegistered();
            // Prefab references preserve authored RectTransforms, images and labels.
            if (!_safe) CreateDefaultLayout(text);
            _navigationDefaultMin = _navigation.offsetMin;
            _navigationDefaultMax = _navigation.offsetMax;
            CacheControls(text, towerLayout);
            CacheControlVisibility();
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
            SetControlPath(_stick, "<AzureMobileControls>/stick");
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

        private void CacheControls(Func<string, string, string> text, bool towerLayout)
        {
            // Keep the analog handle, range and authored layout; replace only the pad art.
            var padImage = _stickBase ? _stickBase.GetComponent<UnityEngine.UI.Image>() : null;
            if (padImage)
            {
                _stickPadImage = SettingsGearVisual.CreateVisualImage(padImage);
                _stickPadImage.sprite = SettingsGearVisual.IconSprite("joystick");
                _stickPadImage.type = UnityEngine.UI.Image.Type.Simple;
                _stickPadImage.color = Color.white;
                _stickPadImage.rectTransform.localScale = Vector3.one * StickPadVisualScale;
            }
            var handleImage = _stick.GetComponent<UnityEngine.UI.Image>();
            if (handleImage) handleImage.color = Color.clear;
            foreach (var label in _stick.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                label.gameObject.SetActive(false);
            CreateBlueFamiliarButton();
            _buttons = GetComponentsInChildren<OnScreenButton>(true);
            _buttonVisuals = new SettingsGearVisual[_buttons.Length];
            _hitTargets = new RectTransform[_buttons.Length + 1];
            _hitTargets[0] = _stickBase ? _stickBase : (RectTransform)_stick.transform;
            for (int i = 0; i < _buttons.Length; i++)
            {
                _hitTargets[i+1] = (RectTransform)_buttons[i].transform;
                LocalizeDefaultLabel(_buttons[i], text);
                // Camera gestures replace these touch controls in both areas.
                if (_buttons[i].controlPath is "<AzureMobileControls>/zoomIn" or
                    "<AzureMobileControls>/zoomOut" or "<AzureMobileControls>/cameraLeft" or
                    "<AzureMobileControls>/cameraRight")
                    _buttons[i].gameObject.SetActive(false);
                // Settings live in the shared top HUD in both areas.
                if (_buttons[i].controlPath == "<AzureMobileControls>/settings")
                    _buttons[i].gameObject.SetActive(false);
                string iconName = _buttons[i].controlPath switch
                {
                    "<AzureMobileControls>/settings" => "gear",
                    "<AzureMobileControls>/inventory" => "bag",
                    "<AzureMobileControls>/confirm" => "confirm",
                    "<AzureMobileControls>/cancel" => "cancel",
                    "<AzureMobileControls>/attack" => "atk",
                    "<AzureMobileControls>/lift" => "lift",
                    "<AzureMobileControls>/map" => "map",
                    "<AzureMobileControls>/familiar" or "<AzureMobileControls>/familiarBlue" => "ai-follow",
                    "<AzureMobileControls>/waitTurn" => towerLayout ? "rest" : "bike",
                    _ => null
                };
                if (iconName != null)
                {
                    var visual = _buttons[i].GetComponent<SettingsGearVisual>();
                    if (!visual) visual = _buttons[i].gameObject.AddComponent<SettingsGearVisual>();
                    visual.Initialize(iconName);
                    _buttonVisuals[i] = visual;
                }
                if (_buttons[i].controlPath is "<AzureMobileControls>/familiar" or "<AzureMobileControls>/familiarBlue")
                {
                    _followIcon = SettingsGearVisual.IconSprite("ai-follow");
                    _waitIcon = SettingsGearVisual.IconSprite("ai-wait");
                    bool blue = _buttons[i].controlPath == "<AzureMobileControls>/familiarBlue";
                    var visual = _buttonVisuals[i];
                    if (visual) visual.SetIcon(CollarIcon("ai-follow"));
                    var flip = visual ? MobileCoinFlip.For(visual.Visual) : null;
                    var collarDecoration = _buttons[i].transform.Find("Collar icon");
                    if (collarDecoration) collarDecoration.gameObject.SetActive(false);
                    if (blue) { _familiarBlueButton = _buttons[i]; _familiarBlueVisual = visual; _familiarBlueFlip = flip; }
                    else { _familiarButton = _buttons[i]; _familiarVisual = visual; _familiarFlip = flip; }
                }
                if (_buttons[i].controlPath == "<AzureMobileControls>/confirm")
                {
                    _confirmButton = _buttons[i];
                    _confirmVisual = _buttonVisuals[i];
                    _confirmIcon = SettingsGearVisual.IconSprite("confirm");
                    _throwIcon = SettingsGearVisual.IconSprite("throw");
                }
                if (_buttons[i].controlPath == "<AzureMobileControls>/waitTurn")
                {
                    _waitBikeButton = _buttons[i];
                    _waitBikeAuthoredVisible = _waitBikeButton.gameObject.activeSelf;
                }
            }
            ArrangeEnlargedButtons(towerLayout);
            EnlargeMovementArea();
            SwapButtonLayouts("<AzureMobileControls>/confirm", "<AzureMobileControls>/inventory");
            SwapButtonLayouts("<AzureMobileControls>/cancel", "<AzureMobileControls>/lift");
            if (towerLayout) ApplyTowerGrid();
            else ApplyCityGrid();
            foreach (var button in _buttons)
                if (button.controlPath == "<AzureMobileControls>/cancel") _cancelButton = button;
            if (_confirmButton) _confirmLayout = CaptureButtonLayout((RectTransform)_confirmButton.transform);
            if (_cancelButton) _cancelLayout = CaptureButtonLayout((RectTransform)_cancelButton.transform);
            if (!EventSystem.current)
            {
                _ownedEventSystem = new GameObject("Mobile input events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _ownedEventSystem.transform.SetParent(transform, false);
                _ownedEventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            UpdateSafeArea();
        }

        // Tower layout chosen by the owner (2026-12-08): every action button the same size, in a 3x3 grid at
        // the bottom right. Columns from the right: 0, 1, 2; rows from the bottom: 0, 1, 2.
        //   row 3: familiar coins (red, blue)
        //   row 2: attack
        //   row 1: inventory, confirm, cancel (right of confirm)
        //   row 0: lift, wait turn (the map button is gone: tap the minimap)
        // Run and Face are removed (the stick runs when pushed far; a horizontal swipe turns Koh).
        private static readonly Vector2 TowerButtonSize = new(138f, 93f);
        private void ApplyCityGrid()
        {
            foreach (var button in _buttons)
            {
                (int column, int row) cell;
                switch (button.controlPath)
                {
                    case "<AzureMobileControls>/settings": cell = (0, 0); button.gameObject.SetActive(true); break;
                    case "<AzureMobileControls>/lift": cell = (1, 0); break;
                    case "<AzureMobileControls>/inventory": cell = (2, 0); break;
                    case "<AzureMobileControls>/waitTurn": cell = (0, 1); break;
                    case "<AzureMobileControls>/cancel": cell = (1, 1); break;
                    case "<AzureMobileControls>/confirm": cell = (2, 1); break;
                    case "<AzureMobileControls>/map": cell = (0, 2); break;
                    case "<AzureMobileControls>/attack": cell = (1, 2); break;
                    case "<AzureMobileControls>/face": cell = (2, 2); break;
                    case "<AzureMobileControls>/run": cell = (2, 3); break;
                    default: continue;
                }
                var rect = (RectTransform)button.transform;
                rect.SetParent(_actions, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = TowerButtonSize;
                rect.anchoredPosition = new Vector2(
                    -(TowerRightMargin + TowerButtonSize.x * (cell.column + .5f) + TowerGapX * cell.column),
                    TowerBottomMargin + TowerButtonSize.y * (cell.row + .5f) + TowerGapY * cell.row);
            }
        }
        private const float TowerRightMargin = 36f, TowerBottomMargin = 21f, TowerGapX = 6f, TowerGapY = 8f;
        private void ApplyTowerGrid()
        {
            foreach (var button in _buttons)
            {
                (int column, int row) cell;
                switch (button.controlPath)
                {
                    case "<AzureMobileControls>/attack": cell = (2, 2); break;
                    // Pass turn: the empty cell left of the map (owner, 2026-12-09).
                    case "<AzureMobileControls>/waitTurn": cell = (1, 0); break;
                    case "<AzureMobileControls>/settings": cell = (0, 0); break;
                    case "<AzureMobileControls>/inventory": cell = (2, 1); break;
                    case "<AzureMobileControls>/confirm": cell = (1, 1); break;
                    case "<AzureMobileControls>/cancel": cell = (0, 1); break;
                    case "<AzureMobileControls>/lift": cell = (2, 0); break;
                    // AI controls are initially arranged here, then anchored under the HUD portraits.
                    case "<AzureMobileControls>/familiar": cell = (1, 3); break;
                    case "<AzureMobileControls>/familiarBlue": cell = (0, 3); break;
                    // Map removed (owner, 2026-12-10): tapping the minimap opens the full map.
                    case "<AzureMobileControls>/map":
                    case "<AzureMobileControls>/run":
                    case "<AzureMobileControls>/face":
                        button.gameObject.SetActive(false); continue;
                    default: continue;
                }
                var rect = (RectTransform)button.transform;
                if (_actions && rect.parent != _actions) rect.SetParent(_actions, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = TowerButtonSize;
                rect.anchoredPosition = new Vector2(
                    -(TowerRightMargin + TowerButtonSize.x * (cell.column + .5f) + TowerGapX * cell.column),
                    TowerBottomMargin + TowerButtonSize.y * (cell.row + .5f) + TowerGapY * cell.row);
                button.gameObject.SetActive(true);
            }
        }

        private void SwapButtonLayouts(string firstPath, string secondPath)
        {
            RectTransform first = null, second = null;
            foreach (var button in _buttons)
            {
                if (button.controlPath == firstPath) first = (RectTransform)button.transform;
                if (button.controlPath == secondPath) second = (RectTransform)button.transform;
            }
            if (!first || !second) return;
            var original = CaptureButtonLayout(first);
            RestoreButtonLayout(first, CaptureButtonLayout(second));
            RestoreButtonLayout(second, original);
        }

        // Doubles the analog area (hit target, pad art and handle travel) once during Build.
        // The bottom-left corner keeps its authored margin; left-anchored buttons that the
        // larger pad would cover (tower Run/Follow) move to its right, keeping their order.
        private const float MovementAreaScale = 2f;
        private void EnlargeMovementArea()
        {
            if (!_stickBase || !_stick) return;
            var area = _stickBase.parent as RectTransform;
            bool grouped = area && area != _navigation && area != _actions && area != _safe;
            Vector2 oldMin, oldMax;
            if (grouped)
            {
                // Scaling the group scales its children and OnScreenStick's travel together,
                // so the normalized stick value is unchanged.
                Vector2 size = area.sizeDelta, pivotPos = area.anchoredPosition;
                oldMin = pivotPos - Vector2.Scale(area.pivot, size);
                oldMax = oldMin + size;
                area.localScale = new Vector3(area.localScale.x * MovementAreaScale,
                    area.localScale.y * MovementAreaScale, area.localScale.z);
                area.anchoredPosition = oldMin + Vector2.Scale(area.pivot, size) * MovementAreaScale;
            }
            else
            {
                // Default fallback layout: base and handle sit directly under Navigation.
                var handle = (RectTransform)_stick.transform;
                Vector2 size = _stickBase.sizeDelta;
                oldMin = _stickBase.anchoredPosition - Vector2.Scale(_stickBase.pivot, size);
                oldMax = oldMin + size;
                Vector2 handleOffset = handle.anchoredPosition - _stickBase.anchoredPosition;
                _stickBase.sizeDelta = size * MovementAreaScale;
                _stickBase.anchoredPosition = oldMin + Vector2.Scale(_stickBase.pivot, _stickBase.sizeDelta);
                handle.sizeDelta *= MovementAreaScale;
                handle.anchoredPosition = _stickBase.anchoredPosition + handleOffset * MovementAreaScale;
                _stick.movementRange *= MovementAreaScale;
            }
            Vector2 newMax = oldMin + (oldMax - oldMin) * MovementAreaScale;

            float minLeft = float.MaxValue;
            var covered = new List<RectTransform>();
            foreach (var button in _buttons)
            {
                var rect = (RectTransform)button.transform;
                if (!button.gameObject.activeSelf || rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.zero) continue;
                Vector2 min = rect.anchoredPosition - Vector2.Scale(rect.pivot, rect.sizeDelta);
                Vector2 max = min + rect.sizeDelta;
                if (max.x <= oldMin.x || min.x >= newMax.x || max.y <= oldMin.y || min.y >= newMax.y) continue;
                covered.Add(rect);
                minLeft = Mathf.Min(minLeft, min.x);
            }
            float shift = newMax.x + 12f - minLeft;
            foreach (var rect in covered)
                rect.anchoredPosition += new Vector2(shift, 0f);
        }

        private void ArrangeEnlargedButtons(bool towerLayout)
        {
            OnScreenButton lift = null, settings = null;
            foreach (var button in _buttons)
            {
                if (button.controlPath == "<AzureMobileControls>/lift") lift = button;
                if (button.controlPath == "<AzureMobileControls>/settings") settings = button;
            }
            if (!towerLayout && lift && settings)
            {
                var destination = (RectTransform)settings.transform;
                var rect = (RectTransform)lift.transform;
                rect.SetParent(destination.parent, false);
                rect.anchorMin = destination.anchorMin; rect.anchorMax = destination.anchorMax;
                rect.pivot = destination.pivot;
                rect.anchoredPosition = destination.anchoredPosition;
                rect.sizeDelta = destination.sizeDelta;
                lift.gameObject.SetActive(true);
            }

            // Expand each occupied row/column by its largest size increase. This keeps
            // authored edge gaps and corner margins, instead of scaling the gaps too.
            // Executed once during Build, never in Update or on menu open/close.
            var columns = new SortedDictionary<float, float>();
            var rows = new SortedDictionary<float, float>();
            var rects = new List<RectTransform>();
            var sizes = new List<Vector2>();
            foreach (var button in _buttons)
            {
                var rect = (RectTransform)button.transform;
                if (!button.gameObject.activeSelf || rect.anchorMin != new Vector2(1f, 0f) ||
                    rect.anchorMax != rect.anchorMin) continue;
                bool enlarged = button.controlPath is "<AzureMobileControls>/confirm" or
                    "<AzureMobileControls>/cancel" or "<AzureMobileControls>/inventory" or
                    "<AzureMobileControls>/lift" ||
                    (!towerLayout && button.controlPath == "<AzureMobileControls>/waitTurn");
                Vector2 size = rect.sizeDelta * (enlarged ? 1.5f : 1f);
                Vector2 increase = size - rect.sizeDelta;
                float x = -rect.anchoredPosition.x, y = rect.anchoredPosition.y;
                columns.TryGetValue(x, out float columnIncrease);
                rows.TryGetValue(y, out float rowIncrease);
                columns[x] = Mathf.Max(columnIncrease, increase.x);
                rows[y] = Mathf.Max(rowIncrease, increase.y);
                rects.Add(rect); sizes.Add(size);
            }
            for (int i = 0; i < rects.Count; i++)
            {
                var rect = rects[i];
                Vector2 at = rect.anchoredPosition;
                at.x -= ButtonAxisExpansion(columns, -at.x);
                at.y += ButtonAxisExpansion(rows, at.y);
                rect.anchoredPosition = at;
                rect.sizeDelta = sizes[i];
            }
        }

        private static float ButtonAxisExpansion(SortedDictionary<float, float> bands, float coordinate)
        {
            float shift = 0f;
            foreach (var band in bands)
            {
                if (band.Key < coordinate) shift += band.Value;
                else if (band.Key == coordinate) { shift += band.Value * .5f; break; }
                else break;
            }
            return shift;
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
            if (en == null || label.text != en && label.text != pt) return;
            label.text = text(en, pt);
            // The built-in font has no Japanese, Chinese or Russian in the browser.
            if (GameLanguage.IsJapanese || GameLanguage.IsChinese || GameLanguage.IsRussian) label.font = GameLanguage.LoadFace("Regular");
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
            InvalidateVisibleBoundsCache();
        }

        private static (Vector2 Min, Vector2 Max, Vector2 Pivot, Vector2 Position, Vector2 Size) CaptureButtonLayout(RectTransform rect) =>
            (rect.anchorMin, rect.anchorMax, rect.pivot, rect.anchoredPosition, rect.sizeDelta);

        public void SetInventoryButtonPlacement(bool active)
        {
            if (active || !_inventoryButtonsPlaced) return;
            _inventoryButtonsPlaced = false;
            // Back under the gameplay actions (hidden with them in menus) before restoring the layout.
            if (_confirmButton) { _confirmButton.transform.SetParent(_actions, false); RestoreButtonLayout((RectTransform)_confirmButton.transform, _confirmLayout); }
            if (_cancelButton) { _cancelButton.transform.SetParent(_actions, false); RestoreButtonLayout((RectTransform)_cancelButton.transform, _cancelLayout); }
            InvalidateVisibleBoundsCache();
        }

        private static void RestoreButtonLayout(RectTransform rect,
            (Vector2 Min, Vector2 Max, Vector2 Pivot, Vector2 Position, Vector2 Size) layout)
        {
            rect.anchorMin = layout.Min; rect.anchorMax = layout.Max; rect.pivot = layout.Pivot;
            rect.anchoredPosition = layout.Position; rect.sizeDelta = layout.Size;
        }

        public void PlaceInventoryButtons(Rect confirm, Rect cancel)
        {
            if (!_confirmButton || !_cancelButton) return;
            _inventoryButtonsPlaced = true;
            // The inventory is a menu, which hides the gameplay actions; move both buttons to the
            // always-visible safe area while they sit under the item list.
            if (_safe && _confirmButton.transform.parent != _safe) _confirmButton.transform.SetParent(_safe, false);
            if (_safe && _cancelButton.transform.parent != _safe) _cancelButton.transform.SetParent(_safe, false);
            bool changed = PlaceButtonOnScreen((RectTransform)_confirmButton.transform, confirm);
            changed |= PlaceButtonOnScreen((RectTransform)_cancelButton.transform, cancel);
            if (changed) InvalidateVisibleBoundsCache();
        }

        // HUD AI coins replace the floating collar controls in the bottom action grid.
        public void PlaceFamiliarButtons(Rect red, Rect blue)
        {
            bool changed = false;
            if (_familiarButton) changed |= PlaceButtonOnScreen((RectTransform)_familiarButton.transform, red);
            if (_familiarBlueButton) changed |= PlaceButtonOnScreen((RectTransform)_familiarBlueButton.transform, blue);
            if (changed) InvalidateVisibleBoundsCache();
        }

        private static bool PlaceButtonOnScreen(RectTransform rect, Rect screen)
        {
            var parent = (RectTransform)rect.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen.max, null, out var max);
            Vector2 position = (min + max) * .5f - parent.rect.center;
            Vector2 size = max - min;
            bool changed = rect.anchorMin != new Vector2(.5f, .5f) || rect.anchorMax != new Vector2(.5f, .5f) ||
                rect.pivot != new Vector2(.5f, .5f) || rect.sizeDelta != size || rect.anchoredPosition != position;
            if (!changed) return false;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return true;
        }

        public void SetFamiliarsWaiting(bool waiting)
        {
            if (_familiarsWaiting == waiting) return;
            _familiarsWaiting = waiting;
            if (_familiarVisual) _familiarVisual.SetIcon(waiting ? _followIcon : _waitIcon);
        }

        /// <summary>
        /// One AI coin per collar: shown only while that collar's familiar is out. The coin shows the familiar's
        /// current behaviour (ai-wait, ai-follow, ai-attack, ai-aggressive, ai-mix, ai-prefermagic) and spins to the
        /// new face whenever it changes. Icon names are constants, so a call with no change does not allocate.
        /// </summary>
        public void SetFamiliarCollars(bool redActive, string redIcon, bool blueActive, string blueIcon)
        {
            UpdateCollarButton(_familiarButton, _familiarVisual, _familiarFlip, redActive, redIcon, ref _redShown, ref _redIcon);
            UpdateCollarButton(_familiarBlueButton, _familiarBlueVisual, _familiarBlueFlip, blueActive, blueIcon, ref _blueShown, ref _blueIcon);
        }

        private Sprite CollarIcon(string icon) => SettingsGearVisual.IconSprite(icon) ??
            (icon == "ai-wait" ? _waitIcon : _followIcon);

        private void UpdateCollarButton(OnScreenButton button, SettingsGearVisual visual, MobileCoinFlip flip,
            bool active, string icon, ref bool shown, ref string current)
        {
            if (!button) return;
            if (shown != active)
            {
                shown = active;
                if (!active && button.control != null) button.OnPointerUp(new PointerEventData(EventSystem.current));
                if (visual) visual.ResetPress();
                button.gameObject.SetActive(active);
                InvalidateVisibleBoundsCache();
                if (active && visual) { if (flip) flip.Finish(); visual.SetIcon(CollarIcon(icon)); }
                current = icon;
            }
            // Hidden (menu open, e.g. the AI picker): keep the old face so the spin plays when the coin returns.
            if (!active || current == icon || !button.gameObject.activeInHierarchy) return;
            current = icon;
            var next = CollarIcon(icon);
            if (flip) flip.Flip(next); else if (visual) visual.SetIcon(next);
        }

        // The blue collar gets its own copy of the authored familiar button (same art, size and hit area).
        private void CreateBlueFamiliarButton()
        {
            OnScreenButton red = null;
            foreach (var button in GetComponentsInChildren<OnScreenButton>(true))
            {
                if (button.controlPath == "<AzureMobileControls>/familiarBlue") return;
                if (button.controlPath == "<AzureMobileControls>/familiar") red = button;
            }
            if (!red) return;
            bool wasActive = red.gameObject.activeSelf;
            red.gameObject.SetActive(false);
            var copy = Instantiate(red.gameObject, red.transform.parent, false);
            red.gameObject.SetActive(wasActive);
            copy.name = red.gameObject.name + " (blue collar)";
            var blue = copy.GetComponent<OnScreenButton>();
            SetControlPath(blue, "<AzureMobileControls>/familiarBlue");
            copy.SetActive(wasActive);
        }

        // Input System 1.20.2's setter sets up directly; it does not detach an
        // existing control. OnDisable must release its event buffer/list entry first.
        private static void SetControlPath(OnScreenControl control, string path)
        {
            if (control.controlPath == path) return;
            bool enabled = control.enabled;
            control.enabled = false;
            try { control.controlPath = path; }
            finally { control.enabled = enabled; }
        }

        public void SetCarrying(bool carrying)
        {
            bool throwing = carrying && !_menu;
            if (!_confirmButton || _throwMode == throwing) return;
            // Release the previous virtual control before rebinding. A finger held
            // through a context change must never press the new action implicitly.
            if (_confirmButton.control != null)
                _confirmButton.OnPointerUp(new PointerEventData(EventSystem.current));
            _throwMode = throwing;
            SetControlPath(_confirmButton, throwing
                ? "<AzureMobileControls>/attack" : "<AzureMobileControls>/confirm");
            if (_confirmVisual)
            {
                _confirmVisual.ResetPress();
                _confirmVisual.SetIcon(throwing ? _throwIcon : _confirmIcon);
            }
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
            InvalidateVisibleBoundsCache();
        }

        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>
        /// Lowest bottom and highest top (screen pixels, y up) of the visible touch controls, so the
        /// dialogue/log window can stay clear of them. False when nothing is visible.
        /// </summary>
        public bool TryVisibleControlsBounds(out float bottom, out float top, float left = float.NegativeInfinity, float right = float.PositiveInfinity, float highestBottom = float.PositiveInfinity,
            bool forCompactLog = false)
        {
            bottom = float.MaxValue; top = float.MinValue;
            if (!EnsureVisibleBoundsCache()) return false;
            for (int i = 0; i < _hitTargets.Length; i++)
            {
                if (!_boundsEligible[i]) continue;
                Rect r = _visibleBounds[i];
                if (i == 0 && forCompactLog && _userStickEnlarged && _stickPadImage && _stickPadImage.sprite)
                {
                    // Reserve the visible pad; the touch region is deliberately larger.
                    Vector2 size = r.size * StickPadVisualScale;
                    r = new Rect(r.center - size * .5f, size);
                }
                if (r.xMax <= left || r.xMin >= right || r.yMin >= highestBottom) continue;
                bottom = Mathf.Min(bottom, r.yMin); top = Mathf.Max(top, r.yMax);
            }
            return top > bottom;
        }

        internal bool TryLiftScreenRect(out Rect bounds)
        {
            bounds = default;
            if (!_buttonsShown || !EnsureVisibleBoundsCache()) return false;
            if ((uint)_liftBoundsIndex >= (uint)_visibleBounds.Length || !_boundsEligible[_liftBoundsIndex]) return false;
            bounds = _visibleBounds[_liftBoundsIndex];
            return true;
        }

        public bool InMenuMode => _menu;

        public bool BlocksGuiEvent(Event e)
        {
            if (e == null || !e.isMouse || _hitTargets == null) return false;
            return BlocksScreenPoint(new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y));
        }
        private bool _hidden;
        private Canvas _canvas;

        /// <summary>
        /// Shows or hides every touch control without disabling the OnScreen controls (disabling them would
        /// remove the virtual device). Hidden controls draw nothing, take no touches and block no GUI taps.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (_hidden == !visible) return;
            _hidden = !visible;
            if (!_canvas) _canvas = GetComponentInParent<Canvas>(true);
            if (_hidden) ReleasePressedControls();
            if (_canvas) _canvas.enabled = visible;
            InvalidateVisibleBoundsCache();
        }

        public bool Visible => !_hidden;

        public bool BlocksScreenPoint(Vector2 point)
        {
            if (_hitTargets == null || _hidden || MenuCovers(point)) return false;
            for (int i = 0; i < _hitTargets.Length; i++)
                if (ControlTargetShown(i) && _hitTargets[i].gameObject.activeInHierarchy &&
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
            SetControlPath(button, "<AzureMobileControls>/" + control);
        }
        private void UpdateSafeArea()
        {
            _width = Mathf.Max(1, Screen.width); _height = Mathf.Max(1, Screen.height);
            _lastSafe = Screen.safeArea;
            Vector2 min = new Vector2(_lastSafe.xMin / _width, _lastSafe.yMin / _height);
            Vector2 max = new Vector2(_lastSafe.xMax / _width, _lastSafe.yMax / _height);
            if (_safe.anchorMin != min || _safe.anchorMax != max || _safe.offsetMin != Vector2.zero || _safe.offsetMax != Vector2.zero)
            {
                _safe.anchorMin = min;
                _safe.anchorMax = max;
                _safe.offsetMin = _safe.offsetMax = Vector2.zero;
                InvalidateVisibleBoundsCache();
            }
            InvalidateVisibleBoundsCache();
        }
        private void Update()
        {
            if (_safe && (_width != Screen.width || _height != Screen.height || _lastSafe != Screen.safeArea))
            {
                // Rotating the phone moves every control away from the finger holding it: let go of all of them.
                if ((_width > _height) != (Screen.width > Screen.height)) ReleasePressedControls();
                UpdateSafeArea();
            }
            if (_stickPadImage && !_hidden && _joystickShown)
            {
                Vector2 direction = _stick && _stick.control is StickControl control
                    ? Vector2.ClampMagnitude(control.ReadUnprocessedValue(), 1f) : Vector2.zero;
                float sq = direction.sqrMagnitude;
                bool moving = sq > .000001f;
                if (!moving && !_stickVisualAnimating) return;
                float mag = moving ? Mathf.Sqrt(sq) : 0f;
                var rect = _stickPadImage.rectTransform;
                float blend = 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime);
                rect.localRotation = Quaternion.Slerp(rect.localRotation,
                    Quaternion.Euler(-direction.y * 16f, direction.x * 16f, 0f), blend);
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, direction * 3f, blend);
                rect.localScale = Vector3.one * (StickPadVisualScale * (1f - .035f * mag));
                _stickPadImage.color = Color.Lerp(Color.white, new Color(.82f, .82f, .82f, 1f), mag);
                _stickVisualAnimating = moving || Quaternion.Angle(rect.localRotation, Quaternion.identity) > .05f ||
                    rect.anchoredPosition.sqrMagnitude > .0025f || Mathf.Abs(rect.localScale.x - StickPadVisualScale) > .0005f;
                if (!_stickVisualAnimating)
                {
                    rect.localRotation = Quaternion.identity;
                    rect.anchoredPosition = Vector2.zero;
                    rect.localScale = Vector3.one * StickPadVisualScale;
                    _stickPadImage.color = Color.white;
                }
            }
        }
        private void OnApplicationFocus(bool focused) { if (!focused) ReleasePressedControls(); }
        private void OnApplicationPause(bool paused) { if (paused) ReleasePressedControls(); }
        private PointerEventData _releasePointer;

        private void ReleasePressedControls()
        {
            _analogRunning = false;
            if (_gestures) _gestures.ResetTracking();
            // Reset the official controls' shared event buffer too. ResetDevice alone
            // leaves buffered button bits set, which the next stick event would replay.
            var pointer = _releasePointer ??= new PointerEventData(EventSystem.current);
            if (_buttons != null)
                for (int i = 0; i < _buttons.Length; i++)
                {
                    if (_buttons[i]) _buttons[i].OnPointerUp(pointer);
                    if (_buttonVisuals[i]) _buttonVisuals[i].ResetPress();
                }
            if (_stick) _stick.OnPointerUp(pointer);
            if (_stick && _stick.control != null) InputSystem.ResetDevice(_stick.control.device);
            if (_stickPadImage)
            {
                var rect = _stickPadImage.rectTransform;
                rect.localRotation = Quaternion.identity;
                rect.anchoredPosition = Vector2.zero; rect.localScale = Vector3.one * StickPadVisualScale;
                _stickPadImage.color = Color.white;
                _stickVisualAnimating = false;
            }
        }
        public void Shutdown()
        {
            ReleasePressedControls();
            gameObject.SetActive(false); // OnScreenControl removes its virtual device on disable.
        }
    }
}

