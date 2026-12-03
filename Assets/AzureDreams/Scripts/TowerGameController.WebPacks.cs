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
            const float width = 470;
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.84f, width, 52);
            GUI.Box(rect, _waitingForWebPack
                ? T("Loading game resources…", "Carregando recursos do jogo…")
                : T("Download failed. Try again.", "O download falhou. Tente novamente."));
        }
    }
}
