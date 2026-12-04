using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string PrologueGuyArt = "Town/Residents/Retail/gy";

        // While the Angel opening plays (and the player types a name), warm what the next prologue scenes
        // need so the first film, Koh's house and the birth/childhood/rain scenes do not stall on downloads.
        // Everything here is speculative: it runs one request at a time, only when no foreground streaming is
        // busy, and never replaces the normal on-demand path (a later Stream*/Get call just finds it cached).
        private static readonly string[] PrologueMediaTextures =
        {
            "Title/WreathResting", "Title/Newborn",
            "Title/RainCast/AuntFront", "Title/RainCast/AuntSide",
            "Title/RainCast/GrandpaFront", "Title/RainCast/GrandpaSide"
        };

        // The cast's sprites take priority over the larger room-art queue.
        private static readonly string[] PrologueCastArt =
        {
            PrologueGuyArt, "Town/Residents/Prologue/YoungNico",
            "Monsters/HD/Univern", "Monsters/HD/Univern_VariantMask",
            "Town/Residents/Retail/niko", "Town/Residents/Retail/yoda"
        };

        private static readonly string[] PrologueCastPortraitPrefixes =
        {
            "Media/Reimagined/Portraits/Dialogue/Nico_variant7_",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant5_",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant0_",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_"
        };

        private static readonly string[] PrologueStreamedPrefixes =
        {
            "Media/Reimagined/Portraits/Dialogue/Wreath", "Media/Reimagined/Portraits/Dialogue/Guy_",
            "Town/Residents/Prologue/YoungKoh",
            "Media/Reimagined/Portraits/Dialogue/Aunt_", "Media/Reimagined/Portraits/Dialogue/Grandpa_",
            "Media/Reimagined/Portraits/Dialogue/Weedy_"
        };

        private Coroutine _prologuePreload;

        private void StartProloguePreload()
        {
            if (!StreamedTextures.Async || _prologuePreload != null) return;
            _prologuePreload = StartCoroutine(PreloadPrologueAssets());
        }

        private bool ProloguePreloadCanContinue => isActiveAndEnabled && _prologue != Prologue.Off;

        private bool ProloguePreloadForegroundBusy =>
            _changingInterior || _portraitRequests.Count > 0 || _streamedTextureRequests.Count > 0 ||
            StreamedTextures.IsBusy;

        private IEnumerator WaitProloguePreloadIdle()
        {
            while (ProloguePreloadCanContinue && ProloguePreloadForegroundBusy) yield return null;
        }

        private IEnumerator PreloadPrologueAssets()
        {
            // The Angel sheet is the foreground asset of this scene: let it finish first.
            yield return WaitProloguePreloadIdle();

            if (AssetMode.IsReimagined)
            {
                // Plain PNGs used the moment the birth scene starts.
                foreach (string path in PrologueMediaTextures)
                {
                    if (!ProloguePreloadCanContinue) { _prologuePreload = null; yield break; }
                    StreamMediaTexture(path, FilterMode.Point, TextureWrapMode.Clamp);
                    yield return null;
                    yield return WaitProloguePreloadIdle();
                }

                var paths = new List<string>(PrologueCastArt);
                foreach (string prefix in PrologueCastPortraitPrefixes) StreamedTextures.CollectPaths(prefix, paths);
                StreamedTextures.CollectPaths("Town/InteriorObjects/" + HomeScenes[0] + "/", paths);
                foreach (string prefix in PrologueStreamedPrefixes) StreamedTextures.CollectPaths(prefix, paths);
                foreach (string path in paths)
                {
                    while (ProloguePreloadCanContinue &&
                           (ProloguePreloadForegroundBusy || !StreamedTextures.TryPrefetchInBackground(path)))
                        yield return null;
                    if (!ProloguePreloadCanContinue) { _prologuePreload = null; yield break; }
                    yield return null;
                }
            }

            // Films play through the browser's video element: a plain background GET warms the HTTP cache
            // (only worth doing on the web, and only while the early phases are still on screen).
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                foreach (string film in PrologueFilms)
                {
                    yield return WaitProloguePreloadIdle();
                    if (!ProloguePreloadCanContinue || !IsAngelPhase(_prologue)) break;
                    using var request = UnityWebRequest.Get(StreamedMediaUrl("Prologue/" + film));
                    request.timeout = 60;
                    request.SendWebRequest().priority = -1;
                    while (!request.isDone && ProloguePreloadCanContinue && IsAngelPhase(_prologue)) yield return null;
                    if (!request.isDone) request.Abort();
                }
            }
            _prologuePreload = null;
        }
    }
}
