using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Deep Forest biome for the second tower (geometry_29 / tiles_deep_forest, inspired by floor 20 / tiles_v21).
    /// Populated with clusters of cuttable plant beds (kinds 99..103) and pools using the tower's animated water surface
    /// (water_tiles_t2_73c0 + RetailTowerTranslucent with _IsWater = 1 and white vertex colours).
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const string DeepForestTextureSet = "tiles_deep_forest";

        private bool InDeepForestFloor => _towerFloorLayout?.Retail?.TextureSet == DeepForestTextureSet;

        private bool IsDeepForestWaterTile(Vector2Int cell)
        {
            var retail = _towerFloorLayout?.Retail;
            return retail != null && retail.TextureSet == DeepForestTextureSet && retail.ForestWaterCells.Contains(cell);
        }

        private void BuildDeepForestWaterVisuals(RetailTowerFloor retail, (ushort Page, ushort Clut)[] combos)
        {
            if (retail.TextureSet != DeepForestTextureSet || retail.ForestWaterCells.Count == 0) return;
            // First-floor geometry_2b, tiles 106/107: bed Z=0, water Z=-16, page 0x99,
            // CLUT 0x73c0, U=96..127 and V=0..31. Keep the forest stone under the water.
            const int clut = 0x73c0;
            if (!_retailWater.TryGetValue(clut, out var pool)) _retailWater[clut] = pool = new RetailMeshBuffer();
            foreach (var cell in retail.ForestWaterCells) AppendDeepForestPool(retail, combos, cell, pool, null);
        }

        /// <summary>A pool cell: its surface and falls go to the water buffer, its stone banks to the solid floor (either may be null).</summary>
        private void AppendDeepForestPool(RetailTowerFloor retail, (ushort Page, ushort Clut)[] combos, Vector2Int cell,
            RetailMeshBuffer pool, RetailMeshBuffer solid)
        {
            const float depth = 16 * RetailUnit;
            var p = _retailPoints;
            var uv = _retailUvs;
            // geometry_29 tile 38 has a stone side immediately after the floor.
            var faces = RetailFacesOf(retail.Geometry, retail.TextureSet, 38, combos);
            if (faces.Length == 0) return;
            var bank = faces.Length > 1 ? faces[1] : faces[0];
            var surface = new Color32(240, 240, 240, 255);
            float bed = retail.Value[retail.Index(cell.x, cell.y)] * RetailUnit;
            float y = bed + depth;
            var center = new Vector3(cell.x, y, cell.y);
            p[0] = center + new Vector3(.5f, 0, -.5f);
            p[1] = center + new Vector3(.5f, 0, .5f);
            p[2] = center + new Vector3(-.5f, 0, -.5f);
            p[3] = center + new Vector3(-.5f, 0, .5f);
            uv[0] = new Vector2(31.5f, -.5f) / 32f;
            uv[1] = new Vector2(31.5f, -31.5f) / 32f;
            uv[2] = new Vector2(.5f, -.5f) / 32f;
            uv[3] = new Vector2(.5f, -31.5f) / 32f;
            if (pool != null) AppendRetailQuad(pool, p, uv, surface, Vector3.up);

            foreach (var step in CutPlantCardinalOffsets)
            {
                var next = cell + step;
                int index = retail.Index(next.x, next.y);
                bool wet = retail.ForestWaterCells.Contains(next);
                float level = (retail.IsPlantBed(index) ? retail.PlantBaseValue(index) :
                    retail.GroundHeight(next.x, next.y)) * RetailUnit + (wet ? depth : 0f);
                if (wet && level >= y) continue;
                bool falls = level < y;
                if ((falls ? pool : solid) == null) continue;
                var normal = new Vector3(step.x, 0, step.y);
                var side = new Vector3(-step.y, 0, step.x) * .5f;
                // Slightly inset the bank to avoid coinciding with an existing vertical face.
                var edge = center + normal * (falls ? .502f : .498f);
                edge.y = falls ? y : level;
                p[0] = edge - side;
                p[1] = edge + side;
                p[2] = p[0]; p[2].y = falls ? level : bed;
                p[3] = p[1]; p[3].y = p[2].y;
                if (falls)
                {
                    uv[0] = Vector2.zero; uv[1] = Vector2.right;
                    uv[2] = Vector2.down * (y - level); uv[3] = uv[2] + Vector2.right;
                    AppendRetailQuad(pool, p, uv, surface, normal);
                }
                else
                {
                    uv[0] = bank.Uv0; uv[1] = bank.Uv1; uv[2] = bank.Uv2; uv[3] = bank.Uv3;
                    AppendRetailQuad(solid, p, uv, new Color32(145, 165, 160, 255), -normal, bank.Rect);
                }
            }
        }
    }
}
