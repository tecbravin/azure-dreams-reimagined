using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Retail tower floor rendering: the cell meshes of render_map_cell_mesh.c built from the retail tileset and
    /// texture set of the floor, and the cylindrical backdrop of process_circular_segments /
    /// project_depth_strips_and_quads (dungeon/actor/depth_strip_projection_g00337.c).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float RetailUnit = 1f / 64f;
        private const int RetailBackdropSegments = 32;   // 0x80 of 0x1000 per segment
        private const int RetailBackdropStrips = 14;
        private const int RetailStripHeight = 0xE00;
        private const int RetailBackdropRadius = 6 * 4096;
        private readonly Dictionary<string, Material> _retailTileMaterials = new();
        private readonly Dictionary<string, (ushort Page, ushort Clut)[]> _retailAtlasCombos = new();
        private readonly List<Material> _retailWaterMaterials = new();
        private Mesh _retailBackdropMesh;
        private Mesh _retailBackdropTopologyMesh;
        private readonly List<Vector3> _retailBackdropVertices = new(RetailBackdropSegments * 2 * RetailBackdropStrips * 4);
        private readonly List<Vector2> _retailBackdropUvs = new(RetailBackdropSegments * 2 * RetailBackdropStrips * 4);
        private readonly List<Color32> _retailBackdropColors = new(RetailBackdropSegments * 2 * RetailBackdropStrips * 4);
        private readonly List<int> _retailBackdropIndices = new(RetailBackdropSegments * 2 * RetailBackdropStrips * 6);
        private Material _retailBackdropMaterial;
        private int _retailBackdropPackage;
        private int _retailBackdropTicks;
        private float _retailBackdropClock;
        private float _retailBackdropTurn;   // Reimagined: degrees
        private float _retailBackdropScroll; // Reimagined, second tower: picture heights
        private int _retailBackdropSpeed = 2;
        private int _retailBackdropMode;
        private int _retailWaterOffset;
        private float _retailWaterClock;

        private bool UsesRetailFloorMesh => _towerFloorLayout?.Retail != null;

        private Shader RetailShader(string name) =>
            AssetMode.Load<Shader>("Shaders/" + name) ?? Shader.Find("AzureDreams/" + name);

        private Material RetailTileMaterial(string set, bool translucent)
        {
            string key = set + (translucent ? "#t" : "");
            if (_retailTileMaterials.TryGetValue(key, out var material) && material) return material;
            var texture = AssetMode.Load<Texture2D>("Tower/Retail/" + set);
            var shader = RetailShader(translucent ? "RetailTowerTranslucent" : "RetailTowerTile");
            if (!texture || !shader) return null;
            texture.filterMode = IsHdTileSheet(texture) ? FilterMode.Bilinear : FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            material = new Material(shader) { name = "Retail tower " + key, mainTexture = texture };
            if (!translucent) material.SetFloat("_SmoothSheet", texture.filterMode == FilterMode.Bilinear ? 1f : 0f);
            if (!translucent && AssetMode.IsReimagined)
                material.SetFloat("_TowerBiome", set switch
                {
                    DeepForestTextureSet => 1f,
                    VolcanicTextureSet => 2f,
                    CrystalTextureSet => 3f,
                    "tiles_t1" or "tiles_t2" or "tiles_v00" => 4f,
                    _ => 0f
                });
            _retailTileMaterials[key] = material;
            return material;
        }

        private (ushort Page, ushort Clut)[] RetailAtlasCombos(string set)
        {
            if (_retailAtlasCombos.TryGetValue(set, out var combos)) return combos;
            var asset = AssetMode.Load<TextAsset>("Tower/Retail/" + set);
            var data = asset ? asset.bytes : null;
            if (data == null || data.Length < 6) return Array.Empty<(ushort, ushort)>();
            int count = BitConverter.ToUInt16(data, 4);
            combos = new (ushort, ushort)[count];
            for (int i = 0; i < count && 6 + i * 4 + 4 <= data.Length; i++)
                combos[i] = (BitConverter.ToUInt16(data, 6 + i * 4), BitConverter.ToUInt16(data, 8 + i * 4));
            _retailAtlasCombos[set] = combos;
            // Reading the .bytes by path makes Unity load the original .png of the same name too (4 MB each).
            var original = AssetMode.IsReimagined ? Resources.Load<Texture2D>("Tower/Retail/" + set) : null;
            bool shown = false;
            foreach (var entry in _retailTileMaterials.Values)
                shown |= entry && entry.HasProperty("_MainTex") && entry.mainTexture == original;
            if (original && !shown) Resources.UnloadAsset(original);
            return combos;
        }

        private sealed class RetailMeshBuffer
        {
            public readonly List<Vector3> Vertices = new();
            public readonly List<Vector2> Uvs = new();
            public readonly List<Color32> Colors = new();
            public readonly List<int> Indices = new();
            public readonly List<Vector4> Rects = new();   // TEXCOORD1: face texel rectangle (atlas UV)
            public readonly List<Vector4> Locals = new();  // TEXCOORD2: face u, v, edge mask
            public List<Vector3> Exact;                    // the points before DilateRetailFace (SoftTower), only where kept
            public Vector3[] Undilated;                    // those of the face being added

            public void Clear()
            {
                Vertices.Clear(); Uvs.Clear(); Colors.Clear(); Indices.Clear(); Rects.Clear(); Locals.Clear(); Exact?.Clear();
            }
        }

        /// <summary>A face record of a tile kind with everything that does not depend on the map cell.</summary>
        private struct RetailFace
        {
            public int X0, Y0, Z0, X1, Y1, Z1, X2, Y2, Z2, X3, Y3, Z3, Nx, Ny, Nz, Clut;
            public Vector2 Uv0, Uv1, Uv2, Uv3, Water0, Water1, Water2, Water3;
            public Vector3 Normal, UnitNormal;
            public Vector4 Rect;
            public Color32 Color;
            public bool Animated, Semi, Leaf, Soil;
        }

        // Decoded once per tile kind of the current tile set: a floor repeats the same few dozen kinds over
        // thousands of cells, and Crack/Upheaval rebuild the whole floor in the middle of play.
        private readonly Dictionary<int, RetailFace[]> _retailFaces = new();
        private RetailTowerGeometry _retailFacesGeometry;
        private string _retailFacesSet;
        private readonly List<RetailFace> _retailFaceScratch = new();
        private readonly RetailMeshBuffer _retailSolid = new(), _retailGlass = new(), _retailSoil = new();
        private readonly Dictionary<int, RetailMeshBuffer> _retailWater = new();
        private readonly int[] _retailFaceU = new int[4], _retailFaceV = new int[4];
        private readonly Vector3[] _retailPoints = new Vector3[4];
        private readonly Vector2[] _retailUvs = new Vector2[4];

        private RetailFace[] RetailFacesOf(RetailTowerGeometry geometry, string set, int kind, (ushort Page, ushort Clut)[] combos)
        {
            if (_retailFacesGeometry != geometry || _retailFacesSet != set)
            {
                _retailFaces.Clear();
                _retailFacesGeometry = geometry;
                _retailFacesPack = RetailTilePackOf(set);
                _retailFacesSet = set;
            }
            if (_retailFaces.TryGetValue(kind, out var known)) return known;
            // The fixed Beldo track never calls create_wrapped_texture_scroll.
            // Its page 0x99 arena surfaces use their ordinary atlas UVs and flags.
            bool scrollWater = set != "tiles_t1";
            const int atlasColumns = 4;
            int atlasRows = Mathf.Max(1, (combos.Length + atlasColumns - 1) / atlasColumns);
            float atlasWidth = atlasColumns * 256f, atlasHeight = atlasRows * 256f;
            int[] u = _retailFaceU, v = _retailFaceV;
            _retailFaceScratch.Clear();
            foreach (int pos in geometry.ReachableFaces(kind))
            {
                uint uv0 = geometry.U32(pos + 8), uv1 = geometry.U32(pos + 12);
                uint attr = geometry.U32(pos + 16), info = geometry.U32(pos + 20);
                if ((uv0 >> 31) != 0 || uv1 == 0) continue;
                int normal = (int)(attr & 0xFFFF);
                if (normal >= geometry.NormalCount) continue;
                int a = geometry.U16(pos), b = geometry.U16(pos + 2), c = geometry.U16(pos + 4), d = geometry.U16(pos + 6);
                if (a >= geometry.VertexCount || b >= geometry.VertexCount || c >= geometry.VertexCount || d >= geometry.VertexCount) continue;
                int page = (int)(uv1 >> 16), clut = (int)(uv0 >> 16) & 0x7FFF, cell = -1;
                for (int i = combos.Length - 1; i >= 0 && cell < 0; i--)
                    if (combos[i].Page == page && combos[i].Clut == clut) cell = i;
                if (cell < 0) continue;
                var vertices = geometry.Vertices;
                var face = new RetailFace
                {
                    X0 = vertices[a * 3], Y0 = vertices[a * 3 + 1], Z0 = vertices[a * 3 + 2],
                    X1 = vertices[b * 3], Y1 = vertices[b * 3 + 1], Z1 = vertices[b * 3 + 2],
                    X2 = vertices[c * 3], Y2 = vertices[c * 3 + 1], Z2 = vertices[c * 3 + 2],
                    X3 = vertices[d * 3], Y3 = vertices[d * 3 + 1], Z3 = vertices[d * 3 + 2],
                    Nx = geometry.Normals[normal * 3], Ny = geometry.Normals[normal * 3 + 1], Nz = geometry.Normals[normal * 3 + 2],
                    Clut = clut, Semi = ((info >> 24) & 1) != 0,
                    // Tile 115 (geometry_2b) or tiles 99..103 (geometry_29) leaf cards.
                    Leaf = (kind == 115 && page == 0x99 && clut == 0x70C0) ||
                           (kind is >= 99 and <= 103 && page == 0x99 && clut == 0x7080),
                    Soil = kind == 115 && page == 0x99 && clut == 0x7140,
                };
                int row = cell / atlasColumns, column = cell % atlasColumns;
                u[0] = (int)(uv0 & 255); u[1] = (int)(uv1 & 255); u[2] = (int)((attr >> 16) & 255); u[3] = (int)(info & 255);
                v[0] = (int)((uv0 >> 8) & 255); v[1] = (int)((uv1 >> 8) & 255); v[2] = (int)((attr >> 24) & 255); v[3] = (int)((info >> 8) & 255);
                // Texel centres. Most faces span 0..31 (inclusive). Many span 32 (0..32): the PS1 fill
                // rule never drew that last row/column, which belongs to the next tile in VRAM; drawn
                // here it showed a one-texel line of the neighbouring texture (the visible seams).
                // Spans that are a multiple of 8 are therefore mapped as exclusive at their maximum.
                int minU = Mathf.Min(Mathf.Min(u[0], u[1]), Mathf.Min(u[2], u[3])), maxU = Mathf.Max(Mathf.Max(u[0], u[1]), Mathf.Max(u[2], u[3]));
                int minV = Mathf.Min(Mathf.Min(v[0], v[1]), Mathf.Min(v[2], v[3])), maxV = Mathf.Max(Mathf.Max(v[0], v[1]), Mathf.Max(v[2], v[3]));
                face.Animated = scrollWater && (page & 0x1F) == 0x19 && minU >= 96 && maxV < 64;
                bool exclusiveU = maxU > minU && (maxU - minU) % 8 == 0;
                bool exclusiveV = maxV > minV && (maxV - minV) % 8 == 0;
                int originX = column * 256, originY = row * 256;
                if (_retailFacesPack != null)
                {
                    atlasWidth = _retailFacesPack.Width; atlasHeight = _retailFacesPack.Height;
                    int right = exclusiveU ? maxU - 1 : maxU, bottom = exclusiveV ? maxV - 1 : maxV;
                    // Scrolling water has its own strip and is not in the packed sheet.
                    if (!_retailFacesPack.TryPlace(ref originX, ref originY, minU, minV, right, bottom) && !face.Animated)
                    {
                        Debug.LogWarning($"Tower tile sheet '{set}' has no texels for tile {kind}: run Tools/pack_tower_tiles.py.");
                        continue;
                    }
                }
                Vector2 Uv(int corner)
                {
                    float fu = u[corner] + (exclusiveU && u[corner] == maxU ? -0.5f : 0.5f);
                    float fv = v[corner] + (exclusiveV && v[corner] == maxV ? -0.5f : 0.5f);
                    return new Vector2((originX + fu) / atlasWidth, 1f - (originY + fv) / atlasHeight);
                }
                Vector2 Water(int corner) => new((u[corner] - 96 + 0.5f) / 32f, -(v[corner] + 0.5f) / 32f);
                face.Uv0 = Uv(0); face.Uv1 = Uv(1); face.Uv2 = Uv(2); face.Uv3 = Uv(3);
                face.Water0 = Water(0); face.Water1 = Water(1); face.Water2 = Water(2); face.Water3 = Water(3);
                float rectU0 = (originX + minU + 0.5f) / atlasWidth;
                float rectU1 = (originX + maxU + (exclusiveU ? -0.5f : 0.5f)) / atlasWidth;
                float rectV0 = 1f - (originY + minV + 0.5f) / atlasHeight;
                float rectV1 = 1f - (originY + maxV + (exclusiveV ? -0.5f : 0.5f)) / atlasHeight;
                face.Rect = new Vector4(Mathf.Min(rectU0, rectU1), Mathf.Min(rectV0, rectV1), Mathf.Max(rectU0, rectU1), Mathf.Max(rectV0, rectV1));
                face.Normal = new Vector3(face.Nx, -face.Nz, face.Ny) / 4096f;
                face.UnitNormal = face.Normal.normalized;
                float light = 0.62f + 0.38f * Mathf.Max(0f, Vector3.Dot(face.UnitNormal, RetailLight));
                byte shade = (byte)Mathf.Clamp(Mathf.RoundToInt(light * 255f), 0, 255);
                face.Color = new Color32(shade, shade, shade, 255);
                _retailFaceScratch.Add(face);
            }
            return _retailFaces[kind] = _retailFaceScratch.ToArray();
        }

        // Approximation of the GTE light the dungeon view installs: a key light from above and the camera side.
        private static readonly Vector3 RetailLight = new Vector3(0.35f, 0.85f, -0.4f).normalized;

        private readonly List<GameObject> _retailSurfaces = new();
        private readonly List<MeshFilter> _retailFilterScratch = new();

        private void BuildRetailFloorMeshes(bool includeBackdrop)
        {
            MarkSceneryMapsStale();
            foreach (var surface in _retailSurfaces)
            {
                if (!surface) continue;
                _retailFilterScratch.Clear();
                surface.GetComponentsInChildren(true, _retailFilterScratch);
                for (int i = 0; i < _retailFilterScratch.Count; i++)
                {
                    var filter = _retailFilterScratch[i];
                    if (!filter.sharedMesh) continue;
                    if (KeepSoftChunk(filter)) continue;
                    _ownedManagedFloorMeshes.Remove(filter.sharedMesh);
                    DestroyGenerated(filter.sharedMesh);
                    if (!filter.TryGetComponent<MeshCollider>(out var collider) || !collider.sharedMesh) continue;
                    _ownedManagedFloorMeshes.Remove(collider.sharedMesh);
                    DestroyGenerated(collider.sharedMesh);
                }
                surface.SetActive(false);
                RemoveGenerated(surface);
            }
            _retailFilterScratch.Clear();
            _retailSurfaces.Clear();
            _managedFloorMesh = _managedWallMesh = null;
            _wallOccluderRescan = 0; // same number of objects as before: the see-through scan would not notice them
            var retail = _towerFloorLayout.Retail;
            var geometry = retail.Geometry;
            string set = retail.TextureSet;
            ReleaseRetailSurfaceTextures(set);
            var naturalFoliage = RetailNaturalFoliageMaterial(set);
            var opaque = RetailTileMaterial(set, false);
            var translucent = RetailTileMaterial(set, true);
            if (!opaque)
            {
                Debug.LogWarning($"Retail tower textures '{set}' are missing; using the generated floor mesh.");
                return;
            }
            var combos = RetailAtlasCombos(set);
            RetailMeshBuffer glass = _retailGlass, plantSoil = _retailSoil;
            glass.Clear(); plantSoil.Clear();
            var water = _retailWater;
            foreach (var buffer in water.Values) buffer.Clear();
            BuildRetailFloorChunks(retail, set, combos, opaque, translucent, naturalFoliage);
            DropKeptSoftChunks();
            // Translucent faces keep their map order: it decides how they blend over each other.
            if (_retailOtherFaces)
                for (int y = 0; y < retail.SideLength; y++)
                    for (int x = 0; x < retail.SideLength; x++)
                        EmitRetailCell(retail, set, combos, x, y, null, translucent, naturalFoliage);
            BuildDeepForestWaterVisuals(retail, combos);
            if (plantSoil.Vertices.Count > 0)
                CreateRetailMeshObject("Redesigned plant soil and roots", plantSoil, naturalFoliage, collider: true);
            if (glass.Vertices.Count > 0)
                _managedWallMesh = CreateRetailMeshObject("Retail Tower Translucent", glass, translucent, collider: false);
            _retailWaterMaterials.Clear();
            foreach (var pair in water)
            {
                if (pair.Value.Vertices.Count == 0) continue; // buffer of an earlier floor
                var material = RetailWaterMaterial(set == DeepForestTextureSet ? "tiles_t2" : set, pair.Key) ?? translucent;
                if (!material) continue;
                CreateRetailMeshObject("Retail Tower Water", pair.Value, material, collider: false);
                _retailWaterMaterials.Add(material);
            }
            _towerCutawayMesh = null;
            _towerWallVertices = null;
            _towerCutawayFaces.Clear();
            BuildRetailBraziers(retail);
            BuildRetailNaturalFoliage(retail, naturalFoliage);
            BuildVolcanicLavaVisuals(retail);
            BuildCrystalSapphireVisuals(retail);
            if (includeBackdrop) BuildRetailBackdrop(retail);
        }

        // The solid floor is one mesh per block of 16 x 16 cells under a common parent. Only the blocks in view are drawn
        // (a 128 x 128 floor of the second tower has 135,000 vertices), and a cut plant or a Crack/Upheaval trap
        // rebuilds the blocks it touches instead of the whole floor.
        private const int RetailChunkCells = 16;
        private GameObject[] _retailChunks = Array.Empty<GameObject>();
        private int _retailChunkColumns;
        private bool _retailOtherFaces;
        private readonly HashSet<int> _dirtyRetailChunks = new();

        private void BuildRetailFloorChunks(RetailTowerFloor retail, string set, (ushort Page, ushort Clut)[] combos,
            Material opaque, Material translucent, Material naturalFoliage)
        {
            _managedFloorMesh = new GameObject("Retail Tower Floor");
            _managedFloorMesh.transform.SetParent(transform, true);
            _generated.Add(_managedFloorMesh);
            _retailSurfaces.Add(_managedFloorMesh);
            _retailChunkColumns = (retail.SideLength + RetailChunkCells - 1) / RetailChunkCells;
            _retailChunks = new GameObject[_retailChunkColumns * _retailChunkColumns];
            _retailOtherFaces = false;
            for (int i = 0; i < _retailChunks.Length; i++)
                BuildRetailFloorChunk(i, retail, set, combos, opaque, translucent, naturalFoliage);
        }

        private void BuildRetailFloorChunk(int chunk, RetailTowerFloor retail, string set, (ushort Page, ushort Clut)[] combos,
            Material opaque, Material translucent, Material naturalFoliage)
        {
            int left = chunk % _retailChunkColumns * RetailChunkCells, bottom = chunk / _retailChunkColumns * RetailChunkCells;
            int right = Mathf.Min(left + RetailChunkCells, retail.SideLength), top = Mathf.Min(bottom + RetailChunkCells, retail.SideLength);
            bool pools = set == DeepForestTextureSet;
            var solid = _retailSolid;
            solid.Clear();
            BeginSoftChunk(solid);
            for (int y = bottom; y < top; y++)
                for (int x = left; x < right; x++)
                {
                    EmitRetailCell(retail, set, combos, x, y, solid, translucent, naturalFoliage);
                    var cell = new Vector2Int(x, y);
                    if (pools && retail.ForestWaterCells.Contains(cell)) AppendDeepForestPool(retail, combos, cell, null, solid);
                    NoteSoftCell(retail, x, y, solid);
                }
            var instance = _retailChunks[chunk];
            var filter = instance ? instance.GetComponent<MeshFilter>() : null;
            var oldSharp = instance ? instance.GetComponent<MeshCollider>().sharedMesh : null; // its own when the edges are round
            if (filter && oldSharp == filter.sharedMesh) oldSharp = null;
            if (filter && filter.sharedMesh)
            {
                _softKeys.Remove(filter.sharedMesh);
                _ownedManagedFloorMeshes.Remove(filter.sharedMesh);
                DestroyGenerated(filter.sharedMesh);
            }
            if (solid.Vertices.Count == 0)
            {
                if (instance) instance.SetActive(false);
                return;
            }
            // The clicks and the see-through walls keep the original blocks.
            ulong key = SoftChunkKey(retail, set, left, bottom, right, top, solid);
            if (!TakeKeptSoftChunk(key, out var mesh, out var sharp))
            {
                sharp = SoftenRetailChunk(retail, set, combos, left, bottom, right, top, translucent, naturalFoliage, solid);
                mesh = RetailMeshFrom("Retail Tower Floor", sharp ? _retailSoft : solid);
                if (sharp) _softKeys[mesh] = key;
            }
            if (!instance)
            {
                _retailChunks[chunk] = instance = new GameObject("Retail Tower Floor block");
                instance.transform.SetParent(_managedFloorMesh.transform, false);
                filter = instance.AddComponent<MeshFilter>();
                var renderer = instance.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = opaque;
                ConfigureStaticMeshRenderer(renderer);
                instance.AddComponent<MeshCollider>();
            }
            instance.SetActive(true);
            filter.sharedMesh = mesh;
            var collider = instance.GetComponent<MeshCollider>();
            if (oldSharp)
            {
                _ownedManagedFloorMeshes.Remove(oldSharp);
                DestroyGenerated(oldSharp);
            }
            collider.sharedMesh = sharp ? sharp : mesh;
            if (Application.isPlaying && sharp && sharp.isReadable && instance.activeInHierarchy) sharp.UploadMeshData(true);
            // The collider has its own copy by now (Validation/Perf30/Collider.cs): free the one in RAM.
            if (Application.isPlaying && mesh.isReadable && instance.activeInHierarchy) mesh.UploadMeshData(true);
        }

        /// <summary>
        /// Rebuilds only the floor blocks around changed cells. False when something besides the solid floor depends on
        /// them (water, lava, ice, translucent faces, braziers, HD plants): the caller then rebuilds the whole floor.
        /// </summary>
        private bool TryRefreshRetailFloor(List<Vector2Int> changed, bool heights)
        {
            var retail = _towerFloorLayout?.Retail;
            if (retail == null || !_managedFloorMesh || _retailChunks.Length == 0 || _retailFacesSet != retail.TextureSet) return false;
            string set = retail.TextureSet;
            var opaque = RetailTileMaterial(set, false);
            if (!opaque) return false;
            var translucent = RetailTileMaterial(set, true);
            var naturalFoliage = RetailNaturalFoliageMaterial(set);
            var combos = RetailAtlasCombos(set);
            _dirtyRetailChunks.Clear();
            foreach (var cell in changed)
                // Hidden sides and edge shading look at the eight neighbours.
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cell.x + dx, y = cell.y + dy;
                        if (x < 0 || y < 0 || x >= retail.SideLength || y >= retail.SideLength) continue;
                        int index = retail.Index(x, y), kind = retail.Kind[index];
                        var here = new Vector2Int(x, y);
                        if (heights && (retail.VolcanicLavaCells.Contains(here) || retail.CrystalIceCells.Contains(here) ||
                            retail.ForestWaterCells.Contains(here) || (kind == 111 && set == "tiles_t2") ||
                            (naturalFoliage && retail.HasPlant(index)))) return false;
                        if (_retailOtherFaces && (heights || (dx == 0 && dy == 0)) && kind != 0 && kind < retail.Geometry.Count)
                            foreach (var face in RetailFacesOf(retail.Geometry, set, kind, combos))
                                if ((face.Animated || (naturalFoliage && face.Soil) || (face.Semi && translucent)) &&
                                    (heights || face.Leaf)) return false;
                        _dirtyRetailChunks.Add(x / RetailChunkCells + y / RetailChunkCells * _retailChunkColumns);
                    }
            foreach (int chunk in _dirtyRetailChunks)
                BuildRetailFloorChunk(chunk, retail, set, combos, opaque, translucent, naturalFoliage);
            _wallOccluderRescan = 0;
            MarkSceneryMapsStale();
            return true;
        }

        /// <summary>Adds a cell's solid faces to a buffer; with no buffer, its water, translucent and soil faces to theirs.</summary>
        private void EmitRetailCell(RetailTowerFloor retail, string set, (ushort Page, ushort Clut)[] combos, int x, int y,
            RetailMeshBuffer solid, Material translucent, Material naturalFoliage)
        {
            var geometry = retail.Geometry;
            int index = retail.Index(x, y);
            int kind = retail.Kind[index];
            if (kind == 0 || kind >= geometry.Count) return;
            int offset = retail.Value[index];
            var points = _retailPoints;
            var uvs = _retailUvs;
            var z = _retailFaceZ;
            var faces = RetailFacesOf(geometry, set, kind, combos);
            for (int f = 0; f < faces.Length; f++)
            {
                ref var face = ref faces[f];
                // Keep the pedestal and replace only the floating horizontal layers of the fire bowl.
                if (naturalFoliage && set == "tiles_t2" && kind == 111 && face.Z0 < 0) continue;
                // The lowest card on geometry_29 doubles as the ground under the HD obstacle.
                bool bed = naturalFoliage && face.Leaf && kind is >= 99 and <= 103 &&
                    retail.IsPlantBed(index) && face.Z0 == -96;
                if (face.Leaf && !bed && (naturalFoliage || (retail.IsPlantBed(index) && !retail.HasPlant(index)))) continue;
                bool soil = bed || (naturalFoliage && face.Soil);
                bool other = soil || face.Animated || (face.Semi && translucent);
                if (other && solid != null) { _retailOtherFaces = true; continue; }
                if (!other && solid == null) continue;
                z[0] = face.Z0 - offset; z[1] = face.Z1 - offset; z[2] = face.Z2 - offset; z[3] = face.Z3 - offset;
                if (RetailFaceHiddenByNeighbor(retail, x, y, face.Nx, face.Ny, face.Nz, z)) continue;
                points[0] = new Vector3(x - 0.5f + face.X0 * RetailUnit, -z[0] * RetailUnit, y - 0.5f + face.Y0 * RetailUnit);
                points[1] = new Vector3(x - 0.5f + face.X1 * RetailUnit, -z[1] * RetailUnit, y - 0.5f + face.Y1 * RetailUnit);
                points[2] = new Vector3(x - 0.5f + face.X2 * RetailUnit, -z[2] * RetailUnit, y - 0.5f + face.Y2 * RetailUnit);
                points[3] = new Vector3(x - 0.5f + face.X3 * RetailUnit, -z[3] * RetailUnit, y - 0.5f + face.Y3 * RetailUnit);
                if (soil)
                {
                    for (int c = 0; c < 4; c++)
                        uvs[c] = new Vector2(points[c].x - x - 2.5f, points[c].z - y + .5f);
                    AppendRetailQuad(_retailSoil, points, uvs, new Color32(255,255,255,255), face.Normal);
                    continue;
                }
                if (face.Animated)
                {
                    if (!_retailWater.TryGetValue(face.Clut, out var pool)) _retailWater[face.Clut] = pool = new RetailMeshBuffer();
                    uvs[0] = face.Water0; uvs[1] = face.Water1; uvs[2] = face.Water2; uvs[3] = face.Water3;
                    AppendRetailQuad(pool, points, uvs, face.Color, face.Normal);
                    continue;
                }
                uvs[0] = face.Uv0; uvs[1] = face.Uv1; uvs[2] = face.Uv2; uvs[3] = face.Uv3;
                int edges = RetailFaceEdgeMask(retail, points, face.UnitNormal);
                Vector4 floorRect = face.Rect;
                // Bit 8 travels separately from the eight edge bits in TEXCOORD2.w.
                if (kind is >= 19 and <= 38 && face.UnitNormal.y > .99f && AssetMode.IsReimagined &&
                    FloorPainting(set) == FloorLook.Continuous)
                {
                    edges |= 256;
                    // These floors alternate two paintings (of different brightness on the ice). Project one island across both.
                    if (set is "tiles_v20" or "tiles_v07" or DeepForestTextureSet or VolcanicTextureSet)
                    {
                        foreach (var plain in RetailFacesOf(geometry, set, 19, combos))
                            if (plain.UnitNormal.y > .99f)
                            {
                                floorRect = plain.Rect;
                                break;
                            }
                    }
                }
                if (AssetMode.IsReimagined && kind is >= 19 and <= 38 && face.UnitNormal.y > .99f && FloorPainting(set) == FloorLook.TurnedTiles)
                    TurnFloorTile(uvs, face, x, y);
                KeepExact(points);
                DilateRetailFace(points);
                if (!other && !face.Leaf && (kind is >= 19 and <= 38 || Mathf.Abs(face.UnitNormal.y) < .3f) && AssetMode.IsReimagined)
                    edges |= RetailTintCorner;
                if (solid != null) solid.Undilated = _retailExact;
                AppendRetailQuad(solid ?? _retailGlass, points, uvs, face.Color, face.Normal, floorRect, edges);
                if (solid != null) solid.Undilated = null;
            }
            if (!naturalFoliage && solid != null && kind is >= 99 and <= 103 && retail.IsPlantBed(index) && !retail.HasPlant(index))
                AppendCutPlantNeighborFloor(retail, geometry, set, combos, x, y, index, solid);
        }

        private readonly int[] _retailFaceZ = new int[4];

        private static readonly Vector2Int[] CutPlantCardinalOffsets = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
        private static readonly Vector2Int[] CutPlantDiagonalOffsets = { new(1, 1), new(1, -1), new(-1, 1), new(-1, -1) };

        // geometry_29 plant beds (kinds 99..103) only have leaf cards on top and no soil quad.
        // When cut, cap the cell with the flat top face of the best matching neighbouring floor tile.
        private void AppendCutPlantNeighborFloor(RetailTowerFloor retail, RetailTowerGeometry geometry, string set,
            (ushort Page, ushort Clut)[] combos, int x, int y, int index, RetailMeshBuffer solid)
        {
            int baseValue = retail.PlantBaseValue(index);
            if (!TryFindCutPlantFloorFace(retail, geometry, set, combos, x, y, baseValue, CutPlantCardinalOffsets, false, out var floorFace) &&
                !TryFindCutPlantFloorFace(retail, geometry, set, combos, x, y, baseValue, CutPlantDiagonalOffsets, false, out floorFace) &&
                !TryFindCutPlantFloorFace(retail, geometry, set, combos, x, y, baseValue, CutPlantCardinalOffsets, true, out floorFace) &&
                !TryFindCutPlantFloorFace(retail, geometry, set, combos, x, y, baseValue, CutPlantDiagonalOffsets, true, out floorFace))
                return;

            float topY = baseValue * RetailUnit;
            var points = _retailPoints;
            var uvs = _retailUvs;
            points[0] = new Vector3(x - 0.5f + floorFace.X0 * RetailUnit, topY, y - 0.5f + floorFace.Y0 * RetailUnit);
            points[1] = new Vector3(x - 0.5f + floorFace.X1 * RetailUnit, topY, y - 0.5f + floorFace.Y1 * RetailUnit);
            points[2] = new Vector3(x - 0.5f + floorFace.X2 * RetailUnit, topY, y - 0.5f + floorFace.Y2 * RetailUnit);
            points[3] = new Vector3(x - 0.5f + floorFace.X3 * RetailUnit, topY, y - 0.5f + floorFace.Y3 * RetailUnit);
            uvs[0] = floorFace.Uv0; uvs[1] = floorFace.Uv1; uvs[2] = floorFace.Uv2; uvs[3] = floorFace.Uv3;
            int edges = RetailFaceEdgeMask(retail, points, floorFace.UnitNormal);
            KeepExact(points);
            DilateRetailFace(points);
            if (AssetMode.IsReimagined)
            {
                edges |= RetailTintCorner;
                if (FloorPainting(set) == FloorLook.Continuous && floorFace.UnitNormal.y > .99f) edges |= 256;
                else if (FloorPainting(set) == FloorLook.TurnedTiles) TurnFloorTile(uvs, floorFace, x, y);
            }
            solid.Undilated = _retailExact;
            AppendRetailQuad(solid, points, uvs, floorFace.Color, floorFace.Normal, floorFace.Rect, edges);
            solid.Undilated = null;
        }

        private bool TryFindCutPlantFloorFace(RetailTowerFloor retail, RetailTowerGeometry geometry, string set,
            (ushort Page, ushort Clut)[] combos, int x, int y, int baseValue, Vector2Int[] offsets,
            bool allowHazardNeighbor, out RetailFace bestFace)
        {
            bestFace = default;
            bool found = false;
            int bestDiff = int.MaxValue;
            for (int i = 0; i < offsets.Length; i++)
            {
                int nx = x + offsets[i].x, ny = y + offsets[i].y;
                if (nx < 0 || ny < 0 || nx >= retail.SideLength || ny >= retail.SideLength) continue;
                int ni = retail.Index(nx, ny);
                int nKind = retail.Kind[ni];
                if (nKind == 0 || nKind >= geometry.Count || nKind is >= 79 and <= 98 || retail.IsPlantBed(ni)) continue;
                if (!allowHazardNeighbor)
                {
                    var nc = new Vector2Int(nx, ny);
                    if (retail.VolcanicLavaCells.Contains(nc) || retail.CrystalIceCells.Contains(nc) ||
                        retail.ForestWaterCells.Contains(nc)) continue;
                }
                int diff = Mathf.Abs(retail.GroundHeight(nx, ny) - baseValue);
                if (found && diff >= bestDiff) continue;
                var faces = RetailFacesOf(geometry, set, nKind, combos);
                int bestFaceDiff = int.MaxValue;
                bool pickedFace = false;
                RetailFace candidate = default;
                int nOffset = retail.Value[ni];
                for (int f = 0; f < faces.Length; f++)
                {
                    ref var face = ref faces[f];
                    if (face.Animated || face.Leaf || face.Soil || face.Semi || face.UnitNormal.y <= 0.9f) continue;
                    if (face.Z0 != face.Z1 || face.Z1 != face.Z2 || face.Z2 != face.Z3) continue;
                    if (face.Rect.z <= face.Rect.x || face.Rect.w <= face.Rect.y) continue;
                    int minX = Mathf.Min(Mathf.Min(face.X0, face.X1), Mathf.Min(face.X2, face.X3));
                    int maxX = Mathf.Max(Mathf.Max(face.X0, face.X1), Mathf.Max(face.X2, face.X3));
                    int minY = Mathf.Min(Mathf.Min(face.Y0, face.Y1), Mathf.Min(face.Y2, face.Y3));
                    int maxY = Mathf.Max(Mathf.Max(face.Y0, face.Y1), Mathf.Max(face.Y2, face.Y3));
                    if (minX != 0 || maxX != 64 || minY != 0 || maxY != 64) continue;
                    int faceDiff = Mathf.Abs((nOffset - face.Z0) - baseValue);
                    if (pickedFace && faceDiff >= bestFaceDiff) continue;
                    bestFaceDiff = faceDiff;
                    candidate = face;
                    pickedFace = true;
                }
                if (!pickedFace) continue;
                bestFace = candidate;
                bestDiff = diff;
                found = true;
                if (diff == 0) return true;
            }
            return found;
        }

        // render_map_cell_mesh: axis-aligned side faces completely below the neighbouring cell's surface are skipped.
        private static bool RetailFaceHiddenByNeighbor(RetailTowerFloor retail, int x, int y, int nx, int ny, int nz, int[] z)
        {
            if (nz < 0 || (nx & 0x0FFF) != 0 || (ny & 0x0FFF) != 0 || (nx == 0 && ny == 0)) return false;
            int ox = x + Math.Sign(nx), oy = y + Math.Sign(ny);
            if (ox < 0 || oy < 0 || ox >= retail.SideLength || oy >= retail.SideLength) return false;
            int neighbor = retail.Index(ox, oy);
            // Empty cells have no surface to occlude this face. Their default height is zero, which
            // otherwise makes every wall extending below the zero plane look hidden at the floor edge.
            if (retail.Kind[neighbor] == 0) return false;
            int flags = retail.Flags[neighbor];
            if ((flags & 0xC1) != 0) return false;
            int limit = -retail.Value[neighbor];
            return z[0] >= limit && z[1] >= limit && z[2] >= limit && z[3] >= limit;
        }

        // Face-local coordinates of the PS1 quad corners (0 1 / 2 3); edges: v=0 (0-1), v=1 (2-3), u=0 (0-2), u=1 (1-3).
        private static readonly Vector2[] RetailCornerLocal = { new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f) };
        private static readonly int[] RetailEdgeA = { 0, 2, 0, 1 }, RetailEdgeB = { 1, 3, 2, 3 };

        /// <summary>
        /// Which face edges are convex (exposed block corners and wall tops: soft bevel highlight, bits 0..3)
        /// or concave (floor meeting a higher cell, wall feet: contact shadow, bits 4..7), for the tile shader.
        /// Top faces compare their height with the cell just beyond each edge (TowerGroundY, the same ground
        /// the actors stand on); walls mark their upper edge convex and their lower edge concave.
        /// </summary>
        private int RetailFaceEdgeMask(RetailTowerFloor retail, Vector3[] points, Vector3 normal)
        {
            const float step = 0.12f;
            var center = (points[0] + points[1] + points[2] + points[3]) * 0.25f;
            int mask = 0;
            bool top = normal.y > 0.7f, wall = Mathf.Abs(normal.y) < 0.35f;
            if (!top && !wall) return 0;
            for (int k = 0; k < 4; k++)
            {
                var a = points[RetailEdgeA[k]];
                var b = points[RetailEdgeB[k]];
                if ((a - b).sqrMagnitude < 1e-8f) continue;
                var mid = (a + b) * 0.5f;
                if (wall)
                {
                    if (Mathf.Abs(a.y - b.y) > 0.02f)
                    {
                        // Vertical edge: an outer corner when the cell beside the block (one step along
                        // the wall, one step back into the block row) is lower than the wall top.
                        var along = mid - center;
                        along.y = 0f;
                        if (along.sqrMagnitude < 1e-8f) continue;
                        var flat = new Vector3(normal.x, 0f, normal.z);
                        var side = mid + along.normalized * 0.3f - (flat.sqrMagnitude > 1e-6f ? flat.normalized * 0.3f : Vector3.zero);
                        var sideCell = new Vector2Int(Mathf.RoundToInt(side.x), Mathf.RoundToInt(side.z));
                        float wallTop = Mathf.Max(Mathf.Max(points[0].y, points[1].y), Mathf.Max(points[2].y, points[3].y));
                        if (sideCell.x < 0 || sideCell.y < 0 || sideCell.x >= retail.SideLength || sideCell.y >= retail.SideLength ||
                            wallTop - TowerGroundY(sideCell) > step)
                            mask |= 1 << k;
                        continue;
                    }
                    if (mid.y > center.y + 0.01f) mask |= 1 << k;
                    else if (mid.y < center.y - 0.01f) mask |= 1 << (k + 4);
                    continue;
                }
                var outward = mid - center;
                outward.y = 0f;
                if (outward.sqrMagnitude < 1e-8f) continue;
                var probe = mid + outward.normalized * 0.3f;
                var cell = new Vector2Int(Mathf.RoundToInt(probe.x), Mathf.RoundToInt(probe.z));
                if (cell.x < 0 || cell.y < 0 || cell.x >= retail.SideLength || cell.y >= retail.SideLength)
                {
                    mask |= 1 << k;
                    continue;
                }
                float ground = TowerGroundY(cell);
                if (mid.y - ground > step) mask |= 1 << k;
                else if (ground - mid.y > step) mask |= 1 << (k + 4);
            }
            return mask;
        }

        // Grows the quad 2 mm around its centre: closes the hairline cracks (T-junctions, float rounding)
        // between neighbouring tiles, through which the backdrop showed as thin seams.
        private static void DilateRetailFace(Vector3[] points)
        {
            const float grow = 0.002f;
            var center = (points[0] + points[1] + points[2] + points[3]) * 0.25f;
            for (int c = 0; c < 4; c++)
            {
                var away = points[c] - center;
                float length = away.magnitude;
                if (length > 1e-5f) points[c] += away * (grow / length);
            }
        }

        private static void AppendRetailQuad(RetailMeshBuffer buffer, Vector3[] points, Vector2[] uvs, Color32 color, Vector3 normal,
            Vector4 rect = default, int edges = 0)
        {
            // PS1 quads are drawn as (0, 1, 2) and (1, 3, 2); wind each so its front faces along the face normal.
            AppendRetailTriangle(buffer, points, uvs, color, normal, rect, edges, 0, 1, 2);
            if (points[3] != points[2] && points[3] != points[1])
                AppendRetailTriangle(buffer, points, uvs, color, normal, rect, edges, 1, 3, 2);
        }

        private static void AppendRetailTriangle(RetailMeshBuffer buffer, Vector3[] points, Vector2[] uvs, Color32 color,
            Vector3 normal, Vector4 rect, int edges, int a, int b, int c)
        {
            var cross = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            if (cross.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(cross, normal) < 0f) (b, c) = (c, b);
            int start = buffer.Vertices.Count;
            AddRetailCorner(buffer, points, uvs, color, rect, edges, a);
            AddRetailCorner(buffer, points, uvs, color, rect, edges, b);
            AddRetailCorner(buffer, points, uvs, color, rect, edges, c);
            buffer.Indices.Add(start); buffer.Indices.Add(start + 1); buffer.Indices.Add(start + 2);
        }

        // CPU-only flag above the edge and projection bits. Shared corners keep the same tint across chunks.
        private const int RetailTintCorner = 512;

        private static Color32 RetailStoneTint(Vector3 p, Color32 color)
        {
            uint h = unchecked((uint)(Mathf.RoundToInt(p.x * 2f) * 73856093 ^
                Mathf.RoundToInt(p.y * 2f) * 19349663 ^ Mathf.RoundToInt(p.z * 2f) * 83492791));
            h = unchecked((h ^ (h >> 16)) * 0x7feb352du);
            h ^= h >> 15;
            float light = .94f + (h & 255) * (.12f / 255f);
            float warmth = ((h >> 8 & 255) - 127.5f) * (.05f / 255f);
            static byte Tint(byte channel, float scale) => (byte)Mathf.Min(255, Mathf.RoundToInt(channel * scale));
            return new Color32(Tint(color.r, light + warmth), Tint(color.g, light), Tint(color.b, light - warmth), color.a);
        }

        private static void AddRetailCorner(RetailMeshBuffer buffer, Vector3[] points, Vector2[] uvs, Color32 color,
            Vector4 rect, int edges, int corner)
        {
            buffer.Vertices.Add(points[corner]);
            buffer.Exact?.Add(buffer.Undilated != null ? buffer.Undilated[corner] : points[corner]);
            buffer.Uvs.Add(uvs[corner]);
            buffer.Colors.Add((edges & RetailTintCorner) != 0 ? RetailStoneTint(points[corner], color) : color);
            buffer.Rects.Add(rect);
            var local = RetailCornerLocal[corner];
            buffer.Locals.Add(new Vector4(local.x, local.y, edges & 255, (edges & 256) != 0 ? 1f : 0f));
        }

        private Mesh RetailMeshFrom(string objectName, RetailMeshBuffer buffer)
        {
            var mesh = new Mesh { name = objectName, indexFormat = buffer.Vertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(buffer.Vertices);
            mesh.SetUVs(0, buffer.Uvs);
            if (buffer.Rects.Count == buffer.Vertices.Count)
            {
                mesh.SetUVs(1, buffer.Rects);
                mesh.SetUVs(2, buffer.Locals);
            }
            mesh.SetColors(buffer.Colors);
            mesh.SetTriangles(buffer.Indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedManagedFloorMeshes.Add(mesh);
            return mesh;
        }

        private GameObject CreateRetailMeshObject(string objectName, RetailMeshBuffer buffer, Material material, bool collider)
        {
            var mesh = RetailMeshFrom(objectName, buffer);
            var instance = new GameObject(objectName);
            instance.transform.SetParent(transform, true);
            instance.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = instance.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
            if (collider) instance.AddComponent<MeshCollider>().sharedMesh = mesh;
            _generated.Add(instance);
            _retailSurfaces.Add(instance);
            return instance;
        }

        // update_wrapped_texture_scroll: the water band (VRAM 0x270,0x140+offset) moves `step` rows per 30 Hz frame.
        private Material RetailWaterMaterial(string set, int clut)
        {
            string key = $"water_{set}_{clut:x4}";
            if (_retailTileMaterials.TryGetValue(key, out var material) && material) return material;
            var texture = AssetMode.Load<Texture2D>("Tower/Retail/" + key);
            var shader = RetailShader("RetailTowerTranslucent");
            if (!texture || !shader) return null;
            texture.filterMode = texture.width > 32 ? FilterMode.Bilinear : FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Repeat;
            material = new Material(shader) { name = "Retail tower " + key, mainTexture = texture };
            material.SetFloat("_IsWater", 1f); // ripples, foam and (Reimagined) refraction: AzureWater.hlsl
            _retailTileMaterials[key] = material;
            return material;
        }

        private void UpdateRetailWater()
        {
            if (_retailWaterMaterials.Count == 0) return;
            _retailWaterClock += Time.deltaTime * RetailFrameRate;
            bool changed = false;
            while (_retailWaterClock >= 1f)
            {
                _retailWaterClock -= 1f;
                _retailWaterOffset = (_retailWaterOffset - 2) & 0x1F;
                changed = true;
            }
            if (!changed) return;
            var offset = new Vector2(0f, -_retailWaterOffset / 32f);
            foreach (var material in _retailWaterMaterials)
                if (material) material.mainTextureOffset = offset;
        }

        // ---------------------------------------------------------------- backdrop
        private void BuildRetailBackdrop(RetailTowerFloor retail) =>
            BuildRetailBackdrop(retail.BackdropPackage, retail.BackdropSpeed);

        private bool BuildRetailBackdrop(int package, int speed)
        {
            var shader = RetailShader("RetailTowerBackdrop");
            if (!shader) return false;
            var texture = LoadRetailBackdrop(package);
            if (!texture) return false;
            if (_retailBackdropMaterial) DestroyGenerated(_retailBackdropMaterial);
            _retailBackdropMaterial = new Material(shader) { name = "Retail tower backdrop", mainTexture = texture };
            // Last of the opaque pass instead of first: it sits on the far plane, so only the pixels that no tile
            // covered are painted, not the whole window under the floor.
            _retailBackdropMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            _retailBackdropPackage = package;
            _retailBackdropSpeed = speed;
            _retailBackdropMode = InSecondTower ? 2 : 0;
            _retailBackdropTicks = 0;
            _retailBackdropClock = 0f;
            _retailBackdropTurn = 0f;
            _retailBackdropScroll = 0f;
            _retailBackdropMesh = new Mesh { name = "Retail tower backdrop" };
            _retailBackdropMesh.MarkDynamic();
            _ownedManagedFloorMeshes.Add(_retailBackdropMesh);
            var backdrop = new GameObject("Retail tower backdrop");
            backdrop.transform.SetParent(transform, false);
            backdrop.AddComponent<MeshFilter>().sharedMesh = _retailBackdropMesh;
            var renderer = backdrop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _retailBackdropMaterial;
            ConfigureStaticMeshRenderer(renderer);
            _generated.Add(backdrop);
            _towerBackdrop = backdrop.transform;
            RebuildRetailBackdrop();
            return true;
        }

        private static Texture2D LoadRetailBackdrop(int package)
        {
            // Floors outside the retail table use the first random-floor backdrop.
            var texture = AssetMode.Load<Texture2D>($"Tower/Retail/backdrop_{package:00}");
            if (!texture) texture = AssetMode.Load<Texture2D>("Tower/Retail/backdrop_03");
            if (texture && texture.width <= 128)
            {
                texture.filterMode = AssetMode.IsReimagined ? FilterMode.Bilinear : FilterMode.Point;
                texture.wrapMode = AssetMode.IsReimagined ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;
            }
            return texture;
        }

        /// <summary>Classic/Reimagined changed inside the tower: other picture, other mesh.</summary>
        private void RefreshRetailBackdropStyle()
        {
            if (!_retailBackdropMaterial || !_retailBackdropMesh || !_towerBackdrop || _area != Area.Tower) return;
            var texture = LoadRetailBackdrop(_retailBackdropPackage);
            if (!texture) return;
            _retailBackdropMaterial.mainTexture = texture;
            _retailBackdropMaterial.mainTextureOffset = Vector2.zero;
            _towerBackdrop.localRotation = Quaternion.identity;
            _retailBackdropTurn = _retailBackdropScroll = 0f;
            _retailBackdropTopologyMesh = null;
            RebuildRetailBackdrop();
        }

        /// <summary>
        /// Reimagined: the retail cylinder (same radius, height, shading and picture scale) with continuous texture
        /// coordinates, so it turns smoothly every frame and never has to be rebuilt. The HD pictures do not close at
        /// their edges and are repeated mirrored (import setting), which leaves no seam.
        /// </summary>
        private void BuildReimaginedBackdropMesh()
        {
            const int segments = RetailBackdropSegments * 2;
            var vertices = _retailBackdropVertices; vertices.Clear();
            var uvs = _retailBackdropUvs; uvs.Clear();
            var colors = _retailBackdropColors; colors.Clear();
            var indices = _retailBackdropIndices; indices.Clear();
            const float radius = RetailBackdropRadius * RetailUnit;
            for (int ring = 0; ring <= RetailBackdropStrips; ring++)
            {
                // Retail strip edges: -0x5400 + 0xE00 per strip, +0x4000 of the object, y down; 16 shades per strip.
                float y = (0x5400 - 0x4000 - RetailStripHeight * ring) * RetailUnit;
                byte shade = (byte)Mathf.Min(255, Mathf.Clamp(0xE0 - ring * 16, 0, 0x80) * 2);
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                    // One picture covers two retail segments across and two strips down.
                    uvs.Add(new Vector2(i * (RetailBackdropSegments / 2) / (float)segments, ring * -0.5f));
                    colors.Add(new Color32(shade, shade, shade, 255));
                    if (ring == RetailBackdropStrips || i == segments) continue;
                    int start = ring * (segments + 1) + i, below = start + segments + 1;
                    indices.Add(start); indices.Add(start + 1); indices.Add(below + 1);
                    indices.Add(start); indices.Add(below + 1); indices.Add(below);
                }
            }
            _retailBackdropMesh.Clear();
            _retailBackdropMesh.SetVertices(vertices);
            _retailBackdropMesh.SetUVs(0, uvs);
            _retailBackdropMesh.SetColors(colors);
            _retailBackdropMesh.SetTriangles(indices, 0, false);
            _retailBackdropMesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 4f);
            _retailBackdropTopologyMesh = null;
        }

        /// <summary>
        /// project_depth_strips_and_quads: 14 strips of 0xE00 units on a radius 6*4096 cylinder, two 32 px quads per
        /// 0x80 angle step; texture columns alternate per step, rows per strip; strips darken with depth.
        /// Native radius/height are preserved; the background shader bypasses the world far clip.
        /// </summary>
        private void RebuildRetailBackdrop()
        {
            if (!_retailBackdropMesh) return;
            if (AssetMode.IsReimagined)
            {
                BuildReimaginedBackdropMesh();
                return;
            }
            const float scale = RetailUnit;
            // +0x06 is angular phase, +0x08 is vertical phase. Normal modes
            // update only the angle; mode 2 scrolls vertically by 0x40 per tick.
            int verticalPhase = _retailBackdropMode == 2 ? (_retailBackdropTicks % 112) * 0x40 : 0;
            int phase = verticalPhase;
            bool shadeOffset = verticalPhase >= 0xE00;
            // Mode 2 rebuilds at 30 Hz: reuse the lists, and keep UVs/indices (which never
            // change) on the mesh after the first build. Only positions and shades move.
            bool topology = _retailBackdropTopologyMesh != _retailBackdropMesh;
            var vertices = _retailBackdropVertices; vertices.Clear();
            var uvs = _retailBackdropUvs; uvs.Clear();
            var colors = _retailBackdropColors; colors.Clear();
            var indices = _retailBackdropIndices; indices.Clear();
            float radius = RetailBackdropRadius * scale;
            for (int strip = 0; strip < RetailBackdropStrips; strip++)
            {
                int top = (short)(phase - 0x6200 + RetailStripHeight * (strip + 1));
                int bottom = (short)(phase - 0x5400 + RetailStripHeight * (strip + 1));
                int shadeHeight = (short)(verticalPhase - 0x6200 + RetailStripHeight * (strip + 1));
                int depth = shadeHeight % RetailStripHeight / 256 + (shadeOffset ? 16 : 0);
                int shadeTop = Mathf.Clamp(0xE0 - (depth + (strip << 4)), 0, 0x80);
                int shadeBottom = Mathf.Clamp(0xE0 - (depth + (strip << 4)) - 0x10, 0, 0x80);
                byte topByte = (byte)Mathf.Min(255, shadeTop * 2), bottomByte = (byte)Mathf.Min(255, shadeBottom * 2);
                // The object's +0x4000 height is a transform, not part of the
                // signed 16-bit strip coordinates (adding before casting wraps).
                float yTop = -(top + 0x4000) * scale, yBottom = -(bottom + 0x4000) * scale;
                float v0 = (strip & 1) * 64, v1 = v0 + 64;
                for (int segment = 0; segment < RetailBackdropSegments; segment++)
                {
                    int textureIndex = segment & 1;
                    for (int half = 0; half < 2; half++)
                    {
                        float a0 = (segment * 2 + half) * Mathf.PI * 2f / (RetailBackdropSegments * 2);
                        float a1 = (segment * 2 + half + 1) * Mathf.PI * 2f / (RetailBackdropSegments * 2);
                        float u0 = textureIndex * 64 + half * 32, u1 = u0 + 32;
                        int start = vertices.Count;
                        vertices.Add(new Vector3(Mathf.Cos(a0) * radius, yTop, Mathf.Sin(a0) * radius));
                        vertices.Add(new Vector3(Mathf.Cos(a1) * radius, yTop, Mathf.Sin(a1) * radius));
                        vertices.Add(new Vector3(Mathf.Cos(a1) * radius, yBottom, Mathf.Sin(a1) * radius));
                        vertices.Add(new Vector3(Mathf.Cos(a0) * radius, yBottom, Mathf.Sin(a0) * radius));
                        if (topology)
                        {
                            uvs.Add(new Vector2((u0 + 0.5f) / 128f, 1f - (v0 + 0.5f) / 128f));
                            uvs.Add(new Vector2((u1 - 0.5f) / 128f, 1f - (v0 + 0.5f) / 128f));
                            uvs.Add(new Vector2((u1 - 0.5f) / 128f, 1f - (v1 - 0.5f) / 128f));
                            uvs.Add(new Vector2((u0 + 0.5f) / 128f, 1f - (v1 - 0.5f) / 128f));
                        }
                        colors.Add(new Color32(topByte, topByte, topByte, 255));
                        colors.Add(new Color32(topByte, topByte, topByte, 255));
                        colors.Add(new Color32(bottomByte, bottomByte, bottomByte, 255));
                        colors.Add(new Color32(bottomByte, bottomByte, bottomByte, 255));
                        if (topology)
                        {
                            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
                        }
                    }
                }
            }
            if (topology)
            {
                _retailBackdropMesh.Clear();
                _retailBackdropMesh.SetVertices(vertices);
                _retailBackdropMesh.SetUVs(0, uvs);
                _retailBackdropMesh.SetColors(colors);
                _retailBackdropMesh.SetTriangles(indices, 0, false);
                _retailBackdropTopologyMesh = _retailBackdropMesh;
            }
            else
            {
                // Same vertex count every rebuild: overwrite in place, no Clear().
                _retailBackdropMesh.SetVertices(vertices);
                _retailBackdropMesh.SetColors(colors);
            }
            _retailBackdropMesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 4f);
        }

        // Native angular units are 1/4096 turn. Only the low byte is read by
        // process_circular_segments, matching the texture's two-segment repeat.
        private void UpdateRetailBackdrop()
        {
            if (!_towerBackdrop || !_retailBackdropMesh) return;
            AdvanceRetailBackdrop(Time.deltaTime);
        }

        private void AdvanceRetailBackdrop(float deltaTime)
        {
            if (AssetMode.IsReimagined)
            {
                // The retail speeds, but moved every frame instead of 30 times a second.
                float elapsed = Mathf.Max(0f, deltaTime) * RetailFrameRate;
                if (_retailBackdropMode == 2)
                {
                    // Second tower: the wall slides down 0x40 per tick; the shades stay where they are.
                    // Two picture heights = one mirrored repeat.
                    _retailBackdropScroll = Mathf.Repeat(_retailBackdropScroll + elapsed * 0x40 / (2f * RetailStripHeight), 2f);
                    _retailBackdropMaterial.mainTextureOffset = new Vector2(0f, _retailBackdropScroll);
                }
                else
                {
                    _retailBackdropTurn = Mathf.Repeat(_retailBackdropTurn + elapsed * _retailBackdropSpeed * (360f / 4096f), 360f);
                    _towerBackdrop.localRotation = Quaternion.Euler(0f, _retailBackdropTurn, 0f);
                }
                return;
            }
            _retailBackdropClock += Mathf.Max(0f, deltaTime) * RetailFrameRate;
            int ticks = Mathf.FloorToInt(_retailBackdropClock);
            if (ticks == 0) return;
            _retailBackdropClock -= ticks;
            _retailBackdropTicks = (_retailBackdropTicks + ticks) % (128 * 112);
            // Keep the native world origin. Following the camera removed retail parallax.
            _towerBackdrop.localPosition = Vector3.zero;
            float angle = _retailBackdropMode == 2 ? 0f :
                ((_retailBackdropTicks * _retailBackdropSpeed) & 0xFF) * (360f / 4096f);
            _towerBackdrop.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (_retailBackdropMode == 2) RebuildRetailBackdrop();
        }
    }
}
