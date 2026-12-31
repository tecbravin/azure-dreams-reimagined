using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Volcanic biome for the second tower (based on geometry_2b / tiles_volcanic).
    /// Lava tiles are walkable and deal floorLevel / 2 damage per turn.
    /// Music: place the uploaded track at StreamingAssets/Media/Music/TowerVolcanic.(ogg|mp3|wav).
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const string VolcanicTextureSet = "tiles_volcanic";
        internal const string VolcanicMusicName = "TowerVolcanic";
        private static Shader s_volcanicLavaShader, s_volcanicFallbackShader;
        private Material _volcanicLavaMaterial;

        private void ReleaseVolcanicBiomeMaterial()
        {
            if (_volcanicLavaMaterial) DestroyGenerated(_volcanicLavaMaterial);
            _volcanicLavaMaterial = null;
        }

        private bool InVolcanicFloor => _towerFloorLayout?.Retail?.TextureSet == VolcanicTextureSet;

        private bool IsLavaTile(Vector2Int cell)
        {
            var retail = _towerFloorLayout?.Retail;
            return retail != null && retail.TextureSet == VolcanicTextureSet && retail.VolcanicLavaCells.Contains(cell);
        }

        private int LavaDamagePerTurn => Mathf.Max(1, (_floor > TowerFloorRules.BeldoFloor ? _floor - TowerFloorRules.BeldoFloor : _floor) / 2);

        private void BuildVolcanicLavaVisuals(RetailTowerFloor retail)
        {
            if (retail == null || retail.TextureSet != VolcanicTextureSet || retail.VolcanicLavaCells.Count == 0) return;
            var mesh = new Mesh { name = "Volcanic Lava Surface" };
            var verts = new System.Collections.Generic.List<Vector3>(retail.VolcanicLavaCells.Count * 4);
            var uvs = new System.Collections.Generic.List<Vector2>(retail.VolcanicLavaCells.Count * 4);
            var cols = new System.Collections.Generic.List<Color32>(retail.VolcanicLavaCells.Count * 4);
            var tris = new System.Collections.Generic.List<int>(retail.VolcanicLavaCells.Count * 6);
            int v = 0;
            void AddSideFall(Vector3 a, Vector3 b, float topY, float bottomY, float uStart)
            {
                float fall = Mathf.Max(0.1f, topY - bottomY);
                verts.Add(new Vector3(a.x, topY, a.z));
                verts.Add(new Vector3(b.x, topY, b.z));
                verts.Add(new Vector3(b.x, bottomY, b.z));
                verts.Add(new Vector3(a.x, bottomY, a.z));
                uvs.Add(new Vector2(uStart, 0f));
                uvs.Add(new Vector2(uStart + 0.25f, 0f));
                uvs.Add(new Vector2(uStart + 0.25f, fall * 0.35f));
                uvs.Add(new Vector2(uStart, fall * 0.35f));
                var pourTop = new Color32(255, 245, 225, 255);
                var pourBottom = new Color32(255, 210, 170, 255);
                cols.Add(pourTop); cols.Add(pourTop); cols.Add(pourBottom); cols.Add(pourBottom);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                v += 4;
            }
            bool IsLavaAt(int nx, int ny) => retail.VolcanicLavaCells.Contains(new Vector2Int(nx, ny));
            foreach (var cell in retail.VolcanicLavaCells)
            {
                float y = retail.GroundHeight(cell.x, cell.y) * RetailUnit + 0.03f;
                bool Lower(int dx, int dz)
                {
                    int nx = cell.x + dx, ny = cell.y + dz;
                    return nx >= 0 && ny >= 0 && nx < retail.SideLength && ny < retail.SideLength &&
                        retail.GroundHeight(nx, ny) * RetailUnit + 0.02f < y - 0.04f;
                }
                bool fallN = Lower(0, -1), fallS = Lower(0, 1), fallW = Lower(-1, 0), fallE = Lower(1, 0);
                // Extend the top quad outward on spilling edges so it meets the side fall with zero seam.
                float x0 = cell.x - 0.5f - (fallW ? 0.015f : 0f), x1 = cell.x + 0.5f + (fallE ? 0.015f : 0f);
                float z0 = cell.y - 0.5f - (fallN ? 0.015f : 0f), z1 = cell.y + 0.5f + (fallS ? 0.015f : 0f);
                verts.Add(new Vector3(x0, y, z0));
                verts.Add(new Vector3(x1, y, z0));
                verts.Add(new Vector3(x1, y, z1));
                verts.Add(new Vector3(x0, y, z1));
                float u0 = cell.x * 0.25f, v0 = cell.y * 0.25f;
                uvs.Add(new Vector2(u0, v0));
                uvs.Add(new Vector2(u0 + 0.25f, v0));
                uvs.Add(new Vector2(u0 + 0.25f, v0 + 0.25f));
                uvs.Add(new Vector2(u0, v0 + 0.25f));
                // Subtle cooler crust darkening on corners bordering dry rock.
                Color32 CornerColor(int dx, int dz)
                {
                    bool dry = !IsLavaAt(cell.x + dx, cell.y) || !IsLavaAt(cell.x, cell.y + dz);
                    return dry ? new Color32(215, 198, 186, 255) : new Color32(255, 255, 255, 255);
                }
                cols.Add(CornerColor(-1, -1));
                cols.Add(CornerColor(1, -1));
                cols.Add(CornerColor(1, 1));
                cols.Add(CornerColor(-1, 1));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
                v += 4;

                // Spill lava down the sides whenever an adjacent tile sits lower (nudged outward to prevent z-fighting).
                void CheckSide(bool falls, int dx, int dz, Vector3 a, Vector3 b)
                {
                    if (!falls) return;
                    float neighborY = retail.GroundHeight(cell.x + dx, cell.y + dz) * RetailUnit + 0.02f;
                    var outward = new Vector3(dx, 0f, dz) * 0.015f;
                    AddSideFall(a + outward, b + outward, y, neighborY,
                        // South and west faces run the other way: so must the texture, or every tile shows a seam.
                        (cell.x + cell.y) * (dx < 0 || dz > 0 ? -0.25f : 0.25f));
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
            if (AssetMode.IsReimagined && !s_volcanicLavaShader) s_volcanicLavaShader = Resources.Load<Shader>("Shaders/VolcanicLava");
            Shader customLavaShader = AssetMode.IsReimagined ? s_volcanicLavaShader : null;
            if (!customLavaShader && !s_volcanicFallbackShader) s_volcanicFallbackShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Unlit/Color");
            var shader = customLavaShader ? customLavaShader : s_volcanicFallbackShader;
            if (!_volcanicLavaMaterial || _volcanicLavaMaterial.shader != shader)
            {
                ReleaseVolcanicBiomeMaterial();
                _volcanicLavaMaterial = new Material(shader) { name = "Volcanic Lava Material" };
            }
            var material = _volcanicLavaMaterial;
            var lavaTex = AssetMode.Load<Texture2D>("Tower/Retail/volcanic_lava");
            if (lavaTex)
            {
                lavaTex.wrapMode = TextureWrapMode.Repeat;
                lavaTex.filterMode = FilterMode.Bilinear;
                lavaTex.anisoLevel = MobileProfile.Active ? 2 : 4;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", lavaTex);
                else if (material.HasProperty("_MainTex")) material.mainTexture = lavaTex;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
                else material.color = Color.white;
            }
            else
            {
                var fallbackColor = new Color(1f, 0.36f, 0.06f, 0.92f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", fallbackColor);
                else material.color = fallbackColor;
            }
            var obj = new GameObject("Volcanic Lava Pools");
            obj.transform.SetParent(transform, true);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
            if (!customLavaShader) obj.AddComponent<VolcanicLavaScroller>().Material = material;
            _generated.Add(obj);
            _retailSurfaces.Add(obj);
        }

        private sealed class VolcanicLavaScroller : MonoBehaviour
        {
            public Material Material;
            private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
            private float _baseY;
            private bool _hasBaseMap;

            private void Start()
            {
                _baseY = transform.localPosition.y;
                _hasBaseMap = Material && Material.HasProperty(BaseMapId);
            }

            private void OnDestroy()
            {
                Material = null;
            }

            private void Update()
            {
                if (!Material) return;
                float t = Time.unscaledTime;
                // Subtle lateral shimmer + breathing vertical volume instead of wide sliding.
                var offset = new Vector2(Mathf.Sin(t * 0.65f) * 0.008f, Mathf.Cos(t * 0.52f) * 0.008f);
                if (_hasBaseMap) Material.SetTextureOffset(BaseMapId, offset);
                else if (Material.HasProperty("_MainTex")) Material.mainTextureOffset = offset;
                var pos = transform.localPosition;
                pos.y = _baseY + Mathf.Sin(t * 1.15f) * 0.018f;
                transform.localPosition = pos;
                float glow = 0.94f + 0.08f * Mathf.Sin(t * 1.4f);
                Material.color = new Color(glow, glow * 0.96f, glow * 0.92f, 1f);
            }
        }

        private void ApplyLavaHazardToPlayer()
        {
            // Once per turn, with the poison: the effects are resolved after every phase (Koh, familiars, monsters).
            if (!FinalTowerActionPhase || !InVolcanicFloor || _area != Area.Tower || _health <= 0 || _testInvulnerable) return;
            if (!IsLavaTile(_playerCell)) return;
            int damage = LavaDamagePerTurn;
            _health = Mathf.Max(0, _health - damage);
            if (_playerActor != null) _playerActor.Hp = StatByte(_health);
            _towerRun?.SetHealth(_health);
            if (_player) PlayLavaSizzleSound(_player.transform.position);
            RecordTowerHazard(_playerActor, damage, "the lava", "lava"); // number, flash and log line
        }
    }
}
