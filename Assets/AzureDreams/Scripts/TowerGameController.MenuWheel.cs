using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Mouse wheel as menu up/down in every menu. Update records where each frame's input went
    /// (<see cref="InputRoute"/>): free play (the wheel zooms the camera), a minigame (they read or ignore
    /// the wheel themselves), or a menu: title pages, inventory and its root, item actions, familiar AI,
    /// commands and formation, elevator menus, trap re-arm, ground item options, shops, carpenter,
    /// dialogue choices (Patty's dishes, Jorda), storage, hut, pickers... There, one notch = one row
    /// (up = previous row), and the wheel neither zooms nor scrolls the list under it. Settings keep the
    /// wheel for their sliders and list.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum InputRoute { Menu, Free, Minigame }
        private InputRoute _inputRoute = InputRoute.Free;
        private int _menuWheelFrame = -1;

        private int _scrollPanelFrame = -2, _stickScrollFrame = -2, _stickScrollHeld;
        private float _stickScrollRepeat;
        private Rect _lastScrollPanel, _stickScrollPanel;
        private bool _preferredScrollPanel;

        private static float GamepadZoomValue(InputAction action) =>
            action?.activeControl?.device is Gamepad ? action.ReadValue<float>() : 0f;

        // Multiple lists can share a screen. Route the stick to the last scrollable
        // panel painted, unless a column has focus. No mouse position is required.
        private float ScrollMenuWithStick(Rect viewport, float scroll, float max, float rowStep, bool preferred = false)
        {
            if (max <= 0f || Event.current.type != EventType.Repaint || !GUI.enabled) return scroll;
            int frame = Time.frameCount;
            if (_scrollPanelFrame != frame)
            {
                _stickScrollPanel = _scrollPanelFrame == frame - 1 ? _lastScrollPanel : viewport;
                _scrollPanelFrame = frame;
                _preferredScrollPanel = false;
            }
            if (!_preferredScrollPanel || preferred) _lastScrollPanel = viewport;
            _preferredScrollPanel |= preferred;
            if (_stickScrollPanel != viewport || _stickScrollFrame == frame) return scroll;
            if (_stickScrollFrame != frame - 1) _stickScrollHeld = 0;
            _stickScrollFrame = frame;
            float axis = GamepadZoomValue(_zoomOutAction) - GamepadZoomValue(_zoomInAction);
            if (_rebindingRow >= 0 || _listTouchHeld || GUIUtility.hotControl != 0) axis = 0f;
            float delta;
            if (rowStep > 0f)
                delta = MenuAxisPress(axis, ref _stickScrollHeld, ref _stickScrollRepeat) * rowStep;
            else
            {
                _stickScrollHeld = 0;
                delta = StickScrollDistance(axis, Time.unscaledDeltaTime);
            }
            return Mathf.Clamp(scroll + delta, 0f, max);
        }

        private static float StickScrollDistance(float axis, float seconds) =>
            Mathf.Sign(axis) * Mathf.InverseLerp(.22f, 1f, Mathf.Abs(axis)) * 480f * Mathf.Min(.05f, seconds);

        private bool WheelNavigatesMenu => (!_settingsOpen || _languageListOpen) && _inputRoute == InputRoute.Menu;

        /// <summary>Menus that are really open (not just an animation frame): used by the mouse click confirm.</summary>
        private bool ListMenuOpen =>
            !_settingsOpen &&
            (_titlePage is not (TitlePage.Closed or TitlePage.Opening) ||
             _inventoryOpen || _inventoryMenu != InventoryMenu.Closed ||
             _checkpointMenu != CheckpointMenu.Closed || _groundItemPrompt.HasValue || _trapRearmCell.HasValue ||
             _barryPage != BarryShopPage.Closed ||
             _generalStorePage != GeneralStorePage.Closed ||
             _monsterShopPage != MonsterShopPage.Closed ||
             _constructionOpen || _upgradeAmount != null || _homePanel == HutGiftPanel ||
             (_storySpeaker && _storyChoices != null));

        /// <summary>True on the frame the wheel was turned into a menu step (camera and lists ignore it).</summary>
        private bool MenuWheelUsedThisFrame => _menuWheelFrame == Time.frameCount;

        /// <summary>Called after the stick/keys set _menuPressedY: one notch = one row, up = previous row.</summary>
        private void ApplyMenuWheel()
        {
            var mouse = Mouse.current;
            if (mouse == null || !WheelNavigatesMenu) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) < .01f) return;
            _menuWheelFrame = Time.frameCount;
            if (_menuPressedY == 0) _menuPressedY = wheel > 0f ? 1 : -1;
        }
    }
}
