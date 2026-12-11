using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The captured town (Monsbaiya.obj) is a mirror image of the original: seen from the gameplay
    /// camera (yaw 180, pitch 35), the original shows the pig sign to the right of the restaurant
    /// with the bar fence behind it, and the capture shows the same scene flipped left-to-right
    /// (Validation/TownMirror/compare.png against community/4.mp4 at ~347 s).
    ///
    /// Mirroring the world would move every authored coordinate (doors, residents, heights, walls,
    /// building lots), so only the image is mirrored: the camera's projection flips its X axis in
    /// the open town. Everything the camera projects follows (WorldToScreenPoint, ScreenPointToRay,
    /// screen-space effects), front faces are kept by inverting the culling while that camera
    /// renders, and the horizontal stick and camera-turn keys are flipped so "right" still moves
    /// and turns to the screen right. Sprites are mirrored with the view, which keeps them
    /// consistent with their screen motion (a right-facing cel walking screen-left shows facing
    /// left). Interiors, the tower and the minigames are not affected.
    /// </summary>
    public partial class TowerGameController
    {
        private static Camera s_mirroredCamera;
        private static bool s_mirrorCallbacks;

        /// <summary>True while the open town is drawn mirrored (see the class comment).</summary>
        private bool TownViewMirrored => _area == Area.Town && !_interior && UsingRetailTown;

        /// <summary>Screen-horizontal sign: -1 while mirrored, so screen-right input stays screen-right.</summary>
        private float ScreenHorizontalSign => TownViewMirrored ? -1f : 1f;

        /// <summary>Called after the camera moved this frame. Rebuilds the projection from the FOV each frame.</summary>
        private void ApplyTownMirror()
        {
            if (!_gameCamera) return;
            bool mirrored = TownViewMirrored;
            if (!mirrored && s_mirroredCamera != _gameCamera) return; // nothing set: leave Unity's projection alone
            _gameCamera.ResetProjectionMatrix();
            if (mirrored)
            {
                _gameCamera.projectionMatrix = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * _gameCamera.projectionMatrix;
                s_mirroredCamera = _gameCamera;
                if (!s_mirrorCallbacks)
                {
                    s_mirrorCallbacks = true;
                    RenderPipelineManager.beginCameraRendering += BeginMirroredCamera;
                    RenderPipelineManager.endCameraRendering += EndMirroredCamera;
                }
            }
            else s_mirroredCamera = null;
        }

        private void ReleaseTownMirror()
        {
            if (_gameCamera && s_mirroredCamera == _gameCamera) _gameCamera.ResetProjectionMatrix();
            s_mirroredCamera = null;
            GL.invertCulling = false;
        }

        // A mirrored projection turns front faces into back faces: flip the culling for that camera only.
        private static void BeginMirroredCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera && camera == s_mirroredCamera) GL.invertCulling = true;
        }

        private static void EndMirroredCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera && camera == s_mirroredCamera) GL.invertCulling = false;
        }
    }
}
