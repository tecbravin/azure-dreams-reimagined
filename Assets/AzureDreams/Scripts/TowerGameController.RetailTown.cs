using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int RetailTownSize = 128;
        [SerializeField] private GameObject _retailTownModel;
        [SerializeField] private TextAsset _retailTownHeights;
        [SerializeField] private Material[] _retailTownMaterials;
        private byte[] _townHeights;
        private readonly List<TownHouseDoor> _townFacadeDoors = new();
        private const string FacadeDoorResources = "Town/Retail/Doors/";

        [Serializable] private sealed class FacadeDoorCatalog { public FacadeDoorPlacement[] doors; }
        [Serializable] private struct FacadeDoorPlacement
        {
            public float x, z, width, height;
            public string style, interior;
        }

        private readonly Dictionary<TownHouseDoor, string> _facadeInteriors = new();
        private TownWallSurface[] _townWallSurfaces;
        private TownWallSurface[] _townStepSurfaces;
        private TownWallSurface[] _townBridgeSurfaces;
        private TownSurfaceIndex _townWallIndex, _townStepIndex, _townBridgeIndex;
        private TownRoundObstacle[] _townRoundObstacles;

        [Serializable] private struct TownRoundObstacle
        {
            public Vector2 center;
            public float radius, top;
        }
        private readonly Dictionary<int, float> _groundUnderTownWalls = new();

        [Serializable] private struct TownWallGround
        {
            public int index;
            public float height;
        }

        [Serializable] private sealed class TownWallData
        {
            public TownWallSurface[] surfaces;
            public TownWallSurface[] steps;
            public TownWallSurface[] bridge;
            public TownWallGround[] ground;
            public TownRoundObstacle[] props;
        }

        [Serializable] private struct TownWallSurface
        {
            public Vector2 a, b, c;
            public float top, heightB, heightC;
            private Rect _bounds;
            public Rect Bounds => _bounds;

            public void PrepareBounds()
            {
                Vector2 min = Vector2.Min(a, Vector2.Min(b, c));
                Vector2 max = Vector2.Max(a, Vector2.Max(b, c));
                _bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            public float HeightAt(Vector2 point)
            {
                float area = Cross(b - a, c - a);
                float weightB = Cross(point - a, c - a) / area;
                float weightC = Cross(b - a, point - a) / area;
                return top + weightB * (heightB - top) + weightC * (heightC - top);
            }

            public bool Touches(Vector2 point, float radius)
            {
                if (point.x < _bounds.xMin - radius || point.x > _bounds.xMax + radius ||
                    point.y < _bounds.yMin - radius || point.y > _bounds.yMax + radius) return false;
                float ab = Cross(b - a, point - a);
                float bc = Cross(c - b, point - b);
                float ca = Cross(a - c, point - c);
                if ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)) return true;
                float radiusSquared = radius * radius;
                return SegmentDistanceSquared(point, a, b) <= radiusSquared ||
                    SegmentDistanceSquared(point, b, c) <= radiusSquared ||
                    SegmentDistanceSquared(point, c, a) <= radiusSquared;
            }

            private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

            private static float SegmentDistanceSquared(Vector2 point, Vector2 start, Vector2 end)
            {
                Vector2 edge = end - start;
                float fraction = Mathf.Clamp01(Vector2.Dot(point - start, edge) / edge.sqrMagnitude);
                return (point - start - edge * fraction).sqrMagnitude;
            }
        }
        // Collision triangles bucketed on a coarse map grid. Koh's movement and every actor's ground
        // shadow ask for the surfaces under a point many times per frame; testing only the ones near it
        // gives the same answer as walking the whole town (lists keep the original triangle order).
        private sealed class TownSurfaceIndex
        {
            private const int CellSize = 2, Cells = RetailTownSize / CellSize;
            // Widest query radius the buckets cover; anything larger falls back to every triangle.
            private const float Margin = 1.5f;
            private static readonly int[] None = Array.Empty<int>();
            private readonly int[][] _cells = new int[Cells * Cells][];
            private readonly int[] _all;

            public TownSurfaceIndex(TownWallSurface[] surfaces)
            {
                var buckets = new List<int>[Cells * Cells];
                _all = new int[surfaces.Length];
                for (int i = 0; i < surfaces.Length; i++)
                {
                    _all[i] = i;
                    var bounds = surfaces[i].Bounds;
                    int xMin = Cell(bounds.xMin - Margin), xMax = Cell(bounds.xMax + Margin);
                    int zMin = Cell(bounds.yMin - Margin), zMax = Cell(bounds.yMax + Margin);
                    for (int z = zMin; z <= zMax; z++)
                        for (int x = xMin; x <= xMax; x++)
                            (buckets[z * Cells + x] ??= new List<int>()).Add(i);
                }
                for (int i = 0; i < buckets.Length; i++) _cells[i] = buckets[i]?.ToArray() ?? None;
            }

            private static int Cell(float value) => Mathf.Clamp(Mathf.FloorToInt(value / CellSize), 0, Cells - 1);

            public int[] Near(Vector2 point, float radius)
            {
                if (radius > Margin || !(point.x >= 0f && point.y >= 0f &&
                    point.x < RetailTownSize && point.y < RetailTownSize)) return _all;
                return _cells[Cell(point.y) * Cells + Cell(point.x)];
            }
        }

        private bool UsingRetailTown => _townHeights != null;

        private TownSurfaceCulling _townCulling;
        private void ToggleTownSurfaceCulling() { if (_townCulling) _townCulling.enabled = !_townCulling.enabled; } // browser A/B: SendMessage

        private void BuildTownMap()
        {
            _townHeights = _retailTownHeights ? _retailTownHeights.bytes : null;
            if (!_retailTownModel || _townHeights == null || _townHeights.Length != RetailTownSize * RetailTownSize * 2)
            {
                _townHeights = null;
                _gateCell = new Vector2Int(10, 5);
                BuildBase();
                AddTownLandmarks();
                return;
            }

            LoadTownWallSurfaces();
            _usedTownMeshes.Clear();

            // The capture stores two horizontal axes in [-1,1]. Unity's OBJ
            // importer mirrors X; the remaining Z conversion follows the capture grid.
            var town = Instantiate(_retailTownModel, new Vector3(64f, 0f, 64f), Quaternion.identity, transform);
            town.name = "Monsbaiya - minimum development capture";
            town.transform.localScale = new Vector3(64f, 64f, -64f);
            AssignTownMaterials(town);
            _generated.Add(town);
            // Read the intact grass tile before construction cuts its source mesh.
            RemoveHalWell(town);
            ApplyTownConstruction(town);
            var cherrlFacade = RepairCherrlWindowFacade(town);
            ApplyTownGroundDetail(town);
            BuildTownFlowerStems(town);
            BuildTownDetails(town);
            RoundTownParts(town); // before the UV repairs: they remember points of the mesh
            BuildTownMeadow();
            BuildTownHedges(town);
            ApplyTownFlowers(town); // after the 3D flowers: only for flat cards that are left, if any
            BuildNaturalTownVegetation(town);
            BuildTowerTree();
            BuildTownWindmillBlades();
            BuildRestaurantPigSign();
            PlaceGeneralStorePots();
            PlaceRetailFacadeDoors();
            ExtendTownSand(town);
            town.AddComponent<CarpenterFenceUv>().Configure(town, IsTownMeshCopy);
            town.AddComponent<TownWellRimUv>().Configure(town, IsTownMeshCopy);
            town.AddComponent<TownBridgeUv>().Configure(town, ReleaseTownMeshCopy);
            SoftenTown(town); // after the UV repairs: it adds points at the end and divides faces
            if (_webExteriorNatives is { Length: > 0 }) BuildingExteriorArtCatalog.SetPlayerCopies(_webExteriorNatives, _webExteriorResources);
            town.AddComponent<TownExteriorArtView>().Configure(gameObject, cherrlFacade);
            _townCulling = town.AddComponent<TownSurfaceCulling>(); // last: it measures the finished mesh
            _townCulling.Configure(_gameCamera);
            ReleaseTownSourceMeshes(town);
            ReleaseUnusedTownMeshes();
            _gateCell = new Vector2Int(64, 25);
            MarkSceneryMapsStale();
        }

        // The imported model is only the mould of the visible town, which is an edited copy: 102,000 vertices that stayed
        // in memory for the whole game. Unity reads it again from the build when the next town is assembled.
        private void ReleaseTownSourceMeshes(GameObject town)
        {
            var inUse = new HashSet<Mesh>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true)) inUse.Add(filter.sharedMesh);
            foreach (var filter in _retailTownModel.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && !inUse.Contains(filter.sharedMesh)) Resources.UnloadAsset(filter.sharedMesh);
        }

        // Imported material -> game material, matched by name once (it compared 123 x 123 name strings per rebuild).
        private readonly Dictionary<Material, Material> _townMaterialMatches = new();

        private void AssignTownMaterials(GameObject town)
        {
            if (_retailTownMaterials == null) return;
            foreach (var renderer in town.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var imported = materials[i];
                    if (!imported) continue;
                    if (!_townMaterialMatches.TryGetValue(imported, out var match) || !match)
                    {
                        match = imported;
                        string name = imported.name.Replace(" (Instance)", "");
                        foreach (var material in _retailTownMaterials)
                            if (material && material.name == name) { match = material; break; }
                        _townMaterialMatches[imported] = match;
                    }
                    materials[i] = match;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static readonly int TownGroundDetailId = Shader.PropertyToID("_TownGroundDetail");
        private static readonly int TownFlowerAtlasId = Shader.PropertyToID("_TownFlowerAtlas");
        private static readonly int TownFlowerVariantId = Shader.PropertyToID("_TownFlowerVariant");
        private Texture2D _townFlowerAtlas;
        private static readonly int TownWhiteFlowerTextureId = Shader.PropertyToID("_TownWhiteFlowerTexture");
        private Texture2D _townWhiteFlowerTexture;
        private static readonly int TownPlantTextureId = Shader.PropertyToID("_TownPlantTexture");
        private static readonly int TownPlantVariantId = Shader.PropertyToID("_TownPlantVariant");
        private Texture2D _townRosetteTexture;

        private static int TownPlantVariant(string textureName) => textureName switch
        {
            "page_8_clut_29577" => 1,
            "page_8_clut_29711" => 2,
            _ => 0
        };

        private Texture2D RedesignedTownRosette()
        {
            if (!_townRosetteTexture) _townRosetteTexture = AssetMode.Load<Texture2D>("Town/Vegetation/Rosette");
            return _townRosetteTexture;
        }

        private static int TownFlowerVariant(string textureName) => textureName switch
        {
            "page_8_clut_29708" => 1,
            "page_8_clut_29709" => 2,
            "page_8_clut_29710" => 3,
            _ => 0
        };

        private Texture2D RedesignedTownFlowers()
        {
            if (!_townFlowerAtlas) _townFlowerAtlas = AssetMode.Load<Texture2D>("Town/Flowers/TownFlowers");
            return _townFlowerAtlas;
        }

        private Texture2D RedesignedTownWhiteFlowers()
        {
            if (!_townWhiteFlowerTexture) _townWhiteFlowerTexture = AssetMode.Load<Texture2D>("Town/Flowers/WhiteFlower");
            return _townWhiteFlowerTexture;
        }

        private void ApplyTownFlowers(GameObject town)
        {
            if (!AssetMode.IsReimagined) return;
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in town.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                var mesh = renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.mainTexture || !material.HasProperty(TownFlowerVariantId)) continue;
                    if (mesh && (i >= mesh.subMeshCount || mesh.GetIndexCount(i) == 0)) continue;
                    int variant = TownFlowerVariant(material.mainTexture.name);
                    int plantVariant = TownPlantVariant(material.mainTexture.name);
                    if (variant == 0 && plantVariant == 0) continue;
                    if (variant == 3 && !RedesignedTownWhiteFlowers()) continue;
                    var atlas = RedesignedTownFlowers();
                    if (!atlas) return;
                    properties.Clear();
                    renderer.GetPropertyBlock(properties, i);
                    properties.SetTexture(TownFlowerAtlasId, atlas);
                    properties.SetFloat(TownFlowerVariantId, variant);
                    if (variant == 3) properties.SetTexture(TownWhiteFlowerTextureId, _townWhiteFlowerTexture);
                    if (plantVariant > 0 && RedesignedTownRosette() is { } plant)
                    {
                        properties.SetTexture(TownPlantTextureId, plant);
                        properties.SetFloat(TownPlantVariantId, plantVariant);
                    }
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        private void ConfigureTownFlowerMaterial(Material material, string textureName)
        {
            if (!AssetMode.IsReimagined) return;
            int variant = TownFlowerVariant(textureName);
            int plantVariant = TownPlantVariant(textureName);
            if (variant == 0 && plantVariant == 0) return;
            if (variant == 3 && !RedesignedTownWhiteFlowers()) return;
            var atlas = RedesignedTownFlowers();
            if (!atlas) return;
            material.SetTexture(TownFlowerAtlasId, atlas);
            material.SetFloat(TownFlowerVariantId, variant);
            if (variant == 3) material.SetTexture(TownWhiteFlowerTextureId, _townWhiteFlowerTexture);
            if (plantVariant > 0 && RedesignedTownRosette() is { } plant)
            {
                material.SetTexture(TownPlantTextureId, plant);
                material.SetFloat(TownPlantVariantId, plantVariant);
            }
        }

        // The same paving continues across alternate pages at thresholds and under eaves.
        internal static float TownGroundLight(string textureName) => textureName switch
        {
            // Sand, alone or with a border of grass or soil: one large painting (TownSandGround).
            "page_11_clut_28674" or "page_11_clut_28675" or "page_11_clut_28680" or "page_11_clut_29255" or
                "page_11_clut_29256" => 17f,
            "page_8_clut_29955" => 13f, // the red tile roofs: rows of one height (TownRoof.hlsl)
            // The same ground in the dark, around the rooms: paving with grass margins, lawn.
            "page_13_clut_30080" or "page_13_clut_30082" or "page_10_clut_30082" => 8.55f,
            "page_13_clut_30081" => 4.38f,
            "page_13_clut_30144" => 3f, // paving only: 1 (light) + 2, see TownGroundDetail.cginc
            "page_13_clut_30145" => 5f, // lawn only: 1 + 4
            "page_10_clut_30146" or "page_13_clut_30146" => 9f, // paving with grass margins: 1 + 8
            "page_74_clut_30155" or "page_77_clut_30155" or "page_77_clut_30153" => .72f,
            _ =>
            textureName.StartsWith("page_13_clut_", StringComparison.Ordinal) ? 1f : 0f
        };

        private static readonly int TownGrassId = Shader.PropertyToID("_TownGrass");
        private Texture2D _townGrass;
        private Texture2D TownGrass => _townGrass ? _townGrass :
            (_townGrass = AssetMode.Load<Texture2D>("Town/Vegetation/Meadow"));
        private static readonly int TownSandId = Shader.PropertyToID("_TownSand");
        private Texture2D _townSand;
        private Texture2D TownSand => _townSand ? _townSand :
            (_townSand = AssetMode.Load<Texture2D>("Town/Vegetation/Sand"));

        private void ApplyTownGroundDetail(GameObject town)
        {
            if (!AssetMode.IsReimagined) return;
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in town.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.HasProperty(TownGroundDetailId) ||
                        !material.mainTexture) continue;
                    float light = TownGroundLight(material.mainTexture.name);
                    if (light <= 0f || light > 15f && !TownSand) continue;
                    properties.Clear();
                    renderer.GetPropertyBlock(properties, i);
                    properties.SetFloat(TownGroundDetailId, light);
                    if (TownGrass) properties.SetTexture(TownGrassId, _townGrass);
                    if (light > 15f) properties.SetTexture(TownSandId, _townSand);
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        private void ExtendTownSand(GameObject town)
        {
            if (_retailTownMaterials == null) return;
            foreach (var material in _retailTownMaterials)
            {
                if (!material || material.name != "page_11_clut_28674") continue;
                var sand = new GameObject("Outside Monsbaiya");
                sand.transform.SetParent(town.transform, false);
                var mesh = TownSandBorder(town.transform.worldToLocalMatrix);
                _constructionGeometry.Add(mesh);
                sand.AddComponent<MeshFilter>().sharedMesh = mesh;
                var view = sand.AddComponent<MeshRenderer>();
                view.sharedMaterial = material;
                view.sortingOrder = 1; // after the town: most of it lies hidden behind the walls
                if (AssetMode.IsReimagined && TownSand)
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetFloat(TownGroundDetailId, 17f);
                    properties.SetTexture(TownSandId, _townSand);
                    if (TownGrass) properties.SetTexture(TownGrassId, _townGrass);
                    view.SetPropertyBlock(properties, 0);
                }
                return;
            }
        }

        // Six strips around the 128x128 capture. Leave room for the wider
        // giant-tree camera and diagonal views on ultrawide displays.
        private static Mesh TownSandBorder(Matrix4x4 toLocal)
        {
            const float edge = 128f, margin = 384f;
            var v = new Vector3[24];
            var uv = new Vector2[24];
            var triangles = new int[36];
            void Strip(int index, float x0, float z0, float x1, float z1, float low = 0f, float high = 0f)
            {
                int a = index * 4, t = index * 6;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i & 1) == 0 ? x0 : x1;
                    float z = i < 2 ? z0 : z1;
                    v[a+i] = toLocal.MultiplyPoint3x4(new Vector3(x, i < 2 ? low : high, z));
                    // Negative U selects the repeating sand cell in TownCaptured.
                    uv[a+i] = new Vector2(-1f, 0f);
                }
                triangles[t] = a; triangles[t+1] = a+2; triangles[t+2] = a+1;
                triangles[t+3] = a+1; triangles[t+4] = a+2; triangles[t+5] = a+3;
            }
            // The north cliff starts at Z=25 and drops to Y=-10 in Monsbaiya.obj.
            // Run sand under it as well, so diagonal views cannot see through the gorge.
            Strip(0, -margin, -margin, edge+margin, 48, -10.05f, -10.05f);
            Strip(1, -margin, edge, edge+margin, edge+margin);
            Strip(2, -margin, 25, 0, edge);
            Strip(3, edge, 25, edge+margin, edge);
            Strip(4, -margin, 15, 0, 25, -10.05f);
            Strip(5, edge, 15, edge+margin, 25, -10.05f);
            return new Mesh { name = "Town sand border", vertices = v, uv = uv, triangles = triangles };
        }

        private void PlaceRetailFacadeDoors()
        {
            var catalog = AssetMode.Load<TextAsset>(FacadeDoorResources + "placements");
            var material = AssetMode.Load<Material>(FacadeDoorResources + "FacadeDoor");
            if (!catalog || !material)
            {
                Debug.LogWarning("Town facade doors could not load their placement catalog or material.");
                return;
            }
            var doors = JsonUtility.FromJson<FacadeDoorCatalog>(catalog.text)?.doors;
            if (doors == null) return;

            var textures = new Dictionary<string, Texture2D>();
            Mesh archedLeaf = null;
            foreach (var authoredPlacement in doors)
            {
                var placement = authoredPlacement;
                var upgradedFacade = placement.interior == "KohHome" ? BuiltKohHome() :
                    placement.interior == "Interior_0f_hospital" ? _builtTownLots.Find(project => project.Id == "hospital") :
                    placement.interior == "Interior_11_temple" ? _builtTownLots.Find(project => project.Id == "temple") : null;
                // Construction replaces static town geometry, but the opening door
                // is a separate actor. Keep it at the upgraded facade's opening
                // and route the clinic to its renovated interior.
                if (upgradedFacade != null)
                {
                    placement.x = upgradedFacade.Entrance.x;
                    placement.z = upgradedFacade.Entrance.y;
                    placement.interior = upgradedFacade.Interior;
                    if (upgradedFacade.Id == "home_2") placement.height = 1.5f;
                }
                else if (IsBuiltLot(new Vector2(placement.x, placement.z))) continue;
                if (!textures.TryGetValue(placement.style, out var texture))
                {
                    texture = AssetMode.Load<Texture2D>(FacadeDoorResources + placement.style);
                    textures.Add(placement.style, texture);
                }
                if (!texture) continue;
                var position = new Vector3(placement.x, 0f, placement.z + 0.035f);
                var door = TownHouseDoor.CreateFacadeLeaf(transform, position, placement.style + " door",
                    placement.width > 0f ? placement.width : 1f,
                    placement.height > 0f ? placement.height : 1.75f, material, texture);
                bool arch = placement.style == "Residence" &&
                    TownHouseDoor.HasStoneArch((int)placement.x, (int)placement.z);
                if (arch && !archedLeaf)
                {
                    archedLeaf = TownHouseDoor.MakeArchedLeaf();
                    _constructionGeometry.Add(archedLeaf);
                }
                door.BindFacadeArt(FacadeDoorResources + placement.style, arch ? archedLeaf : null);
                _generated.Add(door.gameObject);
                _townFacadeDoors.Add(door);
                if (!string.IsNullOrEmpty(placement.interior))
                    _facadeInteriors.Add(door, placement.interior);
                // The renovated temple has no door leaf (by request): keep its entrance trigger in the same
                // place, with the leaf hidden and always open so it neither shows nor blocks.
                if (upgradedFacade != null && upgradedFacade.Id == "temple")
                {
                    door.OpenImmediately();
                    foreach (var leafRenderer in door.GetComponentsInChildren<Renderer>(true)) leafRenderer.enabled = false;
                }
                // Unlocking Cherrl's house permits interaction; it does not leave
                // the door physically open whenever the town is rebuilt.
            }
            // Every built lot with an interior also gets its door. In the original each building's object
            // table (town RAM 0x8001C480: u16 flags, u16, u8 kind 3, u8 destination, u16, u32 script,
            // u16 object type 0x50, u16 building|0xC000, u16 x, u16 z) places the same door object (type
            // 0x50, a 32x32 POLY_FT4 sprite) at the building's doorway. Homes, the hospital and the temple
            // are handled above. The leaf opens when Koh walks in (EnterConstruction).
            _constructionDoors.Clear();
            if (!textures.TryGetValue("Residence", out var residence))
            {
                residence = AssetMode.Load<Texture2D>(FacadeDoorResources + "Residence");
                textures["Residence"] = residence;
            }
            if (residence)
                foreach (var project in _builtTownLots)
                {
                    // The theater entrance stays open; its interior transition does not require a door leaf.
                    if (project.Interior == null || project.Interior == "KohHome" || project.Id is "hospital" or "temple" or "theater") continue;
                    var position = new Vector3(project.Entrance.x, 0f, project.Entrance.y + 0.035f);
                    // Library, casino, arcade and the renovated hospital have a door drawn from their own exterior palette.
                    string styled = project.Id switch { "library" => "Library", "casino" => "Casino", "arcade" => "Arcade", "hospital" => "Hospital", _ => null };
                    Texture2D own = null;
                    if (styled != null && !textures.TryGetValue(styled, out own))
                    {
                        own = AssetMode.Load<Texture2D>(FacadeDoorResources + styled);
                        textures[styled] = own;
                    }
                    var leaf = TownHouseDoor.CreateFacadeLeaf(transform, position, project.Id + " door", 1f, 1.75f, material, own ? own : residence);
                    leaf.BindFacadeArt(FacadeDoorResources + (own ? styled : "Residence"));
                    _generated.Add(leaf.gameObject);
                    _townFacadeDoors.Add(leaf);
                    _constructionDoors[project.Id] = leaf;
                }
        }

        private void LoadTownWallSurfaces()
        {
            // A script reload during Play restores the serializable surface arrays but not the spatial indexes
            // (and empties the ground table): reload everything when the indexes are missing.
            if (_townWallSurfaces != null && _townWallIndex != null) return;
            _groundUnderTownWalls.Clear();
            var asset = AssetMode.Load<TextAsset>("Town/Retail/town_stone_walls");
            if (!asset) return;
            var walls = JsonUtility.FromJson<TownWallData>(asset.text);
            _townWallSurfaces = walls.surfaces;
            _townStepSurfaces = walls.steps;
            _townBridgeSurfaces = walls.bridge;
            _townRoundObstacles = walls.props;
            for (int i = 0; i < _townWallSurfaces.Length; i++) _townWallSurfaces[i].PrepareBounds();
            if (_townStepSurfaces != null)
                for (int i = 0; i < _townStepSurfaces.Length; i++) _townStepSurfaces[i].PrepareBounds();
            if (_townBridgeSurfaces != null)
                for (int i = 0; i < _townBridgeSurfaces.Length; i++) _townBridgeSurfaces[i].PrepareBounds();
            foreach (var sample in walls.ground) _groundUnderTownWalls.Add(sample.index, sample.height);
            _townWallIndex = new TownSurfaceIndex(_townWallSurfaces);
            if (_townStepSurfaces != null) _townStepIndex = new TownSurfaceIndex(_townStepSurfaces);
            if (_townBridgeSurfaces != null) _townBridgeIndex = new TownSurfaceIndex(_townBridgeSurfaces);
        }

        private float TownWallTop(Vector3 position, float radius)
        {
            if (_townWallIndex == null && _townWallSurfaces != null) LoadTownWallSurfaces();
            if (!UsingRetailTown || _interior || _townWallSurfaces == null || _townWallIndex == null) return float.NegativeInfinity;
            float top = float.NegativeInfinity;
            var point = new Vector2(position.x, position.z);
            if (IsBuiltLot(point)) return top;
            foreach (int index in _townWallIndex.Near(point, radius))
            {
                ref var wall = ref _townWallSurfaces[index];
                if (wall.top > top && wall.Touches(point, radius)) top = wall.top;
            }
            return top;
        }

        private float TownRoundObstacleTop(Vector3 position, float radius)
        {
            if (!UsingRetailTown || _interior || _townRoundObstacles == null) return float.NegativeInfinity;
            float top = float.NegativeInfinity;
            var point = new Vector2(position.x, position.z);
            if (IsBuiltLot(point)) return top;
            foreach (var obstacle in _townRoundObstacles)
            {
                float reach = obstacle.radius + radius;
                if (obstacle.top > top && (point - obstacle.center).sqrMagnitude <= reach * reach)
                    top = obstacle.top;
            }
            return top;
        }

        private bool RetailTownGroundOpen(Vector3 position, float radius)
        {
            if (InTempleTwo) return TempleGround(position) > -127f;
            if (TryCasinoRampHeight(position,out _,out _)) return true;
            if (!float.IsNegativeInfinity(HomeRoofGround(position))) return true;
            if (InFortuneHouse) return FortuneGround(position) > -0.75f && !FortuneBlocks(position, radius);
            if (FountainWalkwayOpen(position, radius)) return true;
            // The captured height grid contains water beneath all three bridges.
            // A bridge deck is a valid walking surface even when that grid cell
            // is underwater; its own triangle bounds keep Koh on the walkway.
            if (!_interior && TownBridgeTop(position) > float.NegativeInfinity) return true;
            // The casino height grid marks the cells under the roulette rim as solid; the wheel's own walk support
            // is the floor there (climbing onto it from the floor is still refused by RouletteObstacleTop).
            if (_interior && !float.IsNegativeInfinity(RouletteWalkSurface(position))) return true;
            float height = RetailTownGround(position);
            float maxGroundHeight = _interior && _interior.interiorId == FortuneHouseInterior ? 2f :
                _interior && (_interior.interiorId==PoolOpenRoom || _interior.interiorId==PoolClosedRoom) ? 1.51f : .65f; // pool: deck 1.0, curb 1.25, deck chairs 1.5
            if (height < -0.75f || height > maxGroundHeight) return false;
            if (_interior) return true;
            // The same radius used for props also keeps Koh's sides clear of
            // buildings represented by solid samples in the original height grid.
            return RetailTownGround(position + Vector3.left * radius) <= 0.65f &&
                RetailTownGround(position + Vector3.right * radius) <= 0.65f &&
                RetailTownGround(position + Vector3.forward * radius) <= 0.65f &&
                RetailTownGround(position + Vector3.back * radius) <= 0.65f;
        }

        private float TownBridgeTop(Vector3 position)
        {
            if (_townWallIndex == null && _townWallSurfaces != null) LoadTownWallSurfaces();
            if (_interior || _townBridgeSurfaces == null || _townBridgeIndex == null) return float.NegativeInfinity;
            var point = new Vector2(position.x, position.z);
            if (IsBuiltLot(point)) return float.NegativeInfinity;
            float top = float.NegativeInfinity;
            foreach (int index in _townBridgeIndex.Near(point, 0f))
            {
                ref var surface = ref _townBridgeSurfaces[index];
                if (!surface.Touches(point, 0f)) continue;
                // Bridge meshes contain overlapping triangles for the deck and
                // their side faces. Use the upper walkable face independent of
                // triangle ordering so seams never send Koh under the bridge.
                top = Mathf.Max(top, surface.HeightAt(point));
            }
            return top;
        }

        private float TownSteppingStoneTop(Vector3 position)
        {
            if (_townWallIndex == null && _townWallSurfaces != null) LoadTownWallSurfaces();
            if (!UsingRetailTown || _interior || _townStepSurfaces == null || _townStepIndex == null) return float.NegativeInfinity;
            var point = new Vector2(position.x, position.z);
            if (IsBuiltLot(point)) return float.NegativeInfinity;
            foreach (int index in _townStepIndex.Near(point, TownActorRadius * 0.4f))
            {
                ref var surface = ref _townStepSurfaces[index];
                if (surface.Touches(point, TownActorRadius * 0.4f)) return surface.top;
            }
            return float.NegativeInfinity;
        }

        private float RetailTownGround(Vector3 position)
        {
            if (InTempleTwo) return TempleGround(position);
            if (TryCasinoRampHeight(position,out float casinoRamp,out _)) return casinoRamp;
            float homeRoof = HomeRoofGround(position);
            if (!float.IsNegativeInfinity(homeRoof)) return homeRoof;
            // The native height grid marks the changing-room roof as solid; its blue-door recess is deck-height.
            if (InRestoredPool && Mathf.Abs(position.x - PoolChangingRoomPosition.x) <= 0.45f &&
                position.z >= 13f && position.z <= 15f) return 1f;
            if (InFortuneHouse) return FortuneGround(position);
            float fountainGround = FountainSurface(position, 1.01f);
            if (!float.IsNegativeInfinity(fountainGround)) return fountainGround;
            int x = Mathf.RoundToInt(position.x);
            int z = Mathf.RoundToInt(position.z);
            if (!_interior && _constructionGround.TryGetValue(z * RetailTownSize + x, out float builtGround))
                return builtGround;
            if (!_interior && x >= 0 && z >= 0 && x < RetailTownSize && z < RetailTownSize &&
                _groundUnderTownWalls.TryGetValue(z * RetailTownSize + x, out float ground)) return ground;
            float height = RetailTownHeight(position);
            if (_interior || height <= 0.65f) return height;

            // The retail grid samples the roof at the doorway. The captured recess
            // has a ground-level floor. Restore it only within the linked doorway.
            foreach (var door in _facadeInteriors.Keys)
            {
                if (!door) continue;
                var threshold = door.Threshold;
                if (Mathf.Abs(position.x - threshold.x) <= 0.52f &&
                    position.z >= threshold.z - TownActorRadius && position.z <= threshold.z + 0.55f)
                    return 0f;
            }
            return height;
        }

        private float RetailTownHeight(Vector3 position)
        {
            int x = Mathf.RoundToInt(position.x);
            int z = Mathf.RoundToInt(position.z);
            if (x < 0 || z < 0 || x >= RetailTownSize || z >= RetailTownSize) return -128f;
            if (!_interior && _constructionGround.TryGetValue(z * RetailTownSize + x, out float builtGround))
                return builtGround;
            int index = (z * RetailTownSize + x) * 2;
            // Between areas (tower, title, scene loads) the height map can be unloaded.
            if (_townHeights == null || index + 1 >= _townHeights.Length) return -128f;
            float height = unchecked((short)(_townHeights[index] | _townHeights[index + 1] << 8)) / 256f;
            // The grid includes BOTH endpoints. Rounding expands each bed by half a tile,
            // closing one-tile aisles. Keep unrelated samples, including walls, intact.
            if (_townBedDecks != null && height == BedDeckHeight)
            {
                bool bedSample = false;
                foreach (var deck in _townBedDecks)
                {
                    if (x < deck.xMin || x > deck.xMax || z < deck.yMin || z > deck.yMax) continue;
                    if (deck.Contains(new Vector2(position.x, position.z))) return BedDeckHeight;
                    bedSample = true;
                }
                if (bedSample) return 0f;
            }
            return height;
        }

        private Vector3 RetailTownActorPosition(Vector3 position, float offset)
        {
            float fountainGround = FountainSurface(position, 1.01f);
            float ground = float.IsNegativeInfinity(fountainGround) ? RetailTownHeight(position) : fountainGround;
            // Both changing-room recesses are holes (-128 sentinel) in the native
            // collision grid. Scripted bathers use the deck height, not the void.
            if (InRestoredPool && ground <= -127f && position.x >= 18f && position.x <= 24.5f &&
                position.z >= 12f && position.z <= 15f) ground = 1f;
            position.y = ground + offset;
            return position;
        }
    }
}
