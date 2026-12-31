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
            if (retail.TextureSet != DeepForestTextureSet) return;
            if (retail.ForestWaterCells.Count > 0)
            {
                // First-floor geometry_2b, tiles 106/107: bed Z=0, water Z=-16, page 0x99,
                // CLUT 0x73c0, U=96..127 and V=0..31. Keep the forest stone under the water.
                const int clut = 0x73c0;
                if (!_retailWater.TryGetValue(clut, out var pool)) _retailWater[clut] = pool = new RetailMeshBuffer();
                foreach (var cell in retail.ForestWaterCells) AppendDeepForestPool(retail, combos, cell, pool, null);
                if (AssetMode.IsReimagined) BuildDeepForestLilyPads(retail);
            }
            if (AssetMode.IsReimagined && ParticlesEnabled) BuildDeepForestCanopyShafts(retail);
        }

        private void BuildDeepForestLilyPads(RetailTowerFloor retail)
        {
            const float depth = 16 * RetailUnit;
            var verts = new System.Collections.Generic.List<Vector3>();
            var cols = new System.Collections.Generic.List<Color32>();
            var tris = new System.Collections.Generic.List<int>();

            void AddDisc(Vector3 center, float radius, int sides, float startAngle, float sweep, Color32 inner, Color32 outer)
            {
                int cIdx = verts.Count;
                verts.Add(center);
                cols.Add(inner);
                for (int i = 0; i <= sides; i++)
                {
                    float a = startAngle + sweep * ((float)i / sides);
                    verts.Add(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                    cols.Add(outer);
                }
                for (int i = 0; i < sides; i++)
                {
                    tris.Add(cIdx);
                    tris.Add(cIdx + 2 + i);
                    tris.Add(cIdx + 1 + i);
                }
            }

            foreach (var cell in retail.ForestWaterCells)
            {
                int hash = unchecked(cell.x * 73856093 ^ cell.y * 19349663);
                if ((hash & 7) > 1) continue; // ~25% of water cells carry lily pads
                float bed = retail.Value[retail.Index(cell.x, cell.y)] * RetailUnit;
                float y = bed + depth + 0.014f;
                float ox = (((hash >> 3) & 31) / 31f - 0.5f) * 0.34f;
                float oz = (((hash >> 8) & 31) / 31f - 0.5f) * 0.34f;
                float rot = ((hash >> 13) & 63) / 63f * Mathf.PI * 2f;
                float r = 0.16f + ((hash >> 19) & 7) * 0.012f;
                var pos = new Vector3(cell.x + ox, y, cell.y + oz);
                // Notched lily pad leaf (315 deg sweep)
                AddDisc(pos, r, 7, rot, Mathf.PI * 1.78f,
                    new Color32(42, 118, 56, 255), new Color32(76, 166, 78, 255));
                // Occasional tiny pale blossom resting on the pad
                if (((hash >> 22) & 3) == 0)
                {
                    bool pink = ((hash >> 24) & 1) == 0;
                    AddDisc(pos + Vector3.up * 0.008f, r * 0.34f, 5, rot + 0.5f, Mathf.PI * 2f,
                        new Color32(255, 244, 180, 255),
                        pink ? new Color32(248, 198, 224, 255) : new Color32(246, 252, 232, 255));
                }
            }

            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Deep Forest Lily Pads" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedManagedFloorMeshes.Add(mesh);

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = "Deep Forest Lily Pads Material" };
            var obj = new GameObject("Deep Forest Lily Pads");
            obj.transform.SetParent(transform, true);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            obj.AddComponent<DeepForestLilyBob>().Material = material;
            _generated.Add(obj);
            _retailSurfaces.Add(obj);
        }

        private void BuildDeepForestCanopyShafts(RetailTowerFloor retail)
        {
            if (!_shaftMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/DustMote");
                if (!shader) return;
                _shaftMaterial = new Material(shader) { name = "Interior light shafts (runtime)" };
                _shaftMaterial.SetFloat("_Ring", 2f);
            }
            int limit = MobileProfile.Active ? 2 : 3;
            var chosen = new System.Collections.Generic.List<Vector2Int>(limit);
            // Prefer open forest water pools or walkable room centers spaced at least 6 tiles apart.
            foreach (var cell in retail.ForestWaterCells)
            {
                bool far = true;
                for (int i = 0; i < chosen.Count; i++)
                    if ((chosen[i] - cell).sqrMagnitude < 36) { far = false; break; }
                if (!far) continue;
                chosen.Add(cell);
                if (chosen.Count >= limit) break;
            }
            if (chosen.Count == 0) return;
            var verts = new System.Collections.Generic.List<Vector3>(chosen.Count * 4);
            var uvs = new System.Collections.Generic.List<Vector2>(chosen.Count * 4);
            var cols = new System.Collections.Generic.List<Color>(chosen.Count * 4);
            var tris = new System.Collections.Generic.List<int>(chosen.Count * 6);
            var shaftColor = new Color(0.68f, 0.96f, 0.56f, 0.11f);
            for (int i = 0; i < chosen.Count; i++)
            {
                var c = chosen[i];
                float baseY = retail.GroundHeight(c.x, c.y) * RetailUnit;
                const float width = 1.25f, top = 4.6f, slantX = 1.15f, slantZ = -0.85f;
                int v = verts.Count;
                verts.Add(new Vector3(c.x - width * 0.55f, baseY, c.y));
                verts.Add(new Vector3(c.x + width * 0.55f, baseY, c.y));
                verts.Add(new Vector3(c.x + width * 0.35f + slantX, baseY + top, c.y + slantZ));
                verts.Add(new Vector3(c.x - width * 0.35f + slantX, baseY + top, c.y + slantZ));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));
                cols.Add(shaftColor); cols.Add(shaftColor); cols.Add(shaftColor); cols.Add(shaftColor);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
            }
            var mesh = new Mesh { name = "Deep Forest Canopy Shafts" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            _ownedManagedFloorMeshes.Add(mesh);
            var go = new GameObject("Deep Forest Canopy Shafts");
            go.transform.SetParent(transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _shaftMaterial;
            ConfigureStaticMeshRenderer(mr);
            _generated.Add(go);
        }

        private sealed class DeepForestLilyBob : MonoBehaviour
        {
            public Material Material;
            private float _baseY;

            private void Start() => _baseY = transform.localPosition.y;

            private void OnDestroy()
            {
                if (Material) DestroyGenerated(Material);
                Material = null;
            }

            private void Update()
            {
                var p = transform.localPosition;
                p.y = _baseY + Mathf.Sin(Time.unscaledTime * 1.4f) * 0.008f;
                transform.localPosition = p;
            }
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
                    var bankTint = AssetMode.IsReimagined ? new Color32(106, 162, 128, 255) : new Color32(145, 165, 160, 255);
                    AppendRetailQuad(solid, p, uv, bankTint, -normal, bank.Rect);
                }
            }
        }
    }
}
