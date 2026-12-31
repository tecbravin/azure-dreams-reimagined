using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool _waitingForWebPack;
        private bool _webPackFailed;
        [SerializeField, HideInInspector] private string[] _webDeferredFieldKeys;
        [SerializeField, HideInInspector] private Texture2D[] _webExteriorNatives; // see BuildingExteriorArtCatalog.PlayerCopies
        [SerializeField, HideInInspector] private string[] _webExteriorResources;

        private void BindWebPackSceneAssets()
        {
            if (_webDeferredFieldKeys == null) return;
            foreach (string entry in _webDeferredFieldKeys)
            {
                int split = entry.IndexOf('\t');
                var field = typeof(TowerGameController).GetField(entry.Substring(0, split),
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                var asset = field == null ? null : WebDeferredResources.Load(entry.Substring(split + 1), field.FieldType);
                if (asset) field.SetValue(this, asset);
                else Debug.LogWarning($"Web resource binding failed for '{entry}'.");
            }
            _webDeferredFieldKeys = null;
        }

        private void WithWebPack(string pack, Action whenReady)
        {
            if (WebDeferredResources.Ready(pack))
            {
                if (pack == WebDeferredResources.Shared) BindWebPackSceneAssets();
                whenReady();
                return;
            }
            if (!_waitingForWebPack) StartCoroutine(RunWithWebPack(pack, whenReady));
        }

        private IEnumerator RunWithWebPack(string pack, Action whenReady)
        {
            _waitingForWebPack = true;
            _webPackFailed = false;
            yield return WebDeferredResources.LoadPack(pack);
            _waitingForWebPack = false;
            if (WebDeferredResources.Ready(pack))
            {
                if (pack == WebDeferredResources.Shared) BindWebPackSceneAssets();
                whenReady();
            }
            else
            {
                _webPackFailed = true;
                if (!_player && _titlePage == TitlePage.Closed) ShowTitle(skipOpening: true);
            }
        }

        private void DrawWebPackStatus()
        {
            // Drawn before the HUD scale is set: use the same virtual layout as every other window.
            var previous = GUI.matrix;
            float scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 640f, Screen.height / 480f));
            GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            string text = _waitingForWebPack
                ? T("Loading game resources…", "Carregando recursos do jogo…")
                : T("Download failed. Try again.", "O download falhou. Tente novamente.");
            var style = _messageStyle ?? GUI.skin.label;
            var size = CachedTextSize(InventoryFitStyle(style, Mathf.Max(MinTextSize, style.fontSize), false), text);
            float screenWidth = Screen.width / scale, screenHeight = Screen.height / scale;
            var box = new Rect((screenWidth - size.x - 32f) * .5f, screenHeight * .84f, size.x + 32f, size.y + 22f);
            DrawHudPanel(box);
            if (Event.current.type == EventType.Repaint)
            {
                if (_waitingForWebPack)
                {
                    float trackX = box.x + 12f, trackW = Mathf.Max(20f, box.width - 24f), barY = box.yMax - 6f;
                    DrawHudFill(new Rect(trackX, barY, trackW, 3f), HudTrack);
                    float segW = trackW * 0.30f;
                    float travel = trackW - segW;
                    float t = Mathf.PingPong(Time.unscaledTime * 1.15f, 1f);
                    DrawHudFill(new Rect(trackX + travel * Mathf.SmoothStep(0f, 1f, t), barY, segW, 3f), HudGoldBright);
                }
                else if (_webPackFailed)
                    DrawHudBorder(box, new Color(0.92f, 0.34f, 0.30f, 0.90f), 2f);
            }
            DrawInventoryFittedText(new Rect(box.x + 16f, box.y + 8f, size.x + 2f, size.y), text, style);
            GUI.matrix = previous;
        }
    }
}
