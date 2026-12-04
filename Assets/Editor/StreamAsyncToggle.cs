using UnityEditor;
using UnityEngine;

// Liga/desliga o modo de streaming assincrono da web (PlayerPrefs "ad_stream_async") no Editor,
// para reproduzir o caminho do build WebGL sem precisar fazer build.
public static class StreamAsyncToggle
{
    private const string Key = "ad_stream_async";
    private const string MenuPath = "Azure Dreams/Simular streaming WebGL (ad_stream_async)";

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        bool on = PlayerPrefs.GetInt(Key, 0) != 1;
        PlayerPrefs.SetInt(Key, on ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log($"[StreamAsync] {Key} = {(on ? 1 : 0)} (vale na proxima entrada em Play)");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        UnityEditor.Menu.SetChecked(MenuPath, PlayerPrefs.GetInt(Key, 0) == 1);
        return true;
    }
}
