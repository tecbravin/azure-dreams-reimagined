using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string PrologueGuyArt = "Town/Residents/Retail/gy";

        // From the New Game selection, warm what the next prologue scenes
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

        private static readonly string[] PrologueFirstCastArt =
        {
            PrologueGuyArt, "Town/Residents/Retail/gy_kneel", "Town/Residents/Retail/rees",
            "Town/Residents/Prologue/YoungNico", "Town/Residents/Prologue/YoungKoh"
        };

        private static readonly string[] PrologueFirstPortraitPrefixes =
        {
            "Media/Reimagined/Portraits/Dialogue/Guy_",
            "Media/Reimagined/Portraits/Dialogue/Wreath",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant7_"
        };

        private static readonly string[] PrologueNextCastArt =
        {
            "Town/Residents/Retail/yoda", "Town/Residents/Retail/wedy",
            "Monsters/HD/Univern", "Monsters/HD/Univern_VariantMask"
        };

        private Coroutine _prologuePreload;

        private void StartProloguePreload()
        {
            if (!StreamedTextures.Async || _prologuePreload != null) return;
            _prologuePreload = StartCoroutine(PreloadPrologueAssets());
        }

        private bool ProloguePreloadCanContinue => isActiveAndEnabled &&
            (_prologue != Prologue.Off || _titlePage is TitlePage.Main or TitlePage.NewGame or TitlePage.Seed);

        private bool ProloguePreloadForegroundBusy =>
            _changingInterior || _portraitRequests.Count > 0 || _streamedTextureRequests.Count > 0 ||
            StreamedTextures.IsBusy;

        private IEnumerator WaitProloguePreloadIdle()
        {
            while (ProloguePreloadCanContinue && ProloguePreloadForegroundBusy) yield return null;
        }

        private IEnumerator LoadPrologueCastGroup(List<string> paths, bool birthTextures)
        {
            // A failed optional download must not prevent the next cast group from starting.
            double deadline = Time.realtimeSinceStartupAsDouble + 15d;
            bool ready;
            do
            {
                ready = true;
                if (birthTextures)
                {
                    ready &= StreamMediaTexture("Title/WreathResting", FilterMode.Point, TextureWrapMode.Clamp);
                    ready &= StreamMediaTexture("Title/Newborn", FilterMode.Point, TextureWrapMode.Clamp);
                }
                if (AssetMode.IsReimagined)
                    foreach (string path in paths)
                        if (StreamedTextures.Handles(path) && !StreamedTextures.HasTerminalFailure(path))
                            ready &= path.StartsWith("Media/", System.StringComparison.Ordinal)
                            ? LeasedPortrait(path) : StreamedTextures.Get(path);
                if (!ready) yield return null;
            } while (!ready && ProloguePreloadCanContinue && Time.realtimeSinceStartupAsDouble < deadline);
        }

        private IEnumerator PreloadPrologueAssets()
        {
            // Start the birth/childhood cast immediately, including before the Shared pack finishes.
            var first = new List<string>(PrologueFirstCastArt);
            if (AssetMode.IsReimagined)
                foreach (string prefix in PrologueFirstPortraitPrefixes) StreamedTextures.CollectPaths(prefix, first);
            var blanket = AssetMode.PreloadEmbedded<Sprite>("Town/Prologue/BirthBlanket", hasOverlay: true);
            yield return LoadPrologueCastGroup(first, birthTextures: true);
            while (ProloguePreloadCanContinue && !blanket.isDone) yield return null;
            if (!ProloguePreloadCanContinue) { _prologuePreload = null; yield break; }

            var next = new List<string>(PrologueNextCastArt);
            if (AssetMode.IsReimagined)
            {
                StreamedTextures.CollectPaths("Media/Reimagined/Portraits/Dialogue/Jorda_", next);
                StreamedTextures.CollectPaths("Media/Reimagined/Portraits/Dialogue/Weedy_", next);
            }
            yield return LoadPrologueCastGroup(next, birthTextures: false);
            if (!ProloguePreloadCanContinue) { _prologuePreload = null; yield break; }
            StartTownPreloadAfterPrologueCast();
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
                           (_changingInterior || _portraitRequests.Count > 0 || _streamedTextureRequests.Count > 0 ||
                            !StreamedTextures.TryPrefetchInBackground(path)))
                        yield return null;
                    if (!ProloguePreloadCanContinue) { _prologuePreload = null; yield break; }
                    yield return null;
                }
            }

            // Only the next film is a candidate for warming the browser HTTP cache.
            // Later films are fetched by the player when their scenes begin.
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                yield return WaitProloguePreloadIdle();
                if (ProloguePreloadCanContinue && IsAngelPhase(_prologue))
                {
                    using var request = UnityWebRequest.Get(StreamedMediaUrl("Prologue/" + PrologueFilms[0]));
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
