using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>One game-camera frustum per frame; only presentation may use this gate.</summary>
    internal static class ActorVisualBudget
    {
        private static readonly Plane[] Planes = new Plane[6];
        private static Camera _camera;
        private static int _frame = -1;
        private static Matrix4x4 _view, _projection;
        private static bool _valid;
        private static Vector3 _forwardFlat, _right;

        internal static Camera Camera
        {
            get { Refresh(); return _camera; }
        }

        internal static Vector3 ViewerForwardFlat
        {
            get { Refresh(); return _forwardFlat; }
        }

        internal static Vector3 ViewerRight
        {
            get { Refresh(); return _right; }
        }

        private static void Refresh()
        {
            if (_frame == Time.frameCount && _camera && _camera.isActiveAndEnabled) return;
            _frame = Time.frameCount;
            _camera = UnityEngine.Camera.main;
            if (!_camera || !_camera.isActiveAndEnabled) { _valid = false; _forwardFlat = Vector3.forward; _right = Vector3.right; return; }
            var camTransform = _camera.transform;
            var fwd = camTransform.forward;
            fwd.y = 0f;
            _forwardFlat = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
            _right = camTransform.right;
            var view = _camera.worldToCameraMatrix;
            var projection = _camera.projectionMatrix;
            if (!_valid || view != _view || projection != _projection)
            {
                GeometryUtility.CalculateFrustumPlanes(_camera, Planes);
                _view = view; _projection = projection; _valid = true;
            }
        }

        internal static bool IsVisible(Bounds bounds)
        {
            Refresh();
            if (!_valid) return true; // no game camera: previews and scene wiring stay functional
            bounds.Expand(4f); // conservative margin for billboard rotation, hops and cast shadows
            return GeometryUtility.TestPlanesAABB(Planes, bounds);
        }

        internal static bool TestExactBounds(Camera camera, Bounds bounds)
        {
            Refresh();
            if (_valid && camera == _camera) return GeometryUtility.TestPlanesAABB(Planes, bounds);
            return true;
        }

        internal static Plane[] GetFrustumPlanes(Camera camera, Plane[] fallback)
        {
            Refresh();
            if (_valid && camera == _camera) return Planes;
            GeometryUtility.CalculateFrustumPlanes(camera.projectionMatrix * camera.worldToCameraMatrix, fallback);
            return fallback;
        }

        internal static bool IsVisible(Renderer renderer, Vector3 root) =>
            IsVisible(renderer ? renderer.bounds : new Bounds(root, Vector3.one * 4f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { _camera = null; _valid = false; _frame = -1; }
    }
}
