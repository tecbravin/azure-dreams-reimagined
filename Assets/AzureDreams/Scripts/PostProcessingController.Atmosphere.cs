using UnityEngine;

// Per-area atmosphere for the URP composite pass (AzureURPPostProcess.shader): depth fog and an area
// colour grade. Set every frame by TowerGameController.Atmosphere.cs; not serialized, not part of presets.
// The game's shaders do not apply Unity's built-in fog (no MixFog / multi_compile_fog), so RenderSettings
// fog never reached the screen: the fog is applied here from the camera depth texture instead.
public sealed partial class PostProcessingController
{
    /// <summary>Depth fog: colour (alpha = amount over the far background), start/end eye distance, max amount.</summary>
    public struct FogSettings
    {
        public bool enabled;
        public Color color;
        public float start, end, density, background;

        public static FogSettings Lerp(FogSettings a, FogSettings b, float t) => new()
        {
            enabled = a.enabled || b.enabled,
            color = Color.Lerp(a.color, b.color, t),
            start = Mathf.Lerp(a.start, b.start, t),
            end = Mathf.Lerp(a.end, b.end, t),
            density = Mathf.Lerp(a.enabled ? a.density : 0f, b.enabled ? b.density : 0f, t),
            background = Mathf.Lerp(a.background, b.background, t),
        };
    }

    /// <summary>Area colour grade: exposure, split-toned shadows/highlights, saturation, contrast, lamp flicker, extra vignette.</summary>
    public struct AreaGrade
    {
        public float exposure, saturation, contrast, flicker, vignette;
        public Color shadowTint, highlightTint;

        public static readonly AreaGrade Neutral = new()
        {
            exposure = 1f, saturation = 1f, contrast = 1f,
            shadowTint = Color.white, highlightTint = Color.white,
        };

        public static AreaGrade Lerp(AreaGrade a, AreaGrade b, float t) => new()
        {
            exposure = Mathf.Lerp(a.exposure, b.exposure, t),
            saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            contrast = Mathf.Lerp(a.contrast, b.contrast, t),
            flicker = Mathf.Lerp(a.flicker, b.flicker, t),
            vignette = Mathf.Lerp(a.vignette, b.vignette, t),
            shadowTint = Color.Lerp(a.shadowTint, b.shadowTint, t),
            highlightTint = Color.Lerp(a.highlightTint, b.highlightTint, t),
        };
    }

    /// <summary>
    /// Water rendering asked of the URP feature (AzureWater.hlsl): 0 none, 1 Classic (ripples + foam, needs
    /// the depth texture), 2 Reimagined (also refraction, needs the opaque texture). Set by the game.
    /// </summary>
    public static int WaterQuality;

    [System.NonSerialized] public FogSettings atmosphereFog;
    /// <summary>Story-dialogue depth of field (Reimagined): amount 0..1 and the eye distance kept sharp.</summary>
    [System.NonSerialized] public float dialogueDof, dialogueFocus = 8f, focusNear, focusFar;
    private static readonly int DialogueDofId = Shader.PropertyToID("_AzureDialogueDof");
    [System.NonSerialized] public AreaGrade areaGrade = AreaGrade.Neutral;

    private static readonly int FogParams = Shader.PropertyToID("_AzureFog");
    private static readonly int FogColor = Shader.PropertyToID("_AzureFogColor");
    private static readonly int AreaGradeParams = Shader.PropertyToID("_AzureAreaGrade");
    private static readonly int AreaShadow = Shader.PropertyToID("_AzureAreaShadow");
    private static readonly int AreaHighlight = Shader.PropertyToID("_AzureAreaHighlight");

    public bool FogActive => atmosphereFog.enabled && atmosphereFog.density > 0.001f;

    private void ApplyAtmosphereParameters(Material material)
    {
        var fog = atmosphereFog;
        material.SetVector(FogParams, new Vector4(fog.start, Mathf.Max(fog.end, fog.start + 0.01f),
            FogActive ? fog.density : 0f, FogActive ? 1f : 0f));
        material.SetColor(FogColor, new Color(fog.color.r, fog.color.g, fog.color.b, fog.background));
        // The area grade is part of "Color grading": off means a neutral image.
        var grade = colorGrading ? areaGrade : AreaGrade.Neutral;
        // The vignette is independent of the area colour transform.
        float exposure = Mathf.Max(grade.exposure, 0.01f);
        if (grade.flicker != 0f)
        {
            float t = Time.unscaledTime;
            float wave = Mathf.Sin(t * 7.3f) * 0.5f + Mathf.Sin(t * 13.1f + 1.3f) * 0.3f
                + Mathf.Sin(t * 23.7f + 0.4f) * 0.2f;
            exposure *= 1f + grade.flicker * wave;
        }
        bool neutral = exposure == 1f && grade.saturation == 1f && grade.contrast == 1f
            && grade.shadowTint.Equals(Color.white) && grade.highlightTint.Equals(Color.white);
        material.SetVector(AreaGradeParams, new Vector4(exposure, grade.saturation, grade.contrast, neutral ? 0f : (AzureDreamsReimagined.AssetMode.IsReimagined ? 2f : 1f)));
        material.SetColor(AreaShadow, new Color(grade.shadowTint.r, grade.shadowTint.g, grade.shadowTint.b, grade.vignette));
        material.SetColor(AreaHighlight, grade.highlightTint);
        material.SetVector(DialogueDofId, new Vector4(dialogueDof, dialogueFocus, focusNear, focusFar));
    }
}
