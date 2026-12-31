using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>
    /// PS1-style low-resolution rendering.
    /// Pixelates the rendered scene through a fixed-size buffer, then point-upscales.
    /// This is a visual post-effect, NOT a claim of reduced scene shading cost.
    /// Attach to a Camera and set the target resolution.
    ///
    /// Optimizations (Architect):
    ///  - RenderTexture is allocated on enable and recovered before camera rendering.
    ///  - OnRenderImage falls back to a passthrough Blit if the RT is missing.
    ///  - WebGL capability check disables low-res rendering when the RT format
    ///    is unsupported, falling back to native resolution.
    ///  - Runtime teardown uses Destroy (not DestroyImmediate).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PsxLowResRender : MonoBehaviour
    {
        public int targetWidth = 320;
        public int targetHeight = 240;
        public FilterMode filterMode = FilterMode.Point;
        /// <summary>
        /// URP only: the scene is rendered at targetHeight x this factor and box-filtered down
        /// (AzureDreams.URP UrpRenderScale + AzurePostProcessFeature). Each low-res pixel becomes
        /// the average of factor x factor samples, so point-sampled textures and geometry edges
        /// stop crawling/shimmering when the camera moves or zooms out. 2 = old behaviour.
        /// The rendered height is capped (UrpRenderScale), so very high factors degrade gracefully.
        /// </summary>
        [Range(1, 8)] public int supersampling = 8;
        /// <summary>
        /// "Native" internal resolution (graphics menu): no low-res pass; URP supersamples the
        /// scene against the window instead. Set by TowerGameController.InternalResolution.
        /// </summary>
        public bool nativeResolution;
        /// <summary>
        /// The title or a film covers the whole window with an opaque picture: the scene behind it is drawn tiny and
        /// without effects (it was still cleared, reduced and bloomed at 4K every frame).
        /// </summary>
        public static bool SceneHidden { get; set; }

        /// <summary>Particles with an "AzureGridParticles" pass (the tower mist) are on: AzurePostProcessFeature draws
        /// them into the reduced picture. Only while this component reduces it (ReducesPicture).</summary>
        public static bool GridParticles { get; set; }
        public bool ReducesPicture => isActiveAndEnabled && !nativeResolution &&
            UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        /// <summary>Grid width follows the window aspect (square pixels) instead of a stretched 4:3 grid.</summary>
        public bool squarePixels = true;
        /// <summary>
        /// Pick the height as an integer divisor of the window height closest to targetHeight
        /// (480 -> 540 on 1080p, 480 on 1440p), so every low-res pixel is the same size on screen.
        /// </summary>
        public bool integerScale;

        /// <summary>The low-res grid for a window of the given size (URP passes the camera's pixel size).</summary>
        public void ResolveTarget(int screenWidth, int screenHeight, out int width, out int height)
        {
            screenWidth = Mathf.Max(1, screenWidth);
            screenHeight = Mathf.Max(1, screenHeight);
            int requested = Mathf.Max(1, targetHeight);
            if (integerScale)
            {
                int factor = Mathf.Max(1, Mathf.RoundToInt((float)screenHeight / requested));
                height = Mathf.Max(1, screenHeight / factor);
                width = squarePixels ? Mathf.Max(1, Mathf.RoundToInt((float)screenWidth / factor)) : Mathf.Max(1, targetWidth);
            }
            else
            {
                height = requested;
                width = squarePixels ? Mathf.Max(1, Mathf.RoundToInt((float)requested * screenWidth / screenHeight))
                    : Mathf.Max(1, targetWidth);
            }
            width = Mathf.Min(width, SystemInfo.maxTextureSize);
            height = Mathf.Min(height, SystemInfo.maxTextureSize);
        }

        private Camera _camera;
        private RenderTexture _lowResRT;
        private bool _supported = true;

        void OnEnable()
        {
            _camera = GetComponent<Camera>();
            if (_camera == null) { _supported = false; return; }

            // WebGL capability fallback: if the RT format is unsupported, disable
            // low-res rendering and let the camera render to the backbuffer natively.
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
            {
                Debug.LogWarning("PsxLowResRender: ARGB32 RenderTexture unsupported on this platform; disabling low-res render.");
                _supported = false;
                return;
            }

            _supported = true;
            // Under a Scriptable Render Pipeline (URP) OnRenderImage never runs: the downsample is
            // done by AzureDreams.URP (AzurePostProcessFeature, UrpRenderScale) from targetWidth/
            // targetHeight, so the Built-in render texture would only waste memory.
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline) return;
            CreateRenderTexture();
        }

        void OnDisable()
        {
            if (_lowResRT != null)
            {
                _lowResRT.Release();
                if (Application.isPlaying) Destroy(_lowResRT);
                else DestroyImmediate(_lowResRT);
                _lowResRT = null;
            }
        }

        void CreateRenderTexture()
        {
            if (_lowResRT != null) return;
            _lowResRT = new RenderTexture(Mathf.Clamp(targetWidth, 1, SystemInfo.maxTextureSize), Mathf.Clamp(targetHeight, 1, SystemInfo.maxTextureSize), 0, RenderTextureFormat.ARGB32);
            _lowResRT.filterMode = filterMode;
            _lowResRT.wrapMode = TextureWrapMode.Clamp;
            // Do not redirect the Camera to this RT: that loses the backbuffer
            // presentation destination and can produce a self-blit/black game view.
            _supported = _lowResRT.Create();
        }

        void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            // Passthrough if low-res is disabled or the RT is missing (never allocate here).
            if (!_supported || nativeResolution || _lowResRT == null || !_lowResRT.IsCreated())
            {
                Graphics.Blit(src, dest);
                return;
            }

            // The source contains the completed scene; the destination belongs to Unity.
            // Downsample once, then present with nearest-neighbor. No per-frame allocation.
            Graphics.Blit(src, _lowResRT);
            Graphics.Blit(_lowResRT, dest);
        }

        void OnPreCull()
        {
            if (_supported && _lowResRT && !_lowResRT.IsCreated()) _lowResRT.Create();
        }
    }
}
