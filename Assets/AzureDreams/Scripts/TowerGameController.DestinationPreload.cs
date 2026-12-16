using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<Object> _destinationEmbeddedHold = new();
        private double _towerDestinationRevealDeadline;

        // Fixed assets used by every first-floor layout. No layout selection/RNG
        // is performed here; no other room or later floor is warmed.
        private IEnumerator PrepareTowerDestinationAssets()
        {
            _destinationEmbeddedHold.Clear();
            if (!isActiveAndEnabled || !_townDoorOpening) yield break;
            _towerDestinationRevealDeadline = Time.realtimeSinceStartupAsDouble + StreamedRevealGraceSeconds;
            var requests = new[]
            {
                AssetMode.PreloadEmbedded<TextAsset>("Tower/Retail/geometry_2b"),
                AssetMode.PreloadEmbedded<TextAsset>("Tower/Retail/tiles_t2"),
                AssetMode.PreloadEmbedded<Texture2D>("Tower/Retail/tiles_t2", hasOverlay: true),
                AssetMode.PreloadEmbedded<Texture2D>("Tower/Retail/water_tiles_t2_73c0", hasOverlay: true),
                AssetMode.PreloadEmbedded<TextAsset>("Tower/GroundItemMap"),
                AssetMode.PreloadEmbedded<Texture2D>("Tower/GroundItemIcons")
            };
            foreach (var request in requests) if (request != null) request.priority = 0;
            // Reserve part of the existing two-second grace for streamed art.
            double until = Time.realtimeSinceStartupAsDouble + .75d;
            bool pending;
            do
            {
                pending = false;
                foreach (var request in requests) pending |= request != null && !request.isDone;
                if (!pending || !_townDoorOpening || !isActiveAndEnabled ||
                    Time.realtimeSinceStartupAsDouble >= until) break;
                yield return null;
            } while (true);
            foreach (var request in requests)
            {
                if (request == null || !request.isDone) continue;
                var asset = request is AssetBundleRequest bundle ? bundle.asset : ((ResourceRequest)request).asset;
                if (asset) _destinationEmbeddedHold.Add(asset);
            }
        }
        private double TakeTowerDestinationDeadline()
        {
            double deadline = _towerDestinationRevealDeadline;
            _towerDestinationRevealDeadline = 0d;
            return deadline > 0d ? deadline : Time.realtimeSinceStartupAsDouble + StreamedRevealGraceSeconds;
        }
        private void ClearDestinationPreload()
        {
            _destinationEmbeddedHold.Clear(); _towerDestinationRevealDeadline = 0d;
        }
    }
}
