using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MobileControlsOverlay
    {
        private CanvasGroup[] _joystickVisibilityGroups, _buttonVisibilityGroups;
        private bool _joystickShown = true, _buttonsShown = true;

        private void CacheControlVisibility()
        {
            // Authored layouts group the pad and its hit area; fallback layouts
            // put the base and handle directly under Navigation.
            var movement = _stickBase ? _stickBase : (RectTransform)_stick.transform;
            while (movement.parent != _navigation && movement.parent is RectTransform parent)
                movement = parent;
            if (movement == _stickBase && _stick.transform != movement)
                _joystickVisibilityGroups = new[] { VisibilityGroup(movement), VisibilityGroup(_stick.transform) };
            else _joystickVisibilityGroups = new[] { VisibilityGroup(movement) };
            _buttonVisibilityGroups = new CanvasGroup[_buttons.Length];
            for (int i = 0; i < _buttons.Length; i++)
                _buttonVisibilityGroups[i] = VisibilityGroup(_buttons[i].transform);
        }

        private static CanvasGroup VisibilityGroup(Transform target)
        {
            var group = target.GetComponent<CanvasGroup>();
            return group ? group : target.gameObject.AddComponent<CanvasGroup>();
        }

        public void SetControlVisibility(bool joystick, bool buttons)
        {
            if (!_built || (_joystickShown == joystick && _buttonsShown == buttons)) return;
            // A hidden held control must not keep moving/pressing its virtual action.
            ReleasePressedControls();
            _joystickShown = joystick; _buttonsShown = buttons;
            SetGroupsVisible(_joystickVisibilityGroups, joystick);
            SetGroupsVisible(_buttonVisibilityGroups, buttons);
            InvalidateVisibleBoundsCache();
        }

        private static void SetGroupsVisible(CanvasGroup[] groups, bool visible)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                groups[i].alpha = visible ? 1f : 0f;
                groups[i].interactable = visible;
                groups[i].blocksRaycasts = visible;
            }
        }

        // Hit targets are cached with the stick first, followed by every button.
        private bool ControlTargetShown(int index) => index == 0 ? _joystickShown : _buttonsShown;
    }
}
