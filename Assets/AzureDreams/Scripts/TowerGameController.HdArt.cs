using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private float _streamBusySince = -1f;

        private bool StreamLoadingActive =>
            StreamedTextures.IsBusy || _portraitRequests.Count > 0 || _streamedTextureRequests.Count > 0;

        /// <summary>
        /// The dialogue-skip icon, top right, pulsing between full and 20% opacity while anything is
        /// still downloading; it disappears when everything has loaded.
        /// </summary>
        private void DrawStreamLoadingIcon(float width)
        {
            if (!StreamLoadingActive) { _streamBusySince = -1f; return; }
            if (_streamBusySince < 0f) _streamBusySince = Time.unscaledTime;
            if (Time.unscaledTime - _streamBusySince < 0.3f) return; // brief loads do not flash an icon
            if (KewneMeetingSpeaking || _kewneSkipTransition || _prologue is not (Prologue.Off or Prologue.Transition)) return;
            if (!_kewneSkipIcon)
                _kewneSkipIcon = StreamMediaTexture(EntranceResources + "KewneDialogueSkip", FilterMode.Bilinear, TextureWrapMode.Clamp);
            if (!_kewneSkipIcon) return;
            float phase = Time.unscaledTime / 1.6f * Mathf.PI * 2f;
            float opacity = Mathf.Lerp(1f, 0.2f, 0.5f - 0.5f * Mathf.Cos(phase));
            const float iconSize = 48f;
            var rect = new Rect(width - 36f - iconSize * 0.5f, 43f - iconSize * 0.5f, iconSize, iconSize);
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, previous.a * opacity);
            GUI.DrawTexture(rect, _kewneSkipIcon, ScaleMode.ScaleToFit);
            GUI.color = previous;
        }
    }
}
