using UnityEngine;
using UnityEngine.InputSystem;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using Screen = UnityEngine.Device.Screen;

namespace AzureDreamsReimagined
{
    // Reads only touches that start outside the virtual controls. No gesture events
    // are queued into the Input System's shared on-screen button state buffer.
    [DisallowMultipleComponent]
    public sealed class MobileTouchGestures : MonoBehaviour
    {
        [SerializeField, Range(.1f, 3f), Tooltip("Pinch sensitivity. Bringing fingers together zooms in.")]
        private float _pinchSensitivity = 1f;
        [SerializeField, Range(.04f, .3f), Tooltip("Vertical travel per 45-degree turn, as a fraction of the shorter screen side.")]
        private float _swipeThreshold = .12f;
        private const int MaxTouches = 16;
        private readonly int[] _ids = new int[MaxTouches];
        private readonly bool[] _down = new bool[MaxTouches];
        private readonly bool[] _eligible = new bool[MaxTouches];
        private readonly bool[] _freeStart = new bool[MaxTouches];
        private readonly bool[] _claimed = new bool[MaxTouches];
        private readonly Vector2[] _origins = new Vector2[MaxTouches];
        private readonly Vector2[] _positions = new Vector2[MaxTouches];
        private MobileControlsOverlay _overlay;
        private Touchscreen _screen;
        private bool _pinching;
        private int _firstId, _secondId, _claimedCount, _suppressThrough = -1;
        private float _span, _zoomDelta;
        private int _rotationSteps, _facingSwipe;

        public bool SuppressTap => _claimedCount > 0 || Time.frameCount <= _suppressThrough;
        public void Initialize(MobileControlsOverlay overlay) { _overlay = overlay; ResetTracking(); }
        public float ConsumeZoomDelta() { float value = _zoomDelta; _zoomDelta = 0f; return value; }
        public int ConsumeFacingSwipe() { int value = _facingSwipe; _facingSwipe = 0; return value; }
        public int ConsumeRotationSteps() { int value = _rotationSteps; _rotationSteps = 0; return value; }

        public void Tick(bool enabled)
        {
            _zoomDelta = 0f; _rotationSteps = 0; _facingSwipe = 0; _claimedCount = 0;
            var screen = Touchscreen.current;
            if (!_overlay || screen == null) { ResetTracking(); return; }
            if (_screen != screen) { ResetTracking(); _screen = screen; }
            int first = -1, second = -1;
            int count = Mathf.Min(screen.touches.Count, MaxTouches);
            float side = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
            float slop = Mathf.Clamp(side * .02f, 8f, 20f);
            for (int i = 0; i < count; i++)
            {
                var touch = screen.touches[i];
                if (!touch.press.isPressed)
                {
                    if (_claimed[i]) _suppressThrough = Time.frameCount + 1;
                    _down[i] = _eligible[i] = _freeStart[i] = _claimed[i] = false;
                    continue;
                }
                int id = touch.touchId.ReadValue();
                Vector2 position = touch.position.ReadValue();
                if (!_down[i] || _ids[i] != id)
                {
                    _ids[i] = id; _down[i] = true; _claimed[i] = false;
                    _origins[i] = position;
                    _freeStart[i] = touch.phase.ReadValue() == TouchPhase.Began && !_overlay.BlocksScreenPoint(position);
                    _eligible[i] = enabled && _freeStart[i];
                }
                _positions[i] = position;
                // Disabled gesture mode includes prologue/dialogue menus. A small
                // finger drift there must not claim the touch and suppress the
                // release consumed by IMGUI dialogue choices/continue buttons.
                if (enabled && _freeStart[i] && (position - _origins[i]).sqrMagnitude > slop * slop) Claim(i);
                if (_claimed[i]) _claimedCount++;
                if (!enabled) _eligible[i] = false;
                if (!_eligible[i]) continue;
                if (first < 0) first = i;
                else if (second < 0) second = i;
            }
            if (!enabled) { _pinching = false; return; }
            if (second >= 0)
            {
                Claim(first); Claim(second);
                float span = Vector2.Distance(_positions[first], _positions[second]);
                bool samePair = _pinching && _firstId == _ids[first] && _secondId == _ids[second];
                if (samePair && _span > slop && span > slop)
                    _zoomDelta = Mathf.Log(_span / span) * _pinchSensitivity;
                _firstId = _ids[first]; _secondId = _ids[second]; _span = span; _pinching = true;
                return;
            }
            if (_pinching)
            {
                // A remaining pinch finger must not suddenly become a swipe.
                if (first >= 0) _eligible[first] = false;
                _pinching = false;
                return;
            }
            if (first < 0) return;
            Vector2 delta = _positions[first] - _origins[first];
            float threshold = Mathf.Max(24f, _swipeThreshold * side);
            if (Mathf.Abs(delta.x) >= threshold && Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 1.2f)
            {
                _facingSwipe = delta.x < 0f ? -1 : 1;
                _origins[first] = _positions[first];
                Claim(first);
                return;
            }
            if (Mathf.Abs(delta.y) < threshold || Mathf.Abs(delta.y) < Mathf.Abs(delta.x) * 1.2f) return;
            int steps = Mathf.Clamp((int)(delta.y / threshold), -4, 4);
            _rotationSteps = -steps; // up = left, down = right
            _origins[first].y += steps * threshold;
            Claim(first);
        }

        private void Claim(int index) { _claimed[index] = true; _suppressThrough = Time.frameCount + 1; }
        public void ResetTracking()
        {
            for (int i = 0; i < MaxTouches; i++) _down[i] = _eligible[i] = _freeStart[i] = _claimed[i] = false;
            _screen = null;
            _pinching = false; _claimedCount = 0; _zoomDelta = 0f; _rotationSteps = 0; _facingSwipe = 0; _suppressThrough = -1;
        }
        private void OnDisable() => ResetTracking();
        private void OnApplicationFocus(bool focused) { if (!focused) ResetTracking(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetTracking(); }
    }
}
