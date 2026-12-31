using System.Collections.Generic;
using AzureDreamsReimagined.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzureDreamsReimagined.URP
{
    /// <summary>
    /// The PS1 look (PsxLowResRender + AzurePostProcessFeature) downsamples the finished frame to
    /// 320x240. Rendering the scene at the full window size first shaded millions of pixels that
    /// the bilinear downsample then threw away (it only reads 2x2 texels per output pixel), which on
    /// WebGL / high-DPI screens is the dominant GPU cost. Render the scene at twice the low-res
    /// height instead: the downsampled image is the same (or steadier), at 5x (1080p) to 20x (4K)
    /// fewer pixels. The upscale to the window uses point filtering so pixel edges stay crisp.
    /// renderScale lives on the shared URP asset, so the original values are restored when the
    /// game stops (in the Editor, leaving Play mode) and the asset file is never left modified.
    /// </summary>
    static class UrpRenderScale
    {
        const float MinScale = 0.1f; // URP's range is 0.1 - 2.
        const float MaxScale = 2f;
        // Upper bound for the rendered height (8x8 of 240p = 1920 lines). Keeps 4K screens and the
        // 480p mode from rendering absurd sizes; the box filter simply averages fewer samples there.
        const float MaxRenderedHeight = 2160f;
        // Integer-scaled grid: a 1200-line window may go to 2400, otherwise it would only get 2x2 samples.
        const float MaxIntegerHeight = 2400f;

        static UniversalRenderPipelineAsset s_asset;
        static float s_originalScale = 1f;
        static UpscalingFilterSelection s_originalFilter;
        static HDRColorBufferPrecision s_originalPrecision;
        static bool s_modified;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            RenderPipelineManager.beginContextRendering -= BeforeFrame;
            RenderPipelineManager.beginContextRendering += BeforeFrame;
            Application.quitting -= Shutdown;
            Application.quitting += Shutdown;
        }

        // Leaving Play mode does not reload the domain: stop touching the asset in Edit mode.
        static readonly int DitherPixelSize = Shader.PropertyToID("_AzureDitherPixelSize");

        static void Shutdown()
        {
            Shader.SetGlobalFloat(DitherPixelSize, 1f);
            RenderPipelineManager.beginContextRendering -= BeforeFrame;
            Application.quitting -= Shutdown;
            Restore();
        }

        static void BeforeFrame(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            {
                Restore();
                return;
            }
            bool hidden = PsxLowResRender.SceneHidden;
            int relief = AdaptiveSupersampling.Update(hidden);
            if (s_asset != asset)
            {
                Restore();
                s_asset = asset;
                s_originalScale = asset.renderScale;
                s_originalFilter = asset.upscalingFilter;
                s_originalPrecision = asset.hdrColorBufferPrecision;
            }
            // The project is in gamma space: the 32-bit HDR format keeps only 33 of the 128 bright blues (65 for
            // red and green). 64-bit on computers; phones stay at 32, where the memory bandwidth matters more.
            var precision = AzureDreamsReimagined.MobileProfile.Active ? HDRColorBufferPrecision._32Bits : HDRColorBufferPrecision._64Bits;
            if (asset.hdrColorBufferPrecision != precision) asset.hdrColorBufferPrecision = precision;

            float scale = s_originalScale;
            float ditherPixel = 1f; // Render pixels per final pixel (KohWallFade dither grid).
            foreach (var camera in cameras)
            {
                if (!camera || camera.cameraType != CameraType.Game || camera.pixelHeight <= 0) continue;
                if (hidden) { scale = MinScale; break; }
                if (!camera.TryGetComponent(out PsxLowResRender lowRes) || !lowRes.isActiveAndEnabled) continue;
                if (lowRes.nativeResolution)
                {
                    // Native mode: supersample against the window (up to 2x2, capped at 2160 lines);
                    // URP's final blit averages it back down to the screen.
                    scale = AzureDreamsReimagined.MobileProfile.Active || relief > 0 ? 1f : // phones: no 2x2 supersampling
                        Mathf.Clamp(MaxRenderedHeight / camera.pixelHeight, 1f, MaxScale);
                    ditherPixel = scale;
                    break;
                }
                lowRes.ResolveTarget(camera.pixelWidth, camera.pixelHeight, out _, out int sourceHeight);
                // The optional retro pixelation shades at its own height before the low-res pass.
                if (camera.TryGetComponent(out PostProcessingController effects) && effects.isActiveAndEnabled &&
                    effects.enablePostProcessing && effects.lowResolution)
                    sourceHeight = Mathf.Max(sourceHeight, effects.pixelHeight);
                // Supersampling factor from PsxLowResRender (4 by default); the feature box-filters
                // it back down, so higher factors reduce shimmer rather than adding resolution.
                float supersampling = Mathf.Clamp(lowRes.supersampling >> relief, 1, 8);
                float renderedHeight = Mathf.Min(sourceHeight * supersampling, MaxRenderedHeight);
                scale = Mathf.Clamp(renderedHeight / camera.pixelHeight, MinScale, MaxScale);
                // Integer-scaled grid (480p): only 1x or 2x, so low pixel -> intermediate -> window
                // are all whole multiples and every pixel keeps exactly the same size on screen.
                if (lowRes.integerScale)
                    scale = 2f * camera.pixelHeight <= MaxIntegerHeight && sourceHeight * supersampling >= 2f * camera.pixelHeight
                        ? 2f : 1f;
                // Slow computer: fewer samples per grid pixel, always a whole number and never below 2x2, so every
                // grid pixel still covers exactly the same window pixels (1080p 4 -> 2, 1440p 3 -> 2, 4K 4 -> 2).
                if (lowRes.integerScale && relief > 0)
                {
                    int factor = Mathf.Max(1, Mathf.RoundToInt((float)camera.pixelHeight / Mathf.Max(1, sourceHeight)));
                    int samples = Mathf.RoundToInt(scale * factor);
                    if (samples > 2) scale = Mathf.Max(2, (samples + relief) / (relief + 1)) / (float)factor;
                }
                // Phones: at most 2x the low-res grid and never above the screen (was up to 8x / 2160
                // lines, ~10 M shaded pixels a frame on a 1080p phone). The grid itself is unchanged.
                if (AzureDreamsReimagined.MobileProfile.Active)
                    scale = Mathf.Clamp(Mathf.Min(sourceHeight * (2f - 0.5f * relief), camera.pixelHeight) / camera.pixelHeight, MinScale, 1f);
                lowRes.ResolveTarget(camera.pixelWidth, camera.pixelHeight, out _, out int gridHeight);
                ditherPixel = Mathf.Max(1f, scale * camera.pixelHeight / Mathf.Max(1, gridHeight));
                break;
            }

            // Below the window the low-res image is upscaled: keep pixel edges crisp (Point).
            // Above it (supersampling) URP's final blit downsamples with its usual filter.
            Shader.SetGlobalFloat(DitherPixelSize, ditherPixel);
            bool reduced = scale < 1f - 0.001f;
            if (Mathf.Abs(asset.renderScale - scale) > 0.001f) asset.renderScale = scale;
            var filter = reduced ? UpscalingFilterSelection.Point : s_originalFilter;
            if (asset.upscalingFilter != filter) asset.upscalingFilter = filter;
            s_modified = Mathf.Abs(scale - s_originalScale) > 0.001f || filter != s_originalFilter || precision != s_originalPrecision;
        }

        static void Restore()
        {
            if (s_asset && s_modified)
            {
                s_asset.renderScale = s_originalScale;
                s_asset.upscalingFilter = s_originalFilter;
                s_asset.hdrColorBufferPrecision = s_originalPrecision;
            }
            s_modified = false;
            s_asset = null;
        }
    }
}
