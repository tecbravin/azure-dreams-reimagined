using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Web release settings requested for the Reimagined build: Brotli, High managed stripping, IL2CPP Optimize Size.
/// Runs once per machine when the Editor loads (marker in EditorPrefs); re-run any time from Tools > Apply Web Release Settings.
/// Quality (WebGL default = Low, vSync 0) and the Web build profile's compression are stored in ProjectSettings/Assets files.
/// Not applied here on purpose: exception support (the game relies on try/catch), wasm code optimization, mesh stripping.
/// </summary>
public static class WebOptimizer
{
    const string AppliedKey = "AzureDreams.WebOptimizer.v1";

    [InitializeOnLoadMethod]
    static void ApplyOnce()
    {
        if (EditorPrefs.GetBool(AppliedKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            Optimize();
            EditorPrefs.SetBool(AppliedKey, true);
        };
    }

    [MenuItem("Tools/Apply Web Release Settings")]
    public static void Optimize()
    {
        var target = NamedBuildTarget.WebGL;
        PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        AssetDatabase.SaveAssets();
        Debug.Log("Web release settings applied and saved:\n"
            + $"  il2cppCodeGeneration = {PlayerSettings.GetIl2CppCodeGeneration(target)}\n"
            + $"  managedStrippingLevel = {PlayerSettings.GetManagedStrippingLevel(target)}\n"
            + $"  compressionFormat = {PlayerSettings.WebGL.compressionFormat}\n"
            + $"  decompressionFallback = {PlayerSettings.WebGL.decompressionFallback}");
    }
}
