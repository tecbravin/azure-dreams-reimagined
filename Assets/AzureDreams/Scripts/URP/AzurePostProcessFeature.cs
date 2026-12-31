using AzureDreamsReimagined.Rendering;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace AzureDreamsReimagined.URP
{
    /// <summary>
    /// URP replacement for the two OnRenderImage effects, which URP never calls. Add it to the URP
    /// renderer. For each game camera it reads the camera's own components and applies them in the
    /// same order as the Built-in chain:
    ///   1. PostProcessingController: Hidden/AzureDreams/URP/PostProcess (FXAA, bloom, grading, AO, DOF...),
    ///      then Hidden/AzureDreams/URP/PSX Color Quantization on a point-filtered low-resolution buffer;
    ///   2. PsxLowResRender: point downsample to its target size and back;
    ///   3. the rare-item glows (GlowHalo, Shaders/RareGlow) on top, at the camera target's resolution.
    /// Parameters come from the same methods the Built-in path uses, so both pipelines match.
    /// </summary>
    public sealed class AzurePostProcessFeature : ScriptableRendererFeature
    {
        [SerializeField] Shader _effectShader;
        [SerializeField] Shader _retroShader;
        [SerializeField] RenderPassEvent _event = RenderPassEvent.BeforeRenderingPostProcessing;

        Material _effect;
        Material _retro;
        Material _glow;
        readonly Vector4[] _glowShapes = new Vector4[GlowHalo.MaxScreenGlows];
        readonly Vector4[] _glowGpuShapes = new Vector4[GlowHalo.MaxScreenGlows];
        readonly Vector4[] _glowColors = new Vector4[GlowHalo.MaxScreenGlows];
        // Four float4s hold the 4x4 screen-region bit masks (one bit per halo).
        readonly Vector4[] _glowRegionMasks = new Vector4[4];
        AzurePostProcessPass _pass;
        SceneCopyPass _copies;
        static readonly int WaterDepthId = Shader.PropertyToID("_AzureWaterDepth");
        static readonly int WaterRefractionId = Shader.PropertyToID("_AzureWaterRefraction");

        public override void Create()
        {
            _pass = new AzurePostProcessPass { renderPassEvent = _event };
            _copies = new SceneCopyPass { renderPassEvent = RenderPassEvent.AfterRenderingOpaques };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            if (renderingData.cameraData.cameraType != CameraType.Game || !camera || PsxLowResRender.SceneHidden) return;
            camera.TryGetComponent(out PostProcessingController effects);
            camera.TryGetComponent(out PsxLowResRender lowRes);
            bool materials = EnsureMaterials(); // the low-res reduction uses the shader even with the effects off
            bool useEffects = effects && effects.isActiveAndEnabled && effects.enablePostProcessing && materials;
            bool useLowRes = lowRes && lowRes.isActiveAndEnabled && !lowRes.nativeResolution;
            // Water (AzureWater.hlsl): the depth texture for shore foam, the opaque texture for refraction.
            // Asked through a pass that runs right after the opaque geometry (SceneCopyPass): URP makes the
            // copies just before the first pass that wants them. Asking in the post-process pass made the
            // depth copy AFTER the water was drawn, so the water read an unfilled texture (no foam at the
            // banks, a block of foam in the screen corner).
            int water = effects ? PostProcessingController.WaterQuality : 0;
            bool waterInputs = water >= 1 && (useEffects || useLowRes);
            Shader.SetGlobalFloat(WaterDepthId, waterInputs || renderingData.cameraData.requiresDepthTexture ? 1f : 0f);
            Shader.SetGlobalFloat(WaterRefractionId, (waterInputs && water >= 2) || renderingData.cameraData.requiresOpaqueTexture ? 1f : 0f);
            if (!useEffects && !useLowRes) return;

            int lowWidth = 0, lowHeight = 0;
            if (useLowRes) lowRes.ResolveTarget(camera.pixelWidth, camera.pixelHeight, out lowWidth, out lowHeight);
            _pass.Setup(useEffects ? effects : null, useLowRes ? lowRes : null, _effect, _retro, lowWidth, lowHeight);
            Vector4 glowBounds = default;
            int glows = EnsureGlowMaterial() ? GlowHalo.CollectScreenGlows(camera, _glowShapes, _glowColors, out glowBounds) : 0;
            for (int i = 0; i < glows; i++)
            {
                var shape = _glowShapes[i];
                shape.z = 1f / Mathf.Max(shape.z, 1e-5f);
                _glowGpuShapes[i] = shape;
            }
            bool useGlowRegions = glows >= 6;
            if (useGlowRegions) BuildGlowRegionMasks(_glowShapes, glows, camera.aspect, _glowRegionMasks);
            _pass.SetupGlows(glows > 0 ? _glow : null, _glowGpuShapes, _glowColors, _glowRegionMasks,
                glows, camera.aspect, glowBounds, useGlowRegions);
            // The effects read the final depth attachment, not URP's copy: asking for the copy here made URP
            // duplicate the whole supersampled depth buffer every frame (with MSAA there is no other source).
            bool multisampled = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1;
            var inputs = useEffects && effects.NeedsDepth && multisampled ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None;
            _pass.ConfigureInput(inputs);
            if (water >= 1 || (glows > 0 && multisampled))
            {
                _copies.ConfigureInput(water >= 2 ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color : ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(_copies);
            }
            renderer.EnqueuePass(_pass);
        }

        static void BuildGlowRegionMasks(Vector4[] shapes, int count, float aspect, Vector4[] masks)
        {
            for (int i = 0; i < masks.Length; i++) masks[i] = Vector4.zero;
            for (int glow = 0; glow < count; glow++)
            {
                var shape = shapes[glow];
                float radius = Mathf.Max(shape.z, 1e-5f);
                float radiusX = radius / Mathf.Max(.01f, aspect);
                int bit = 1 << glow;
                for (int y = 0; y < 4; y++)
                {
                    float y0 = y * .25f, y1 = y0 + .25f;
                    if (shape.y + radius < y0 || shape.y - radius > y1) continue;
                    for (int x = 0; x < 4; x++)
                    {
                        float x0 = x * .25f, x1 = x0 + .25f;
                        if (shape.x + radiusX < x0 || shape.x - radiusX > x1) continue;
                        int region = y * 4 + x;
                        int group = region >> 2;
                        int slot = region & 3;
                        var value = masks[group];
                        if (slot == 0) value.x += bit;
                        else if (slot == 1) value.y += bit;
                        else if (slot == 2) value.z += bit;
                        else value.w += bit;
                        masks[group] = value;
                    }
                }
            }
        }

        bool EnsureMaterials()
        {
            if (!_effect)
            {
                var shader = _effectShader ? _effectShader : Shader.Find("Hidden/AzureDreams/URP/PostProcess");
                if (shader) _effect = CoreUtils.CreateEngineMaterial(shader);
            }
            if (!_retro)
            {
                var shader = _retroShader ? _retroShader : Shader.Find("Hidden/AzureDreams/URP/PSX Color Quantization");
                if (shader) _retro = CoreUtils.CreateEngineMaterial(shader);
            }
            return _effect;
        }

        bool EnsureGlowMaterial()
        {
            if (_glow) return true;
            var shader = Resources.Load<Shader>("Shaders/RareGlow");
            if (shader && shader.isSupported) _glow = CoreUtils.CreateEngineMaterial(shader);
            return _glow;
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_effect);
            CoreUtils.Destroy(_retro);
            CoreUtils.Destroy(_glow);
            _effect = _retro = _glow = null;
        }
    }

    /// <summary>Draws nothing: its inputs make URP copy the scene depth/colour before the transparent water.</summary>
    sealed class SceneCopyPass : ScriptableRenderPass
    {
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) { }
    }

    sealed class AzurePostProcessPass : ScriptableRenderPass
    {
        static readonly int CameraDepth = Shader.PropertyToID("_AzureSceneDepth");
        static readonly int SourceTexelSize = Shader.PropertyToID("_AzureSourceTexelSize");
        static readonly int PassParams = Shader.PropertyToID("_AzurePassParams");
        static readonly int EffectFlags = Shader.PropertyToID("_AzureEffectFlags");
        static readonly int BloomTex = Shader.PropertyToID("_AzureBloomTex");
        static readonly int BloomLevel = Shader.PropertyToID("_AzureBloomLevel");
        static readonly int AOTex = Shader.PropertyToID("_AzureAOTex");
        static readonly int GridCell = Shader.PropertyToID("_AzureGridCell");
        static readonly ShaderTagId GridParticlesTag = new ShaderTagId("AzureGridParticles");
        static readonly int GlowShape = Shader.PropertyToID("_AzureGlowShape");
        static readonly int GlowColor = Shader.PropertyToID("_AzureGlowColor");
        static readonly int GlowInfo = Shader.PropertyToID("_AzureGlowInfo");
        static readonly int GlowBounds = Shader.PropertyToID("_AzureGlowBounds");
        static readonly int GlowRegionMasks = Shader.PropertyToID("_AzureGlowRegionMasks");

        // Passes of Hidden/AzureDreams/URP/PostProcess.
        const int CompositePass = 0, BloomPrefilterPass = 1, BloomDownPass = 2, BloomUpPass = 3, AOPass = 4, AOBlurPass = 5,
            DepthReducePass = 6, AreaDownPass = 7, GatherPass = 8, FinishPass = 9, QuadDownPass = 10, BloomBlendPass = 11;
        static readonly int DepthReduced = Shader.PropertyToID("_AzureDepthReduced");
        const int MaxBloomLevels = 6;

        PostProcessingController _effects;
        PsxLowResRender _lowRes;
        int _lowWidth, _lowHeight;
        Material _effect;
        Material _retro;
        Material _glow;
        Vector4[] _glowShapes, _glowColors;
        Vector4[] _glowRegionMasks;
        Vector4 _glowInfo, _glowBounds;
        bool _fullViewport;
        float _depthReduced; // 1: this frame's depth handle is the reduced one (depth, fog); 2: it holds the fog alone
        readonly TextureHandle[] _bloomDown = new TextureHandle[MaxBloomLevels];
        readonly int[] _bloomWidth = new int[MaxBloomLevels], _bloomHeight = new int[MaxBloomLevels];

        class PassData
        {
            public TextureHandle source;
            public TextureHandle depth;
            public Material material;
            public int pass;
            public Vector4 texelSize;
            public Vector4 passParams;
            public Vector4 effectFlags;
            public bool bilinear;
            public float depthReduced;
            public bool hasExtra0, hasExtra1;
            public TextureHandle extra0, extra1;
            public int extra0Id, extra1Id;
        }

        class GridParticleData
        {
            public TextureHandle depth;
            public RendererListHandle list;
            public Vector4 cell;
        }

        class GlowData
        {
            public TextureHandle depth;
            public Material material;
            public Vector4[] shapes, colors, regionMasks;
            public Vector4 info, bounds;
            public bool defaultViewport;
            public int width, height;
        }

        public AzurePostProcessPass()
        {
            // The passes read the camera colour, so URP must not render straight to the back buffer.
            requiresIntermediateTexture = true;
            profilingSampler = new ProfilingSampler("AzureDreams Post Process");
        }

        public void Setup(PostProcessingController effects, PsxLowResRender lowRes, Material effect, Material retro,
            int lowWidth, int lowHeight)
        {
            _lowWidth = lowWidth;
            _lowHeight = lowHeight;
            _effects = effects;
            _lowRes = lowRes;
            _effect = effect;
            _retro = retro;
        }

        /// <summary>Rare-item glows of this frame; a null material means none.</summary>
        public void SetupGlows(Material material, Vector4[] shapes, Vector4[] colors, Vector4[] regionMasks,
            int count, float aspect, Vector4 bounds, bool useRegions)
        {
            _glow = material;
            _glowShapes = shapes;
            _glowColors = colors;
            _glowRegionMasks = regionMasks;
            _glowInfo = new Vector4(count, aspect, useRegions ? 1f : 0f, 0f);
            _glowBounds = bounds;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var cameraData = frameData.Get<UniversalCameraData>();
            TextureHandle cameraColor = resources.activeColorTexture;
            TextureHandle color = cameraColor;
            TextureDesc desc = renderGraph.GetTextureDesc(color);
            desc.clearBuffer = false;
            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;
            int width = desc.width, height = desc.height;
            // Alone on screen (no overlay camera on top, as in a fusion), the finished image can replace the camera
            // colour instead of being written back into it: URP's final blit takes a source of any size.
            _fullViewport = cameraData.isDefaultViewport;
            bool ownsFrame = cameraData.renderType == CameraRenderType.Base && cameraData.resolveFinalTarget && cameraData.isDefaultViewport;
            // The opaque-only copy is correct for water, but not for effects applied after actors.
            // Actors now write their upright depth during transparents. Sample that final attachment
            // locally without moving the global URP copy (water still needs it before transparents).
            TextureHandle finalDepth = resources.cameraDepthTexture;
            if (resources.activeDepthTexture.IsValid() &&
                renderGraph.GetTextureDesc(resources.activeDepthTexture).msaaSamples == MSAASamples.None)
                finalDepth = resources.activeDepthTexture;
            TextureHandle depth = _effects && _effects.NeedsDepth ? finalDepth : TextureHandle.nullHandle;

            // 1. Reduce the supersampled scene to the low-resolution grid FIRST (PsxLowResRender),
            //    so the effects below run on the final pixels: their radii mean the same thing at
            //    any supersampling factor, and they shade 30-60x fewer pixels than the full frame.
            int workWidth = width, workHeight = height;
            FilterMode workFilter = desc.filterMode;
            if (_lowRes)
            {
                int lowWidth = Mathf.Clamp(_lowWidth, 1, SystemInfo.maxTextureSize);
                int lowHeight = Mathf.Clamp(_lowHeight, 1, SystemInfo.maxTextureSize);
                // Down to the grid: one exact 4:1 average when that is what is left (1080p, 4K), a bilinear blit when
                // it is 2:1, and an exact area average otherwise (1440p -> 480 is 3:1; a bilinear tap weighed its
                // texels unevenly). Higher ratios (240p) take exact 2:1 bilinear steps first.
                int stepWidth = width, stepHeight = height;
                bool QuadLeft() => _effect && stepHeight == lowHeight * 4 && stepWidth == lowWidth * 4;
                while (!QuadLeft() && (stepWidth / 4 >= lowWidth && stepHeight / 4 >= lowHeight || CloseTo(stepHeight, lowHeight * 4)))
                {
                    stepWidth /= 2;
                    stepHeight /= 2;
                    var half = Target(renderGraph, desc, "AzureDreams Low Res Box", stepWidth, stepHeight, FilterMode.Bilinear);
                    Draw(renderGraph, "AzureDreams Low Res Box", color, half, null, 0, stepWidth * 2, stepHeight * 2, TextureHandle.nullHandle, true);
                    color = half;
                }
                workFilter = _lowRes.filterMode;
                if (stepWidth != lowWidth || stepHeight != lowHeight)
                {
                    var low = Target(renderGraph, desc, "AzureDreams Low Res", lowWidth, lowHeight, workFilter);
                    bool quad = QuadLeft(), plainBlit = !quad && (!_effect || CloseTo(stepHeight, lowHeight * 2) || CloseTo(stepHeight, lowHeight));
                    Draw(renderGraph, "AzureDreams Low Res Down", color, low, plainBlit ? null : _effect, plainBlit ? 0 : quad ? QuadDownPass : AreaDownPass,
                        stepWidth, stepHeight, TextureHandle.nullHandle, true, passParams: new Vector4(lowWidth, lowHeight, 0f, 0f));
                    color = low;
                }
                workWidth = lowWidth;
                workHeight = lowHeight;
                if (PsxLowResRender.GridParticles && finalDepth.IsValid())
                    RecordGridParticles(renderGraph, frameData, cameraData, color, finalDepth,
                        new Vector4((float)width / lowWidth, (float)height / lowHeight, width - 1, height - 1));
            }

            // The grid is enlarged straight to the window's size when every grid pixel is a whole number of window
            // pixels. The scene is supersampled, so writing it back meant filling up to four times as many pixels
            // (8 million at 1080p) for URP to average down again. The image is 8-bit by then, like the window.
            TextureHandle output = cameraColor;
            int windowWidth = cameraData.camera.pixelWidth, windowHeight = cameraData.camera.pixelHeight;
            if (ownsFrame && _lowRes && windowHeight < height && windowWidth % workWidth == 0 && windowHeight % workHeight == 0)
            {
                var windowDesc = desc;
                if (_effects) windowDesc.colorFormat = GraphicsFormat.R8G8B8A8_UNorm; // the effects end in 0..1, dithered
                output = Target(renderGraph, windowDesc, "AzureDreams Window", windowWidth, windowHeight, FilterMode.Bilinear);
            }

            // 2. Effects on the working image.
            bool finished = false; // the Finish pass already wrote the camera target
            _depthReduced = 0f;
            if (_effects)
            {
                _effects.ApplyEffectParameters(_effect);
                // One depth value per grid pixel that represents the whole cell, like its colour does.
                int cellSamples = Mathf.Clamp(Mathf.RoundToInt((float)height / workHeight), 1, 4);
                // FXAA is redundant (and blurs) when the frame is supersampled: the box downsample
                // or the URP downscale to the screen already anti-aliases it.
                bool fxaaAllowed = !_lowRes && cameraData.renderScale <= 1.001f;
                bool bloom = _effects.bloom && _effects.bloomIntensity > 0f;
                bool aoActive = _effects.ambientOcclusion && _effects.aoIntensity > 0f;
                bool needsEyeDepth = aoActive || _effects.depthOfField || _effects.dialogueDof > 0.01f;
                bool needsFog = _effects.FogActive;
                if (depth.IsValid() && cellSamples > 1 && (needsEyeDepth || needsFog))
                {
                    bool fogHalf = needsFog && !needsEyeDepth
                        && SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, GraphicsFormatUsage.Render)
                        && SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, GraphicsFormatUsage.Sample);
                    bool useSingleChannel = needsFog != needsEyeDepth // one of the two alone fits one channel
                        && SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.Render)
                        && SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.Sample);
                    if (fogHalf || useSingleChannel || SystemInfo.IsFormatSupported(GraphicsFormat.R32G32_SFloat, GraphicsFormatUsage.Render))
                    {
                        var depthDesc = desc;
                        depthDesc.colorFormat = fogHalf ? GraphicsFormat.R16_SFloat : useSingleChannel ? GraphicsFormat.R32_SFloat : GraphicsFormat.R32G32_SFloat;
                        var reduced = Target(renderGraph, depthDesc, "AzureDreams Grid Depth", workWidth, workHeight, FilterMode.Point);
                        Draw(renderGraph, "AzureDreams Depth Reduce", depth, reduced, _effect, DepthReducePass, workWidth, workHeight, depth, false,
                            passParams: new Vector4(cellSamples, needsEyeDepth ? 1f : 0f, needsFog ? 1f : 0f, 0f));
                        depth = reduced;
                        _depthReduced = needsEyeDepth ? 1f : 2f;
                    }
                }
                bool ao = aoActive && depth.IsValid();
                TextureHandle bloomTex = bloom ? RecordBloom(renderGraph, desc, color, workWidth, workHeight) : TextureHandle.nullHandle;
                TextureHandle aoTex = ao ? RecordAmbientOcclusion(renderGraph, desc, workWidth, workHeight, depth) : TextureHandle.nullHandle;
                // w: dither the 8-bit output against banding, unless the retro pass quantizes with its own dither.
                bool retro = _retro && _effects.RetroActive;
                var flags = new Vector4(fxaaAllowed ? 1 : 0, bloomTex.IsValid() ? 1 : 0, aoTex.IsValid() ? 1 : 0, retro ? 0 : 1);

                var ldrDesc = desc;
                ldrDesc.colorFormat = GraphicsFormat.R8G8B8A8_UNorm;
                if (_retro && _effects.RetroActive)
                {
                    // Main effect into a point-filtered buffer at the retro resolution, then quantize.
                    _effects.RetroTargetSize(workWidth, workHeight, out int retroWidth, out int retroHeight);
                    var pixels = Target(renderGraph, ldrDesc, "AzureDreams Retro Pixels", retroWidth, retroHeight, FilterMode.Point);
                    Draw(renderGraph, "AzureDreams Effect", color, pixels, _effect, CompositePass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex, extra1: aoTex, extra1Id: AOTex);
                    bool copyOnly = !_effects.colorQuantization && (!_effects.crtScanlines || _effects.scanlineStrength <= 0f);
                    if (copyOnly && retroWidth == workWidth && retroHeight == workHeight && workFilter == FilterMode.Point)
                        color = pixels;
                    else
                    {
                        _effects.ApplyRetroParameters(_retro, retroHeight);
                        var retroOut = Target(renderGraph, ldrDesc, "AzureDreams Retro", workWidth, workHeight, workFilter);
                        Draw(renderGraph, "AzureDreams Color Quantization", pixels, retroOut, _retro, 0, retroWidth, retroHeight, TextureHandle.nullHandle, false);
                        color = retroOut;
                    }
                }
                else if (bloomTex.IsValid() && _lowRes && _lowRes.filterMode == FilterMode.Point && !MobileProfile.Active)
                {
                    // The scene keeps its hard pixels; the bloom is added at the camera target's resolution, so a
                    // soft light is not cut into blocks (most visible in 240p). Phones keep the cheaper single pass.
                    var gathered = Target(renderGraph, desc, "AzureDreams Gather", workWidth, workHeight, FilterMode.Point);
                    Draw(renderGraph, "AzureDreams Gather", color, gathered, _effect, GatherPass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: aoTex, extra0Id: AOTex);
                    Draw(renderGraph, "AzureDreams Finish", gathered, output, _effect, FinishPass, workWidth, workHeight,
                        TextureHandle.nullHandle, false, passParams: new Vector4(workWidth / 2, workHeight / 2, 0f, 0f),
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex);
                    color = gathered;
                    finished = true;
                }
                else
                {
                    var effectOut = Target(renderGraph, ldrDesc, "AzureDreams Effect", workWidth, workHeight, workFilter);
                    Draw(renderGraph, "AzureDreams Effect", color, effectOut, _effect, CompositePass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex, extra1: aoTex, extra1Id: AOTex);
                    color = effectOut;
                }
            }

            // 3. Back to the camera target, or on to the window (see above). With an overlay camera in the stack
            //    (the fusion glow) the camera target itself is written, because the next camera draws over it.
            if (!color.Equals(cameraColor))
            {
                bool bilinear = _lowRes && _lowRes.filterMode != FilterMode.Point;
                if (!_lowRes && ownsFrame) output = color; // native resolution: already the size of the camera target
                else if (!finished) Draw(renderGraph, _lowRes ? "AzureDreams Low Res Up" : "AzureDreams Copy Back", color, output, null, 0,
                    workWidth, workHeight, TextureHandle.nullHandle, bilinear);
                // 4. Soft glows over the enlarged image, so they are not cut into the low-res pixels.
                if (_glow && finalDepth.IsValid())
                    RecordGlows(renderGraph, output, finalDepth, cameraData.isDefaultViewport);
                if (!output.Equals(cameraColor)) resources.cameraColor = output;
            }
        }

        /// <summary>Soft, large particles (the tower mist) over the reduced picture, cut by the scene's final depth.</summary>
        static void RecordGridParticles(RenderGraph renderGraph, ContextContainer frameData, UniversalCameraData cameraData,
            TextureHandle destination, TextureHandle depth, Vector4 cell)
        {
            var renderingData = frameData.Get<UniversalRenderingData>();
            using var builder = renderGraph.AddRasterRenderPass<GridParticleData>("AzureDreams Grid Particles", out var data);
            var drawing = RenderingUtils.CreateDrawingSettings(GridParticlesTag, renderingData, cameraData,
                frameData.Get<UniversalLightData>(), SortingCriteria.CommonTransparent);
            data.list = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawing,
                new FilteringSettings(RenderQueueRange.transparent)));
            data.depth = depth;
            data.cell = cell;
            builder.UseRendererList(data.list);
            builder.UseTexture(depth);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (GridParticleData d, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalTexture(CameraDepth, d.depth);
                context.cmd.SetGlobalVector(GridCell, d.cell);
                context.cmd.DrawRendererList(d.list);
            });
        }

        /// <summary>Screen-blends the glows onto the camera target without retaining a scene-colour source.</summary>
        void RecordGlows(RenderGraph renderGraph, TextureHandle destination, TextureHandle depth, bool defaultViewport)
        {
            using var builder = renderGraph.AddRasterRenderPass<GlowData>("AzureDreams Rare Glow", out var data, profilingSampler);
            data.depth = depth;
            data.material = _glow;
            data.shapes = _glowShapes;
            data.colors = _glowColors;
            data.regionMasks = _glowRegionMasks;
            data.info = _glowInfo;
            data.bounds = _glowBounds;
            var targetDesc = renderGraph.GetTextureDesc(destination);
            data.width = targetDesc.width;
            data.height = targetDesc.height;
            data.defaultViewport = defaultViewport;
            builder.UseTexture(depth);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (GlowData d, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalTexture(CameraDepth, d.depth);
                context.cmd.SetGlobalVectorArray(GlowShape, d.shapes);
                context.cmd.SetGlobalVectorArray(GlowColor, d.colors);
                if (d.info.z > 0f) context.cmd.SetGlobalVectorArray(GlowRegionMasks, d.regionMasks);
                context.cmd.SetGlobalVector(GlowInfo, d.info);
                context.cmd.SetGlobalVector(GlowBounds, d.bounds);
                // The glow shader does not sample scene colour. Draw the full-screen triangle directly so
                // RenderGraph need not retain/bind a colour source solely for Blitter's vertex path.
                if (d.defaultViewport && d.width > 0 && d.height > 0)
                {
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(d.bounds.x * d.width), 0, d.width);
                    int x1 = Mathf.Clamp(Mathf.CeilToInt(d.bounds.z * d.width), 0, d.width);
                    float yMin = Mathf.Min(d.bounds.y, 1f - d.bounds.w);
                    float yMax = Mathf.Max(d.bounds.w, 1f - d.bounds.y);
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(yMin * d.height), 0, d.height);
                    int y1 = Mathf.Clamp(Mathf.CeilToInt(yMax * d.height), 0, d.height);
                    if (x1 > x0 && y1 > y0)
                    {
                        context.cmd.EnableScissorRect(new Rect(x0, y0, x1 - x0, y1 - y0));
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1);
                        context.cmd.DisableScissorRect();
                    }
                }
                else
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1);
            });
        }

        /// <summary>Dual-filter bloom: prefilter to half size, downsample chain, upsample back. Returns the half-size result.</summary>
        TextureHandle RecordBloom(RenderGraph renderGraph, TextureDesc desc, TextureHandle source, int width, int height)
        {
            var bloomDesc = desc;
            if (SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render) &&
                SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Sample))
                bloomDesc.colorFormat = GraphicsFormat.B10G11R11_UFloatPack32;
            int levels = 0, w = width, h = height;
            int levelLimit = MobileProfile.Active ? Mathf.Min(MaxBloomLevels, height <= 540 ? 3 : 4) : MaxBloomLevels;
            while (levels < levelLimit && w / 2 >= 4 && h / 2 >= 4)
            {
                w /= 2;
                h /= 2;
                _bloomWidth[levels] = w;
                _bloomHeight[levels] = h;
                _bloomDown[levels] = Target(renderGraph, bloomDesc, "AzureDreams Bloom Down", w, h, FilterMode.Bilinear);
                if (levels == 0)
                    Draw(renderGraph, "AzureDreams Bloom Prefilter", source, _bloomDown[0], _effect, BloomPrefilterPass, width, height, TextureHandle.nullHandle, true);
                else
                    Draw(renderGraph, "AzureDreams Bloom Down", _bloomDown[levels - 1], _bloomDown[levels], _effect, BloomDownPass,
                        _bloomWidth[levels - 1], _bloomHeight[levels - 1], TextureHandle.nullHandle, true);
                levels++;
            }
            if (levels == 0) return TextureHandle.nullHandle;
            // Keep the sampled path for formats without hardware blending.
            bool blend = _fullViewport && SystemInfo.IsFormatSupported(bloomDesc.colorFormat, GraphicsFormatUsage.Blend);
            TextureHandle up = _bloomDown[levels - 1];
            for (int i = levels - 2; i >= 0; i--)
            {
                var target = blend ? _bloomDown[i] : Target(renderGraph, bloomDesc, "AzureDreams Bloom Up", _bloomWidth[i], _bloomHeight[i], FilterMode.Bilinear);
                Draw(renderGraph, "AzureDreams Bloom Up", up, target, _effect, blend ? BloomBlendPass : BloomUpPass, _bloomWidth[i + 1], _bloomHeight[i + 1],
                    TextureHandle.nullHandle, true, extra0: blend ? TextureHandle.nullHandle : _bloomDown[i], extra0Id: BloomLevel);
                up = target;
            }
            return up;
        }

        /// <summary>Crease ambient occlusion at up to 540 lines (half of 1080p), then a depth-aware blur.</summary>
        TextureHandle RecordAmbientOcclusion(RenderGraph renderGraph, TextureDesc desc, int width, int height, TextureHandle depth)
        {
            int w = width, h = height;
            // Half resolution from 720p to 1080p, with a floor for small targets (capped at 360p on WebGL/mobile).
            int maxLines = PostProcessingController.LowEndPlatform
                ? Mathf.Clamp(height / 2, 240, 360)
                : Mathf.Clamp(height / 2, 360, 540);
            if (height > maxLines)
            {
                h = maxLines;
                w = Mathf.Max(1, Mathf.RoundToInt(width * ((float)h / height)));
            }
            var aoDesc = desc;
            if (SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render))
                aoDesc.colorFormat = GraphicsFormat.R8_UNorm;
            // Radius: 5 px of a 480-line image; range in world units (a tower tile is 1).
            var aoParams = new Vector4(Mathf.Max(2f, 5f * h / 480f), 0.8f, 0f, 0f);
            var raw = Target(renderGraph, aoDesc, "AzureDreams AO", w, h, FilterMode.Bilinear);
            Draw(renderGraph, "AzureDreams AO", depth, raw, _effect, AOPass, w, h, depth, false, passParams: aoParams);
            var blurX = Target(renderGraph, aoDesc, "AzureDreams AO Blur", w, h, FilterMode.Bilinear);
            Draw(renderGraph, "AzureDreams AO Blur H", raw, blurX, _effect, AOBlurPass, w, h, depth, false, passParams: new Vector4(0, 0, 1, 0));
            var blurY = Target(renderGraph, aoDesc, "AzureDreams AO Blur", w, h, FilterMode.Bilinear);
            Draw(renderGraph, "AzureDreams AO Blur V", blurX, blurY, _effect, AOBlurPass, w, h, depth, false, passParams: new Vector4(0, 0, 0, 1));
            return blurY;
        }

        static bool CloseTo(int size, int target) => Mathf.Abs(size - target) <= target * 0.01f;

        static TextureHandle Target(RenderGraph renderGraph, TextureDesc desc, string name, int width, int height, FilterMode filter)
        {
            desc.name = name;
            desc.width = width;
            desc.height = height;
            desc.filterMode = filter;
            desc.wrapMode = TextureWrapMode.Clamp;
            return renderGraph.CreateTexture(desc);
        }

        void Draw(RenderGraph renderGraph, string name, TextureHandle source, TextureHandle destination, Material material, int pass,
            int sourceWidth, int sourceHeight, TextureHandle depth, bool bilinear, Vector4 passParams = default, Vector4 flags = default,
            TextureHandle extra0 = default, int extra0Id = 0, TextureHandle extra1 = default, int extra1Id = 0)
        {
            using var builder = renderGraph.AddRasterRenderPass<PassData>(name, out var data, profilingSampler);
            data.source = source;
            data.depth = depth;
            data.material = material;
            data.pass = pass;
            data.texelSize = new Vector4(1f / sourceWidth, 1f / sourceHeight, sourceWidth, sourceHeight);
            data.passParams = passParams;
            data.effectFlags = flags;
            data.bilinear = bilinear;
            data.depthReduced = _depthReduced;
            data.hasExtra0 = extra0Id != 0 && extra0.IsValid();
            data.hasExtra1 = extra1Id != 0 && extra1.IsValid();
            data.extra0 = extra0;
            data.extra1 = extra1;
            data.extra0Id = extra0Id;
            data.extra1Id = extra1Id;
            builder.UseTexture(source);
            if (data.hasExtra0) builder.UseTexture(extra0);
            if (data.hasExtra1) builder.UseTexture(extra1);
            if (depth.IsValid())
            {
                // Declare the exact attachment sampled by this draw, including transparent actors.
                if (!depth.Equals(source)) builder.UseTexture(depth);
                builder.UseAllGlobalTextures(true);
            }
            // Per-pass values go through command-buffer globals: material properties set inside a
            // render function are not snapshotted per draw, so passes sharing one material would all
            // see the last value.
            builder.AllowGlobalStateModification(true);
            bool accumulates = material == _effect && pass == BloomBlendPass;
            builder.SetRenderAttachment(destination, 0, accumulates ? AccessFlags.ReadWrite :
                _fullViewport ? AccessFlags.WriteAll : AccessFlags.Write);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
            {
                if (d.material)
                {
                    if (d.depth.IsValid()) context.cmd.SetGlobalTexture(CameraDepth, d.depth);
                    context.cmd.SetGlobalFloat(DepthReduced, d.depthReduced);
                    context.cmd.SetGlobalVector(SourceTexelSize, d.texelSize);
                    context.cmd.SetGlobalVector(PassParams, d.passParams);
                    context.cmd.SetGlobalVector(EffectFlags, d.effectFlags);
                    if (d.hasExtra0) context.cmd.SetGlobalTexture(d.extra0Id, d.extra0);
                    if (d.hasExtra1) context.cmd.SetGlobalTexture(d.extra1Id, d.extra1);
                    Blitter.BlitTexture(context.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, d.pass);
                }
                else
                    Blitter.BlitTexture(context.cmd, d.source, new Vector4(1, 1, 0, 0), 0, d.bilinear);
            });
        }
    }
}
