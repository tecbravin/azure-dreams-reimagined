using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Frozen Crystal Cavern biome for the second tower (geometry_29 / tiles_crystal).
    /// Sapphire ice blocks cause Koh to slide continuously in his move direction within a single turn
    /// (using the same smooth tile-by-tile animation as Glacier's push, with zero impact damage)
    /// until leaving the ice or hitting a wall / obstacle / unit.
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const string CrystalTextureSet = "tiles_crystal";
        private static Shader s_sapphireIceShader, s_sapphireFallbackShader;
        private Material _sapphireIceMaterial;

        private void ReleaseCrystalBiomeMaterial()
        {
            if (_sapphireIceMaterial) DestroyGenerated(_sapphireIceMaterial);
            _sapphireIceMaterial = null;
        }

        private bool InCrystalFloor => _towerFloorLayout?.Retail?.TextureSet == CrystalTextureSet;

        private bool IsSapphireIceTile(Vector2Int cell)
        {
            var retail = _towerFloorLayout?.Retail;
            return retail != null && retail.TextureSet == CrystalTextureSet && retail.CrystalIceCells.Contains(cell);
        }

        private void BuildCrystalSapphireVisuals(RetailTowerFloor retail)
        {
            if (retail == null || retail.TextureSet != CrystalTextureSet || retail.CrystalIceCells.Count == 0) return;
            var mesh = new Mesh { name = "Crystal Sapphire Ice Surface" };
            var verts = new List<Vector3>(retail.CrystalIceCells.Count * 4);
            var uvs = new List<Vector2>(retail.CrystalIceCells.Count * 4);
            var cols = new List<Color32>(retail.CrystalIceCells.Count * 4);
            var tris = new List<int>(retail.CrystalIceCells.Count * 6);
            int v = 0;

            void AddSideFace(Vector3 a, Vector3 b, float topY, float bottomY, float uStart)
            {
                float fall = Mathf.Max(0.08f, topY - bottomY);
                verts.Add(new Vector3(a.x, topY, a.z));
                verts.Add(new Vector3(b.x, topY, b.z));
                verts.Add(new Vector3(b.x, bottomY, b.z));
                verts.Add(new Vector3(a.x, bottomY, a.z));
                uvs.Add(new Vector2(uStart, 0f));
                uvs.Add(new Vector2(uStart + 0.35f, 0f));
                uvs.Add(new Vector2(uStart + 0.35f, fall * 0.35f));
                uvs.Add(new Vector2(uStart, fall * 0.35f));
                var sideTop = new Color32(238, 248, 255, 255);
                var sideBottom = new Color32(180, 214, 246, 255);
                cols.Add(sideTop); cols.Add(sideTop); cols.Add(sideBottom); cols.Add(sideBottom);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                v += 4;
            }

            bool IsIceAt(int nx, int ny) => retail.CrystalIceCells.Contains(new Vector2Int(nx, ny));
            foreach (var cell in retail.CrystalIceCells)
            {
                float y = retail.GroundHeight(cell.x, cell.y) * RetailUnit + 0.025f;
                bool Lower(int dx, int dz)
                {
                    int nx = cell.x + dx, ny = cell.y + dz;
                    return nx >= 0 && ny >= 0 && nx < retail.SideLength && ny < retail.SideLength &&
                        retail.GroundHeight(nx, ny) * RetailUnit + 0.02f < y - 0.04f;
                }
                bool fallN = Lower(0, -1), fallS = Lower(0, 1), fallW = Lower(-1, 0), fallE = Lower(1, 0);
                float x0 = cell.x - 0.5f - (fallW ? 0.015f : 0f), x1 = cell.x + 0.5f + (fallE ? 0.015f : 0f);
                float z0 = cell.y - 0.5f - (fallN ? 0.015f : 0f), z1 = cell.y + 0.5f + (fallS ? 0.015f : 0f);

                verts.Add(new Vector3(x0, y, z0));
                verts.Add(new Vector3(x1, y, z0));
                verts.Add(new Vector3(x1, y, z1));
                verts.Add(new Vector3(x0, y, z1));
                // Slightly crisp per-tile bevel + continuous world crystal grain
                float u0 = cell.x * 0.35f, v0 = cell.y * 0.35f;
                uvs.Add(new Vector2(u0, v0));
                uvs.Add(new Vector2(u0 + 0.35f, v0));
                uvs.Add(new Vector2(u0 + 0.35f, v0 + 0.35f));
                uvs.Add(new Vector2(u0, v0 + 0.35f));
                // Subtle frosty rim brightening on outer edges bordering non-ice tiles.
                Color32 CornerFrost(int dx, int dz)
                {
                    bool rim = !IsIceAt(cell.x + dx, cell.y) || !IsIceAt(cell.x, cell.y + dz);
                    return rim ? new Color32(255, 255, 255, 255) : new Color32(228, 240, 252, 255);
                }
                cols.Add(CornerFrost(-1, -1));
                cols.Add(CornerFrost(1, -1));
                cols.Add(CornerFrost(1, 1));
                cols.Add(CornerFrost(-1, 1));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
                v += 4;

                void CheckSide(bool falls, int dx, int dz, Vector3 a, Vector3 b)
                {
                    if (!falls) return;
                    float neighborY = retail.GroundHeight(cell.x + dx, cell.y + dz) * RetailUnit + 0.02f;
                    var outward = new Vector3(dx, 0f, dz) * 0.015f;
                    AddSideFace(a + outward, b + outward, y, neighborY,
                        // South and west faces run the other way: so must the texture, or every tile shows a seam.
                        (cell.x + cell.y) * (dx < 0 || dz > 0 ? -0.35f : 0.35f));
                }
                CheckSide(fallN, 0, -1, new Vector3(x0, y, cell.y - 0.5f), new Vector3(x1, y, cell.y - 0.5f));
                CheckSide(fallS, 0, 1, new Vector3(x1, y, cell.y + 0.5f), new Vector3(x0, y, cell.y + 0.5f));
                CheckSide(fallW, -1, 0, new Vector3(cell.x - 0.5f, y, z1), new Vector3(cell.x - 0.5f, y, z0));
                CheckSide(fallE, 1, 0, new Vector3(cell.x + 0.5f, y, z0), new Vector3(cell.x + 0.5f, y, z1));
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            _ownedManagedFloorMeshes.Add(mesh);

            if (AssetMode.IsReimagined && !s_sapphireIceShader) s_sapphireIceShader = Resources.Load<Shader>("Shaders/SapphireIce");
            Shader customIceShader = AssetMode.IsReimagined ? s_sapphireIceShader : null;
            if (!customIceShader && !s_sapphireFallbackShader) s_sapphireFallbackShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Unlit/Color");
            var shader = customIceShader ? customIceShader : s_sapphireFallbackShader;
            if (!_sapphireIceMaterial || _sapphireIceMaterial.shader != shader)
            {
                ReleaseCrystalBiomeMaterial();
                _sapphireIceMaterial = new Material(shader) { name = "Crystal Sapphire Ice Material" };
            }
            var material = _sapphireIceMaterial;
            var iceTex = AssetMode.Load<Texture2D>("Tower/Retail/crystal_sapphire_ice");
            if (iceTex)
            {
                iceTex.wrapMode = TextureWrapMode.Repeat;
                iceTex.filterMode = FilterMode.Bilinear;
                iceTex.anisoLevel = MobileProfile.Active ? 2 : 4;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", iceTex);
                else if (material.HasProperty("_MainTex")) material.mainTexture = iceTex;
                var tint = new Color(0.88f, 0.96f, 1f, 1f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                else material.color = tint;
            }
            else
            {
                var fallbackTint = new Color(0.16f, 0.52f, 0.96f, 0.95f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", fallbackTint);
                else material.color = fallbackTint;
            }

            var obj = new GameObject("Crystal Sapphire Ice Blocks");
            obj.transform.SetParent(transform, true);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
            if (!customIceShader) obj.AddComponent<SapphireIceShimmer>().Material = material;
            _generated.Add(obj);
            _retailSurfaces.Add(obj);
        }

        // The turn owns this animation. No other phase can snap Koh to the end mid-slide.
        private System.Collections.IEnumerator _sapphireMotion;
        private Vector2Int _sapphireDestination;
        private float _sapphireDelta;
        private (int koh, int red, int blue, bool lost, bool rescue, string message) _sapphireResume;

        private void ApplySapphireIceSlideToPlayer()
        {
            if (!InCrystalFloor || _area != Area.Tower || !_player || _health <= 0) return;
            if (!EnteredTowerCell(_playerFrom, _playerCell)) return;
            var fromCell = new Vector2Int(Mathf.RoundToInt(_playerFrom.x), Mathf.RoundToInt(_playerFrom.z));
            var delta = _playerCell - fromCell;
            var step = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
            if (step == Vector2Int.zero) return;
            if (!IsSapphireIceTile(_playerCell) || IsCaptured(_playerActor) || IsHeldByVine(_playerActor)) return;

            var from = _playerCell;
            var destination = from;
            int safety = 128;
            while (safety-- > 0 && IsSapphireIceTile(destination))
            {
                var next = destination + step;
                if (!InsideMap(next) || !CanTowerStep(destination, step, _playerActor)) break;
                if (BellCellOccupied(next)) break;
                if (_carriedView && (next == _stairCell || (HasSecondTowerElevator && next == SecondTowerElevatorCell))) break;
                destination = next;
            }
            if (destination == from) return;

            _sapphireDestination = destination;
            PlayIceSlideSound(CellPosition(from));
            _sapphireMotion = AnimateIceBoulderPush(_player, true, from, destination, step, sapphireSlide: true);
        }

        private void TickSapphireMotion(float deltaTime)
        {
            _sapphireDelta = deltaTime;
            if (!_finishSequentialImmediately && _sapphireMotion.MoveNext()) return;

            var resume = _sapphireResume;
            _sapphireResume = default;
            _sapphireMotion = null;
            _turnBusy = false;
            var destination = _sapphireDestination;
            PlaceActorAt(_playerActor, destination, snapPlayerCamera: false);
            DiscoverMinimapItems();
            UpdateMinimap();
            CheckGroundItemOnArrival();
            TriggerTrapFor(destination, _playerActor);
            FinishTowerTurnEffects(resume.koh, resume.red, resume.blue, resume.lost, resume.rescue, resume.message);
        }

        private sealed class SapphireIceShimmer : MonoBehaviour
        {
            public Material Material;

            private void OnDestroy()
            {
                Material = null;
            }

            private void Update()
            {
                if (!Material) return;
                float s = 0.94f + 0.08f * Mathf.Sin(Time.unscaledTime * 1.6f);
                Material.color = new Color(0.86f * s, 0.95f * s, Mathf.Min(1.06f, 1.02f * s), 1f);
            }
        }
    }
}
