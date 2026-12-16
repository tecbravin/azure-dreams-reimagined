using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // TowerEncounterTable's 1F pool and the early-floor hammer rule in
        // fresh-enemy setup. The unarmed bank also covers a Troll that loses its weapon.
        private static readonly string[] FirstFloorMonsterArt =
        {
            // Kewne appears at the entrance. Variant 0 is used at the gate, variant 6 in the tutorial.
            "Monsters/HD/Kewne",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant0_frame0",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant0_frame1",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant0_frame2",
            "Town/Residents/Retail/niko", "Town/Residents/Retail/yoda",
            "Monsters/HD/Pulunpa", "Monsters/HD/TrollHammer", "Monsters/HD/Noise",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant6_frame0",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant6_frame1",
            "Media/Reimagined/Portraits/Dialogue/Kewne_variant6_frame2",
            "Monsters/HD/Pulunpa_VariantMask", "Monsters/HD/TrollHammer_VariantMask",
            "Monsters/HD/Noise_VariantMask", "Monsters/HD/TrollUnarmed",
            "Monsters/HD/TrollUnarmed_VariantMask"
        };

        // Every fixed 1F layout selected by TowerFloorManager shares the same geometry and tiles.
        private static readonly string[] FirstFloorLayoutAssets =
        {
            "Tower/Retail/geometry_2b", "Tower/Retail/tiles_t2",
            "Tower/Retail/layout_03", "Tower/Retail/layout_06",
            "Tower/Retail/layout_07", "Tower/Retail/layout_08"
        };

        private List<Object> _firstFloorPreloadedAssets;
        private Coroutine _townArtPreload;
        private string[] _townInteriorPaths;
        private int _nextTownInteriorPath;
        private bool _priorityArtWarmed;
        private bool _townPreloadDuringPrologue;
        private bool _groundItemPreloadStarted;

        private void StartTownPreloadAfterPrologueCast()
        {
            _townPreloadDuringPrologue = true;
            if (_townArtPreload == null)
                _townArtPreload = StartCoroutine(PrefetchTownAfterWake());
        }

        private void StartFirstFloorPreload()
        {
            if (!StreamedTextures.Async || !FirstFloorPreloadCanContinue) return;
            if (_firstFloorPreloadedAssets == null)
            {
                _firstFloorPreloadedAssets = new List<Object>();
                StartCoroutine(PreloadFirstFloorEmbeddedAssets());
            }
            if (_townArtPreload == null)
                _townArtPreload = StartCoroutine(PrefetchTownAfterWake());
        }

        private IEnumerator PrefetchTownAfterWake()
        {
            yield return null;
            while (!_priorityArtWarmed && FirstFloorPreloadCanContinue)
            {
                bool startedInHd = AssetMode.IsReimagined;
                yield return PrefetchFirstFloorDownloads();
                if (!AssetMode.IsReimagined) break;
                _priorityArtWarmed = startedInHd && FirstFloorPreloadCanContinue;
            }
            if (!_groundItemPreloadStarted && FirstFloorPreloadCanContinue)
            {
                _groundItemPreloadStarted = true;
                StartCoroutine(PrefetchGroundItemIcons());
            }
            while (FirstFloorPreloadCanContinue)
            {
                RefreshNearbyInteriorPreload();
                if (AssetMode.IsReimagined && _townInteriorPaths != null && _nextTownInteriorPath < _townInteriorPaths.Length &&
                    !FirstFloorForegroundBusy && StreamedTextures.TryPrefetchNearbyInBackground(_townInteriorPaths[_nextTownInteriorPath]))
                    _nextTownInteriorPath++;
                yield return null;
            }
            _townArtPreload = null;
        }

        private bool FirstFloorPreloadCanContinue => isActiveAndEnabled &&
            (_area == Area.Town || _townPreloadDuringPrologue && ProloguePreloadCanContinue);

        private bool FirstFloorForegroundBusy =>
            (_changingInterior && !_wakingInBed) || _portraitRequests.Count > 0 || _streamedTextureRequests.Count > 0 ||
            _groundItemIconLoader != null || WalkingDuringSlowFrame;

        private bool WalkingDuringSlowFrame => _move != null && _move.ReadValue<Vector2>().sqrMagnitude > .01f &&
            StreamedTextures.IsSlowStreamingFrame(Time.unscaledDeltaTime, Application.targetFrameRate);

        private bool NearbyRoomNeedsPreload => _townInteriorPaths != null && _nextTownInteriorPath < _townInteriorPaths.Length;

        private IEnumerator PrefetchFirstFloorDownloads()
        {
            foreach (string path in FirstFloorMonsterArt)
            {
                while (FirstFloorPreloadCanContinue && AssetMode.IsReimagined &&
                       (FirstFloorForegroundBusy || !StreamedTextures.TryPrefetchInBackground(path)))
                    yield return null;
                if (!FirstFloorPreloadCanContinue) yield break;
                if (!AssetMode.IsReimagined) break;
                yield return null;
            }

            // The elevator PNG uses its existing request and texture cache outside HdArt.
            while (FirstFloorPreloadCanContinue && (FirstFloorForegroundBusy || StreamedTextures.IsBusy))
                yield return null;
            if (!FirstFloorPreloadCanContinue) yield break;
            if (RequestStreamedElevatorSheet(background: true) is { } elevator) yield return elevator;
        }

        private IEnumerator PreloadFirstFloorEmbeddedAssets()
        {
            while (FirstFloorPreloadCanContinue && (FirstFloorForegroundBusy || StreamedTextures.IsBusy ||
                _move != null && _move.ReadValue<Vector2>().sqrMagnitude > .01f)) yield return null;
            if (!FirstFloorPreloadCanContinue) yield break;
            yield return WebDeferredResources.LoadPack(WebDeferredResources.Tower, background: true);
            if (!WebDeferredResources.Ready(WebDeferredResources.Tower)) yield break;
            foreach (string path in FirstFloorLayoutAssets)
            {
                if (!FirstFloorPreloadCanContinue) yield break;
                yield return PreloadFirstFloorEmbeddedAsset<TextAsset>(path);
            }
            yield return PreloadFirstFloorEmbeddedAsset<Texture2D>("Tower/Retail/tiles_t2", hasOverlay: true);
            yield return PreloadFirstFloorEmbeddedAsset<Texture2D>("Tower/Retail/water_tiles_t2_73c0", hasOverlay: true);
            yield return PreloadFirstFloorEmbeddedAsset<TextAsset>("Tower/GroundItemMap");
            yield return PreloadFirstFloorEmbeddedAsset<Texture2D>("Tower/GroundItemIcons");
            if (AssetMode.IsReimagined)
                yield return PreloadFirstFloorEmbeddedAsset<TextAsset>("Monsters/HD/Kewne", hasOverlay: true);
            if (AssetMode.IsClassic)
                yield return PreloadFirstFloorEmbeddedAsset<Texture2D>("Tower/Retail/backdrop_02");
        }

        private IEnumerator PreloadFirstFloorEmbeddedAsset<T>(string path, bool hasOverlay = false) where T : Object
        {
            while (FirstFloorPreloadCanContinue && (FirstFloorForegroundBusy ||
                _move != null && _move.ReadValue<Vector2>().sqrMagnitude > .01f)) yield return null;
            if (!FirstFloorPreloadCanContinue) yield break;
            var request = AssetMode.PreloadEmbedded<T>(path, hasOverlay);
            yield return request;
            var asset = request is AssetBundleRequest bundle ? bundle.asset : ((ResourceRequest)request).asset;
            if (FirstFloorPreloadCanContinue && asset) _firstFloorPreloadedAssets.Add(asset);
        }
    }
}
