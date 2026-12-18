using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private PostProcessingController _postProcessPrefab;
        private PostProcessingController _cameraEffects;
        private Vector2 _graphicsScroll;

        private void InstallCameraEffects()
        {
            if (!_gameCamera) return;
            if (_gameCamera.TryGetComponent(out _cameraEffects)) return;
            if (!_postProcessPrefab) return;
            _cameraEffects = _gameCamera.gameObject.AddComponent<PostProcessingController>();
            _cameraEffects.ApplyPrefabPreset(_postProcessPrefab);
        }

        private const float GraphicsIndent = 28f;

        private void DrawGraphicsSettings(Rect viewport)
        {
            BeginHudForm(viewport, _graphicsScroll.y, _graphicsContentHeight);
            BeginFormNavigation();
            // Independent of the post-processing effects below (works without them).
            DrawInternalResolutionSetting();
            DrawTileReliefSetting();
            DrawParticlesSetting();
            DrawMobilePreferences();
            var effects = _cameraEffects;
            if (!effects)
            {
                if (HudFormRow(SettingsRowHeight, out var missing))
                    HudFormLabel(missing, T("Graphics effects are unavailable.", "Os efeitos gráficos estão indisponíveis."));
                _graphicsScroll.y = EndFormNavigation(EndHudForm(out _graphicsContentHeight), viewport.height);
                return;
            }
            if (!effects.EffectSupported && HudFormRow(SettingsRowHeight, out var unsupported))
                HudFormLabel(unsupported, T("The post-processing shader is unavailable.", "O shader de pós-processamento está indisponível."));

            effects.enablePostProcessing = GraphicsToggle(T("Post-processing", "Pós-processamento"), effects.enablePostProcessing);
            bool previouslyEnabled = GUI.enabled;
            GUI.enabled = previouslyEnabled && effects.RetroSupported;
            FormNavItem();
            if (HudFormRow(SettingsRowHeight, out var preset) && HudFormButton(preset, T("Pixel Art Preset", "Predefinição Pixel Art")))
                effects.ApplyPixelArtPreset();
            GUI.enabled = GUI.enabled && effects.enablePostProcessing;
            effects.lowResolution = GraphicsToggle(T("Low resolution (point filter)", "Baixa resolução (pixels nítidos)"), effects.lowResolution);
            if (effects.lowResolution)
                effects.pixelHeight = Mathf.RoundToInt(GraphicsSlider(T("Pixel height", "Altura em pixels"), effects.pixelHeight, 120, 480, true));
            effects.colorQuantization = GraphicsToggle(T("PS1 color quantization", "Quantização de cores PS1"), effects.colorQuantization);
            if (effects.colorQuantization)
            {
                effects.colorBits = Mathf.RoundToInt(GraphicsSlider(T("Bits per channel", "Bits por canal"), effects.colorBits, 3, 8, true));
                effects.ditherStrength = GraphicsSlider(T("Dithering", "Pontilhado"), effects.ditherStrength, 0, 1);
            }
            effects.crtScanlines = GraphicsToggle(T("CRT scanlines", "Linhas CRT"), effects.crtScanlines);
            if (effects.crtScanlines)
                effects.scanlineStrength = GraphicsSlider(T("Intensity", "Intensidade"), effects.scanlineStrength, 0, 0.6f);
            // These two don't need enablePostProcessing: they're vertex/fragment effects baked
            // into the scene's own PsxVertexLit/PsxIndexed materials, not a screen-space pass.
            GUI.enabled = previouslyEnabled && effects.RetroSupported;
            effects.psxVertexSnap = GraphicsToggle(T("PS1 vertex snapping", "Encaixe de vértices PS1"), effects.psxVertexSnap);
            if (effects.psxVertexSnap)
                effects.vertexSnapResolution = Mathf.RoundToInt(GraphicsSlider(
                    T("Snap resolution", "Resolução do encaixe"), effects.vertexSnapResolution, 60, 480, true));
            effects.psxAffineWarp = GraphicsToggle(T("PS1 affine texture warp", "Deformação de textura afim (PS1)"), effects.psxAffineWarp);
            if (effects.psxAffineWarp)
                effects.affineWarpStrength = GraphicsSlider(T("Warp strength", "Força da deformação"), effects.affineWarpStrength, 0, 1);

            GUI.enabled = previouslyEnabled && effects.enablePostProcessing;
            // FXAA only runs without supersampling (Native internal resolution): the 240p/480p modes
            // already average 4x4-8x8 samples per pixel. SMAA was an alias of FXAA and MSAA was forced
            // off by the URP pass, so both toggles were removed (the fields stay for saved presets).
            bool supersampled = _gameCamera && _gameCamera.TryGetComponent<Rendering.PsxLowResRender>(out var lowRes) &&
                lowRes.isActiveAndEnabled && !lowRes.nativeResolution;
            bool fxaaEnabled = GUI.enabled;
            GUI.enabled = fxaaEnabled && !supersampled;
            effects.fxaa = GraphicsToggle(supersampled ? T("FXAA (Native resolution only)", "FXAA (só na resolução Nativa)") : "FXAA", effects.fxaa);
            GUI.enabled = fxaaEnabled;
            effects.smaa = false;
            effects.bloom = GraphicsToggle(T("Bloom", "Brilho"), effects.bloom);
            if (effects.bloom)
            {
                effects.bloomIntensity = GraphicsSlider(T("Intensity", "Intensidade"), effects.bloomIntensity, 0, 10);
                effects.bloomThreshold = GraphicsSlider(T("Threshold", "Limiar"), effects.bloomThreshold, 0, 1);
            }
            effects.colorGrading = GraphicsToggle(T("Color grading", "Correção de cor"), effects.colorGrading);
            if (effects.colorGrading)
            {
                effects.temperature = GraphicsSlider(T("Temperature", "Temperatura"), effects.temperature, -100, 100);
                effects.tint = GraphicsSlider(T("Tint", "Matiz"), effects.tint, -100, 100);
                effects.saturation = GraphicsSlider(T("Saturation", "Saturação"), effects.saturation, 0, 2);
                effects.contrast = GraphicsSlider(T("Contrast", "Contraste"), effects.contrast, 0, 2);
            }
            effects.vignette = GraphicsEffect(T("Vignette", "Vinheta"), effects.vignette, ref effects.vignetteIntensity);
            effects.ambientOcclusion = GraphicsEffect(T("Ambient occlusion", "Oclusão de ambiente"),
                effects.ambientOcclusion, ref effects.aoIntensity);
            effects.depthOfField = GraphicsToggle(T("Depth of field", "Profundidade de campo"), effects.depthOfField);
            if (effects.depthOfField)
                effects.focalDistance = GraphicsSlider(T("Focal distance", "Distância focal"), effects.focalDistance, 0.1f, 100);
            effects.chromaticAberration = GraphicsEffect(T("Chromatic aberration", "Aberração cromática"),
                effects.chromaticAberration, ref effects.chromaticIntensity);
            effects.filmGrain = GraphicsEffect(T("Film grain", "Granulação"), effects.filmGrain, ref effects.grainIntensity);
            GUI.enabled = previouslyEnabled;
            effects.msaa = false;
            FormNavItem();
            if (HudFormRow(SettingsRowHeight, out var reset) && HudFormButton(reset, T("Reset to preset", "Restaurar padrão")))
                effects.ApplyPrefabPreset(_postProcessPrefab);
            _graphicsScroll.y = EndFormNavigation(EndHudForm(out _graphicsContentHeight), viewport.height);
            effects.ApplyPsxVertexGlobals();
        }

        private bool GraphicsToggle(string label, bool value)
        {
            FormNavItem();
            if (!HudFormRow(SettingsRowHeight, out var row)) return value;
            HudFormTooltip(row, GraphicsOptionDescription(label));
            return HudFormToggle(row, label, value);
        }

        private bool GraphicsEffect(string label, bool enabled, ref float intensity)
        {
            enabled = GraphicsToggle(label, enabled);
            if (enabled) intensity = GraphicsSlider(T("Intensity", "Intensidade"), intensity, 0, 1);
            return enabled;
        }

        /// <summary>Indented slider row (it belongs to the toggle above it).</summary>
        private float GraphicsSlider(string label, float value, float min, float max, bool integer = false)
        {
            FormNavItem();
            if (!HudFormRow(SettingsRowHeight, out var row, GraphicsIndent)) return value;
            HudFormTooltip(row, GraphicsOptionDescription(label));
            return HudFormSlider(row, label, value, min, max,
                integer ? Mathf.RoundToInt(value).ToString() : value.ToString("0.00"), 170f);
        }
    }
}
