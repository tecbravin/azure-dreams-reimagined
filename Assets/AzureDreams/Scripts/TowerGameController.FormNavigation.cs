using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Keyboard / gamepad cursor for a scrolling HudForm (graphics settings, which only worked with a pointer):
    /// up and down walk the rows and scroll the list, left and right change sliders and options, confirm toggles.
    /// FormNavItem() right before HudFormRow marks the row as selectable; HudForm's controls do the rest.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private int _formNavFocus = -1, _formNavCount, _formNavTotal;
        private int _formNavStep, _formNavSide;
        private bool _formNavConfirm, _formNavActive, _formNavNext, _formRowFocused, _formNavInChoice, _formNavReveal;
        private float _formNavTop, _formNavBottom;

        private void ResetFormNavigation()
        {
            _formNavFocus = _usingGamepad ? 0 : -1; // otherwise the cursor shows up with the first direction pressed
            _formNavStep = _formNavSide = 0;
            _formNavConfirm = _formNavReveal = false;
        }

        // Update: kept until the next repaint, where the controls are drawn.
        private void ReadFormNavigation()
        {
            int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            int side = MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
            if (step != 0) _formNavStep = step;
            if (_formNavFocus < 0) return;
            if (side != 0) _formNavSide = side;
            if (ConfirmPressed) _formNavConfirm = true;
        }

        private void BeginFormNavigation()
        {
            _formNavActive = Event.current.type == EventType.Repaint;
            _formNavCount = 0;
            _formNavNext = _formRowFocused = false;
            if (!_formNavActive || _formNavStep == 0) return;
            int last = Mathf.Max(0, _formNavTotal - 1);
            int next = _formNavFocus < 0 ? 0 : Mathf.Clamp(_formNavFocus + _formNavStep, 0, last);
            if (next != _formNavFocus) PlayRetailSound(RetailSfx.Cursor);
            _formNavFocus = next;
            _formNavReveal = true;
            _formNavStep = 0;
        }

        private void FormNavItem()
        {
            if (!GUI.enabled) return;
            _formNavNext = _formNavCount++ == _formNavFocus;
            if (!_formNavNext) return;
            _formNavTop = _formCursor;
            _formNavBottom = _formCursor + SettingsRowHeight;
        }

        private bool FormNavConfirmed()
        {
            if (!_formNavActive || !_formRowFocused || !_formNavConfirm) return false;
            _formNavConfirm = false;
            return true;
        }

        private int FormNavSide()
        {
            if (!_formNavActive || !_formRowFocused || _formNavSide == 0) return 0;
            int side = _formNavSide;
            _formNavSide = 0;
            return side;
        }

        private float EndFormNavigation(float scroll, float height)
        {
            _formNavNext = _formRowFocused = false;
            if (!_formNavActive) return scroll;
            _formNavActive = false;
            _formNavTotal = _formNavCount;
            if (_formNavFocus >= _formNavTotal) _formNavFocus = _formNavTotal - 1; // a toggle hid its sliders
            _formNavSide = 0;
            _formNavConfirm = false;
            if (!_formNavReveal) return scroll;
            _formNavReveal = false;
            if (_formNavTop < scroll) return _formNavFocus == 0 ? 0f : _formNavTop;
            return _formNavBottom > scroll + height ? _formNavBottom - height : scroll;
        }
    }
}
