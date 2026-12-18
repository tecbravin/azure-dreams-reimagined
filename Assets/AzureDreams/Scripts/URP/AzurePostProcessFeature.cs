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
        readonly Vector4[] _glowColors = new Vector4[GlowHalo.MaxScreenGlows];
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
            if (renderingData.cameraData.cameraType != CameraType.Game || !camera) return;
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
            int water = camera.TryGetComponent(out PostProcessingController _) ? PostProcessingController.WaterQuality : 0;
            bool waterInputs = water >= 1 && (useEffects || useLowRes);
            Shader.SetGlobalFloat(WaterDepthId, waterInputs || renderingData.cameraData.requiresDepthTexture ? 1f : 0f);
            Shader.SetGlobalFloat(WaterRefractionId, (waterInputs && water >= 2) || renderingData.cameraData.requiresOpaqueTexture ? 1f : 0f);
            if (!useEffects && !useLowRes) return;

            int lowWidth = 0, lowHeight = 0;
            if (useLowRes) lowRes.ResolveTarget(camera.pixelWidth, camera.pixelHeight, out lowWidth, out lowHeight);
            _pass.Setup(useEffects ? effects : null, useLowRes ? lowRes : null, _effect, _retro, lowWidth, lowHeight);
            int glows = EnsureGlowMaterial() ? GlowHalo.CollectScreenGlows(camera, _glowShapes, _glowColors) : 0;
            _pass.SetupGlows(glows > 0 ? _glow : null, _glowShapes, _glowColors, glows, camera.aspect);
            // The effects read the final depth attachment, not URP's copy: asking for the copy here made URP
            // duplicate the whole supersampled depth buffer every frame (with MSAA there is no other source).
            bool multisampled = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1;
            var inputs = useEffects && effects.NeedsDepth && multisampled ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None;
            _pass.ConfigureInput(inputs);
            if (water >= 1 || glows > 0)
            {
                _copies.ConfigureInput(water >= 2 ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color : ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(_copies);
            }
            renderer.EnqueuePass(_pass);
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
        static readonly int GlowShape = Shader.PropertyToID("_AzureGlowShape");
        static readonly int GlowColor = Shader.PropertyToID("_AzureGlowColor");
        static readonly int GlowInfo = Shader.PropertyToID("_AzureGlowInfo");

        // Passes of Hidden/AzureDreams/URP/PostProcess.
        const int CompositePass = 0, BloomPrefilterPass = 1, BloomDownPass = 2, BloomUpPass = 3, AOPass = 4, AOBlurPass = 5,
            DepthReducePass = 6, AreaDownPass = 7, GatherPass = 8, FinishPass = 9;
        static readonly int DepthReduced = Shader.PropertyToID("_AzureDepthReduced");
        const int MaxBloomLevels = 6;

        PostProcessingController _effects;
        PsxLowResRender _lowRes;
        int _lowWidth, _lowHeight;
        Material _effect;
        Material _retro;
        Material _glow;
        Vector4[] _glowShapes, _glowColors;
        Vector4 _glowInfo;
        bool _depthReduced; // this frame's depth handle is the reduced one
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
            public bool bilinear, depthReduced;
            public bool hasExtra0, hasExtra1;
            public TextureHandle extra0, extra1;
            public int extra0Id, extra1Id;
        }

        class GlowData
        {
            public TextureHandle source;
            public Material material;
            public Vector4[] shapes, colors;
            public Vector4 info;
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
        public void SetupGlows(Material material, Vector4[] shapes, Vector4[] colors, int count, float aspect)
        {
            _glow = material;
            _glowShapes = shapes;
            _glowColors = colors;
            _glowInfo = new Vector4(count, aspect, 0f, 0f);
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
                // Exact 2:1 bilinear steps (each averages 2x2 texels) while at least 2:1 is left for the
                // last one, which writes the grid: a bilinear blit when it is 2:1 (1080p, 4K, 240p) and an
                // exact area average otherwise (1440p -> 480 is 3:1; a bilinear tap weighed its texels unevenly).
                int stepWidth = width, stepHeight = height;
                while (stepWidth / 4 >= lowWidth && stepHeight / 4 >= lowHeight || CloseTo(stepHeight, lowHeight * 4))
                {
                    stepWidth /= 2;
                    stepHeight /= 2;
                    var half = Target(renderGraph, desc, "AzureDreams Low Res Box", stepWidth, stepHeight, FilterMode.Bilinear);
                    Draw(renderGraph, "AzureDreams Low Res Box", color, half, null, 0, stepWidth * 2, stepHeight * 2, TextureHandle.nullHandle, true);
                    color = half;
                }
                workFilter = _lowRes.filterMode;
                var low = Target(renderGraph, desc, "AzureDreams Low Res", lowWidth, lowHeight, workFilter);
                bool plainBlit = !_effect || CloseTo(stepHeight, lowHeight * 2) || CloseTo(stepHeight, lowHeight);
                Draw(renderGraph, "AzureDreams Low Res Down", color, low, plainBlit ? null : _effect, plainBlit ? 0 : AreaDownPass,
                    stepWidth, stepHeight, TextureHandle.nullHandle, true, passParams: new Vector4(lowWidth, lowHeight, 0f, 0f));
                color = low;
                workWidth = lowWidth;
                workHeight = lowHeight;
            }

            // 2. Effects on the working image.
            bool finished = false; // the Finish pass already wrote the camera target
            _depthReduced = false;
            if (_effects)
            {
                _effects.ApplyEffectParameters(_effect);
                // One depth value per grid pixel that represents the whole cell, like its colour does.
                int cellSamples = Mathf.Clamp(Mathf.RoundToInt((float)height / workHeight), 1, 4);
                if (depth.IsValid() && cellSamples > 1 && SystemInfo.IsFormatSupported(GraphicsFormat.R32G32_SFloat, GraphicsFormatUsage.Render))
                {
                    var depthDesc = desc;
                    depthDesc.colorFormat = GraphicsFormat.R32G32_SFloat;
                    var reduced = Target(renderGraph, depthDesc, "AzureDreams Grid Depth", workWidth, workHeight, FilterMode.Point);
                    Draw(renderGraph, "AzureDreams Depth Reduce", depth, reduced, _effect, DepthReducePass, workWidth, workHeight, depth, false,
                        passParams: new Vector4(cellSamples, 0f, 0f, 0f));
                    depth = reduced;
                    _depthReduced = true;
                }
                // FXAA is redundant (and blurs) when the frame is supersampled: the box downsample
                // or the URP downscale to the screen already anti-aliases it.
                bool fxaaAllowed = !_lowRes && cameraData.renderScale <= 1.001f;
                bool bloom = _effects.bloom && _effects.bloomIntensity > 0f;
                bool ao = _effects.ambientOcclusion && _effects.aoIntensity > 0f && depth.IsValid();
                TextureHandle bloomTex = bloom ? RecordBloom(renderGraph, desc, color, workWidth, workHeight) : TextureHandle.nullHandle;
                TextureHandle aoTex = ao ? RecordAmbientOcclusion(renderGraph, desc, workWidth, workHeight, depth) : TextureHandle.nullHandle;
                // w: dither the 8-bit output against banding, unless the retro pass quantizes with its own dither.
                bool retro = _retro && _effects.RetroActive;
                var flags = new Vector4(fxaaAllowed ? 1 : 0, bloomTex.IsValid() ? 1 : 0, aoTex.IsValid() ? 1 : 0, retro ? 0 : 1);

                if (_retro && _effects.RetroActive)
                {
                    // Main effect into a point-filtered buffer at the retro resolution, then quantize.
                    _effects.RetroTargetSize(workWidth, workHeight, out int retroWidth, out int retroHeight);
                    var pixels = Target(renderGraph, desc, "AzureDreams Retro Pixels", retroWidth, retroHeight, FilterMode.Point);
                    Draw(renderGraph, "AzureDreams Effect", color, pixels, _effect, CompositePass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex, extra1: aoTex, extra1Id: AOTex);
                    _effects.ApplyRetroParameters(_retro, retroHeight);
                    var retroOut = Target(renderGraph, desc, "AzureDreams Retro", workWidth, workHeight, workFilter);
                    Draw(renderGraph, "AzureDreams Color Quantization", pixels, retroOut, _retro, 0, retroWidth, retroHeight, TextureHandle.nullHandle, false);
                    color = retroOut;
                }
                else if (bloomTex.IsValid() && _lowRes && _lowRes.filterMode == FilterMode.Point && !MobileProfile.Active)
                {
                    // The scene keeps its hard pixels; the bloom is added at the camera target's resolution, so a
                    // soft light is not cut into blocks (most visible in 240p). Phones keep the cheaper single pass.
                    var gathered = Target(renderGraph, desc, "AzureDreams Gather", workWidth, workHeight, FilterMode.Point);
                    Draw(renderGraph, "AzureDreams Gather", color, gathered, _effect, GatherPass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: aoTex, extra0Id: AOTex);
                    Draw(renderGraph, "AzureDreams Finish", gathered, cameraColor, _effect, FinishPass, workWidth, workHeight,
                        TextureHandle.nullHandle, false, passParams: new Vector4(workWidth / 2, workHeight / 2, 0f, 0f),
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex);
                    color = gathered;
                    finished = true;
                }
                else
                {
                    var effectOut = Target(renderGraph, desc, "AzureDreams Effect", workWidth, workHeight, workFilter);
                    Draw(renderGraph, "AzureDreams Effect", color, effectOut, _effect, CompositePass, workWidth, workHeight, depth, true,
                        flags: flags, extra0: bloomTex, extra0Id: BloomTex, extra1: aoTex, extra1Id: AOTex);
                    color = effectOut;
                }
            }

            // 3. Back to the camera target. The low-res image is enlarged straight into it (no
            //    extra full-resolution copy). Writing the camera target itself (instead of swapping
            //    resources.cameraColor) keeps overlay cameras in the stack (the fusion glow) working.
            if (!color.Equals(cameraColor))
            {
                bool bilinear = _lowRes && _lowRes.filterMode != FilterMode.Point;
                if (!finished) Draw(renderGraph, _lowRes ? "AzureDreams Low Res Up" : "AzureDreams Copy Back", color, cameraColor, null, 0,
                    workWidth, workHeight, TextureHandle.nullHandle, bilinear);
                // 4. Soft glows over the enlarged image, so they are not cut into the low-res pixels.
                if (_glow && resources.cameraDepthTexture.IsValid())
                    RecordGlows(renderGraph, color, cameraColor, resources.cameraDepthTexture);
            }
        }

        /// <summary>Screen-blends the glows onto the camera target. The source is only what Blitter needs bound.</summary>
        void RecordGlows(RenderGraph renderGraph, TextureHandle source, TextureHandle destination, TextureHandle depth)
        {
            using var builder = renderGraph.AddRasterRenderPass<GlowData>("AzureDreams Rare Glow", out var data, profilingSampler);
            data.source = source;
            data.material = _glow;
            data.shapes = _glowShapes;
            data.colors = _glowColors;
            data.info = _glowInfo;
            builder.UseTexture(source);
            builder.UseTexture(depth);
            builder.UseAllGlobalTextures(true);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (GlowData d, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalVectorArray(GlowShape, d.shapes);
                context.cmd.SetGlobalVectorArray(GlowColor, d.colors);
                context.cmd.SetGlobalVector(GlowInfo, d.info);
                Blitter.BlitTexture(context.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 0);
            });
        }

        /// <summary>Dual-filter bloom: prefilter to half size, downsample chain, upsample back. Returns the half-size result.</summary>
        TextureHandle RecordBloom(RenderGraph renderGraph, TextureDesc desc, TextureHandle source, int width, int height)
        {
            int levels = 0, w = width, h = height;
            while (levels < MaxBloomLevels && w / 2 >= 4 && h / 2 >= 4)
            {
                w /= 2;
                h /= 2;
                _bloomWidth[levels] = w;
                _bloomHeight[levels] = h;
                _bloomDown[levels] = Target(renderGraph, desc, "AzureDreams Bloom Down", w, h, FilterMode.Bilinear);
                if (levels == 0)
                    Draw(renderGraph, "AzureDreams Bloom Prefilter", source, _bloomDown[0], _effect, BloomPrefilterPass, width, height, TextureHandle.nullHandle, true);
                else
                    Draw(renderGraph, "AzureDreams Bloom Down", _bloomDown[levels - 1], _bloomDown[levels], _effect, BloomDownPass,
                        _bloomWidth[levels - 1], _bloomHeight[levels - 1], TextureHandle.nullHandle, true);
                levels++;
            }
            if (levels == 0) return TextureHandle.nullHandle;
            TextureHandle up = _bloomDown[levels - 1];
            for (int i = levels - 2; i >= 0; i--)
            {
                var target = Target(renderGraph, desc, "AzureDreams Bloom Up", _bloomWidth[i], _bloomHeight[i], FilterMode.Bilinear);
                Draw(renderGraph, "AzureDreams Bloom Up", up, target, _effect, BloomUpPass, _bloomWidth[i + 1], _bloomHeight[i + 1],
                    TextureHandle.nullHandle, true, extra0: _bloomDown[i], extra0Id: BloomLevel);
                up = target;
            }
            return up;
        }

        /// <summary>Crease ambient occlusion at the working resolution (halved above 720 lines), then a depth-aware blur.</summary>
        TextureHandle RecordAmbientOcclusion(RenderGraph renderGraph, TextureDesc desc, int width, int height, TextureHandle depth)
        {
            int w = width, h = height;
            if (h > 720) { w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); }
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
            builder.SetRenderAttachment(destination, 0);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
            {
                if (d.material)
                {
                    if (d.depth.IsValid()) context.cmd.SetGlobalTexture(CameraDepth, d.depth);
                    context.cmd.SetGlobalFloat(DepthReduced, d.depthReduced ? 1f : 0f);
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
