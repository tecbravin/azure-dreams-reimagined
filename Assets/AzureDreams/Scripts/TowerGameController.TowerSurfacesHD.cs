using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<string> _staleRetailSurfaces = new();

        /// <summary>
        /// One HD tile sheet takes 17 MB and each group of floors has its own, so a climb used to keep up to 26 of them
        /// for the rest of the session. Only the set of the floor being built stays; null (leaving the tower) keeps none.
        /// </summary>
        private void ReleaseRetailSurfaceTextures(string keepSet)
        {
            foreach (var entry in _retailTileMaterials)
            {
                string key = entry.Key;
                if (keepSet != null && (key == keepSet || key == keepSet + "#t" ||
                    key.StartsWith("water_" + keepSet + "_", System.StringComparison.Ordinal))) continue;
                if (key.StartsWith("water_tiles_", System.StringComparison.Ordinal) ||
                    key.StartsWith("tiles_", System.StringComparison.Ordinal)) _staleRetailSurfaces.Add(key);
            }
            foreach (string key in _staleRetailSurfaces)
            {
                _retailTileMaterials.Remove(key, out var material);
                if (!material) continue;
                _retailWaterMaterials.Remove(material);
                var texture = material.mainTexture;
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
                bool shared = false; // opaque/translucent pairs, and water sheets several sets have in common
                foreach (var other in _retailTileMaterials.Values) shared |= other && other.HasProperty("_MainTex") && other.mainTexture == texture;
                if (texture && !shared) WebDeferredResources.Unload(texture);
            }
            _staleRetailSurfaces.Clear();
        }

        // Keep existing mesh/material references alive when changing the art style.
        // Water retains its native scrolling UVs while adopting the selected texture.
        private void RefreshRetailSurfaceStyle()
        {
            var replaced = new HashSet<Texture>();
            foreach (var entry in _retailTileMaterials)
            {
                if (!entry.Value) continue;
                bool water = entry.Key.StartsWith("water_tiles_", System.StringComparison.Ordinal);
                if (!water && !entry.Key.StartsWith("tiles_", System.StringComparison.Ordinal)) continue;
                int suffix = entry.Key.IndexOf('#');
                string set = suffix < 0 ? entry.Key : entry.Key.Substring(0, suffix);
                var texture = AssetMode.Load<Texture2D>("Tower/Retail/" + set);
                if (!texture) continue;
                texture.filterMode = (water ? texture.width > 32 : IsHdTileSheet(texture)) ? FilterMode.Bilinear : FilterMode.Point;
                texture.wrapMode = water ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (entry.Value.mainTexture && entry.Value.mainTexture != texture) replaced.Add(entry.Value.mainTexture);
                entry.Value.mainTexture = texture;
                if (entry.Value.HasProperty("_SmoothSheet")) entry.Value.SetFloat("_SmoothSheet", texture.filterMode == FilterMode.Bilinear ? 1f : 0f);
            }
            foreach (var entry in _retailTileMaterials.Values)
                if (entry && entry.HasProperty("_MainTex") && entry.mainTexture) replaced.Remove(entry.mainTexture);
            foreach (var texture in replaced) WebDeferredResources.Unload(texture);
        }
    }
}
