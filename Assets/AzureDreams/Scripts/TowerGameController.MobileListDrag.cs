using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private float _mobileInventoryScroll, _mobileInventoryRowHeight;
        private int _mobileInventorySelectionShown = -1;
        private Vector2 _listTouchStart, _listTouchPoint;
        private bool _listTouchHeld, _listTouchDragging;
        private int _listTouchSampleFrame = -1;
        private Rect _listDragViewport;
        private float _listDragStartScroll;
        private static int _listDragBlockedFrame = -1;
        private static bool _listDragBlocksClick;
        private string _touchSettingsTooltip;

        // Sample once in Update, before IMGUI buttons can see an emulated mouse release.
        private void SampleListTouch()
        {
            var touch = Touchscreen.current?.primaryTouch;
            if (touch == null || _applicationUnfocused)
            { _listTouchHeld = _listTouchDragging = _listDragBlocksClick = false; return; }
            UpdateListTouch(touch.position.ReadValue(), touch.press.isPressed, touch.press.wasPressedThisFrame);
        }

        private void UpdateListTouch(Vector2 point, bool pressed, bool began)
        {
            _listTouchPoint = point;
            if (began || (pressed && !_listTouchHeld))
            {
                _listTouchStart = _listTouchPoint;
                _listTouchHeld = true;
                _listTouchDragging = false;
                _listDragBlocksClick = false;
                _listDragViewport = default;
            }
            if (!_listTouchHeld) return;
            _listTouchSampleFrame = Time.frameCount;
            if ((_listTouchPoint - _listTouchStart).sqrMagnitude > 144f)
                _listTouchDragging = true;
            // Any drag must not activate a row, even when it starts outside a scrollable list.
            if (_listTouchDragging && _listDragViewport != default)
            {
                _listDragBlocksClick = true;
                _listDragBlockedFrame = Time.frameCount;
                _mobileTapConsumedFrame = Time.frameCount;
            }
            if (!pressed) _listTouchHeld = false;
            if (!_listTouchHeld) _listDragBlocksClick = false;
        }

        private static bool ListDragSuppressesClick => _listDragBlocksClick || _listDragBlockedFrame == Time.frameCount;

        private float DragHudList(Rect viewport, float scroll, float max)
        {
            if (Event.current.type != EventType.Repaint || _listTouchSampleFrame != Time.frameCount ||
                _mobileSliderControl != 0 || max <= 0f) return scroll;
            var inverse = GUI.matrix.inverse;
            var start = (Vector2)inverse.MultiplyPoint3x4(new Vector2(_listTouchStart.x, UnityEngine.Device.Screen.height - _listTouchStart.y));
            if (_listDragViewport == default && viewport.Contains(start))
            {
                _listDragViewport = viewport;
                _listDragStartScroll = scroll;
            }
            if (_listDragViewport != viewport || !_listTouchDragging) return scroll;
            var point = (Vector2)inverse.MultiplyPoint3x4(new Vector2(_listTouchPoint.x, UnityEngine.Device.Screen.height - _listTouchPoint.y));
            return Mathf.Clamp(_listDragStartScroll + start.y - point.y, 0f, max);
        }
    }
}
