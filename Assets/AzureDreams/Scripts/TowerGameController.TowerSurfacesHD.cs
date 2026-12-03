using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Keep existing mesh/material references alive when changing the art style.
        // Water retains its native scrolling UVs while adopting the selected texture.
        private void RefreshRetailSurfaceStyle()
        {
            foreach (var entry in _retailTileMaterials)
            {
                if (!entry.Value) continue;
                bool water = entry.Key.StartsWith("water_tiles_", System.StringComparison.Ordinal);
                if (!water && !entry.Key.StartsWith("tiles_", System.StringComparison.Ordinal)) continue;
                int suffix = entry.Key.IndexOf('#');
                string set = suffix < 0 ? entry.Key : entry.Key.Substring(0, suffix);
                var texture = AssetMode.Load<Texture2D>("Tower/Retail/" + set);
                if (!texture) continue;
                texture.filterMode = texture.width > (water ? 32 : 1024) ? FilterMode.Bilinear : FilterMode.Point;
                texture.wrapMode = water ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                entry.Value.mainTexture = texture;
            }
        }
    }
}
