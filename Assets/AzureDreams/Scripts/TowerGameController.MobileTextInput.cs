using System.Runtime.InteropServices;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Name fields (Koh, Kewne, familiar nicknames). In a phone browser an IMGUI TextField never opens
    /// the on-screen keyboard, so the field is drawn as a tappable box and a tap opens the browser's
    /// own text prompt (MobileTextInput.jslib). Everywhere else it is the normal text field.
    /// </summary>
    public sealed partial class TowerGameController
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string Azure_PromptText(string title, string current, int maxLength);
        private static bool BrowserTextPrompt => MobileProfile.Active;
#else
        private static bool BrowserTextPrompt => false;
#endif

        private static readonly GUIContent MobileTextContent = new();

        private string NameField(Rect rect, string value, int maxLength, GUIStyle style, string title)
        {
            if (!BrowserTextPrompt && !NameKeyboardOpen)
                return style != null ? GUI.TextField(rect, value, maxLength, style) : GUI.TextField(rect, value, maxLength);
            style ??= GUI.skin.textField;
            if (Event.current.type == EventType.Repaint)
            {
                // A blinking caret marks it as editable.
                bool caret = Mathf.Repeat(Time.unscaledTime, 1f) < .5f;
                MobileTextContent.text = (value ?? string.Empty) + (caret ? "|" : " ");
                style.Draw(rect, MobileTextContent, false, false, false, false);
            }
            if (NameKeyboardOpen) return value; // the gamepad letters edit it (NameKeyboard.cs)
            if (PointerButton(rect, GUIContent.none, GUIStyle.none))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                value = Azure_PromptText(title, value ?? string.Empty, maxLength);
#endif
            }
            return value;
        }
    }
}
