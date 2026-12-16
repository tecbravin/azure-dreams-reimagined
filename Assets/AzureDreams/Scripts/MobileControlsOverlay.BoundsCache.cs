using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MobileControlsOverlay
    {
        private UnityEngine.Rect[] _visibleBounds;
        private Matrix4x4[] _boundsMatrices;
        private Rect[] _boundsRects;
        private bool[] _boundsEligible;
        private Canvas _boundsCanvas;
        private Camera _boundsCamera;
        private RenderMode _boundsRenderMode;
        private Rect _boundsCameraPixelRect;
        private Matrix4x4 _boundsCameraView, _boundsCameraProjection;
        private int _boundsWidth, _boundsHeight, _liftBoundsIndex = -1;
        private Rect _boundsSafeArea;
        private bool _boundsCacheValid;

        // Diagnostic for the isolated Editor fixture. A minimap search can call the public
        // bounds query many times; rebuilds should track layout changes, not candidate count.
        internal int VisibleBoundsRebuildCount { get; private set; }
        private bool _stickVisualAnimating;

        private void InvalidateVisibleBoundsCache() => _boundsCacheValid = false;

        private bool EnsureVisibleBoundsCache()
        {
            if (_hitTargets == null || !isActiveAndEnabled || _hidden || !_joystickShown && !_buttonsShown)
                return false;

            // A layout authored/moved outside this component is detected from the target's
            // world matrix and local rect. This is intentionally much cheaper than converting
            // four corners to screen space for every minimap candidate.
            bool rebuild = !_boundsCacheValid || _visibleBounds == null || _visibleBounds.Length != _hitTargets.Length ||
                _boundsWidth != Screen.width || _boundsHeight != Screen.height || _boundsSafeArea != Screen.safeArea;
            if (!rebuild)
            {
                Canvas canvas = _canvas ? _canvas : _boundsCanvas;
                Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                rebuild = canvas != _boundsCanvas || (canvas && canvas.renderMode != _boundsRenderMode) ||
                    camera != _boundsCamera || (camera && camera.pixelRect != _boundsCameraPixelRect) ||
                    (camera && (camera.worldToCameraMatrix != _boundsCameraView || camera.projectionMatrix != _boundsCameraProjection));
                for (int i = 0; !rebuild && i < _hitTargets.Length; i++)
                {
                    RectTransform target = _hitTargets[i];
                    bool eligible = target && ControlTargetShown(i) && target.gameObject.activeInHierarchy;
                    rebuild = target != _boundsTargets[i] || eligible != _boundsEligible[i] ||
                        (eligible && (target.localToWorldMatrix != _boundsMatrices[i] || target.rect != _boundsRects[i]));
                }
            }

            if (rebuild) RebuildVisibleBoundsCache();
            return _boundsCacheValid;
        }

        private RectTransform[] _boundsTargets;

        private void RebuildVisibleBoundsCache()
        {
            int count = _hitTargets?.Length ?? 0;
            if (_visibleBounds == null || _visibleBounds.Length != count)
            {
                _visibleBounds = new UnityEngine.Rect[count];
                _boundsTargets = new RectTransform[count];
                _boundsMatrices = new Matrix4x4[count];
                _boundsRects = new Rect[count];
                _boundsEligible = new bool[count];
            }

            _boundsCanvas = _canvas ? _canvas : GetComponentInParent<Canvas>(true);
            _canvas = _boundsCanvas;
            _boundsCamera = _boundsCanvas && _boundsCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _boundsCanvas.worldCamera : null;
            _boundsRenderMode = _boundsCanvas ? _boundsCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
            _boundsCameraPixelRect = _boundsCamera ? _boundsCamera.pixelRect : default;
            _boundsCameraView = _boundsCamera ? _boundsCamera.worldToCameraMatrix : Matrix4x4.identity;
            _boundsCameraProjection = _boundsCamera ? _boundsCamera.projectionMatrix : Matrix4x4.identity;
            _boundsWidth = Screen.width;
            _boundsHeight = Screen.height;
            _boundsSafeArea = Screen.safeArea;
            _liftBoundsIndex = -1;
            for (int b = 0; b < (_buttons?.Length ?? 0); b++)
            {
                if (_buttons[b] && _buttons[b].controlPath == "<AzureMobileControls>/lift")
                {
                    RectTransform lift = (RectTransform)_buttons[b].transform;
                    for (int i = 1; i < count; i++) if (_hitTargets[i] == lift) { _liftBoundsIndex = i; break; }
                    break;
                }
            }

            for (int i = 0; i < count; i++)
            {
                RectTransform target = _hitTargets[i];
                bool eligible = target && ControlTargetShown(i) && target.gameObject.activeInHierarchy;
                _boundsTargets[i] = target;
                _boundsEligible[i] = eligible;
                _visibleBounds[i] = default;
                if (!eligible) { _boundsMatrices[i] = default; _boundsRects[i] = default; continue; }

                _boundsMatrices[i] = target.localToWorldMatrix;
                _boundsRects[i] = target.rect;
                target.GetWorldCorners(_corners);
                float xMin = float.MaxValue, xMax = float.MinValue;
                float yMin = float.MaxValue, yMax = float.MinValue;
                for (int c = 0; c < 4; c++)
                {
                    Vector2 point = RectTransformUtility.WorldToScreenPoint(_boundsCamera, _corners[c]);
                    xMin = Mathf.Min(xMin, point.x); xMax = Mathf.Max(xMax, point.x);
                    yMin = Mathf.Min(yMin, point.y); yMax = Mathf.Max(yMax, point.y);
                }
                _visibleBounds[i] = UnityEngine.Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            _boundsCacheValid = true;
            VisibleBoundsRebuildCount++;
        }

        private bool TryGetCachedBounds(int targetIndex, out UnityEngine.Rect bounds)
        {
            bounds = default;
            if (!EnsureVisibleBoundsCache() || (uint)targetIndex >= (uint)_visibleBounds.Length || !_boundsEligible[targetIndex])
                return false;
            bounds = _visibleBounds[targetIndex];
            return true;
        }

        private void OnTransformParentChanged()
        {
            _canvas = null;
            InvalidateVisibleBoundsCache();
        }
    }
}
