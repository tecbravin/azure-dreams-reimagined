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
        private Texture2D _fractalBackdropTexture;
        private static readonly int FractalFlow = Shader.PropertyToID("_FractalFlow");
        private static readonly int FractalShape = Shader.PropertyToID("_FractalShape");
        private static readonly int FractalDeep = Shader.PropertyToID("_FractalDeep");
        private static readonly int FractalMiddle = Shader.PropertyToID("_FractalMiddle");
        private static readonly int FractalHigh = Shader.PropertyToID("_FractalHigh");
        private static readonly int FractalInterior = Shader.PropertyToID("_FractalInterior");
        private static readonly int FractalAccent = Shader.PropertyToID("_FractalAccent");
        private static readonly int FractalPatternId = Shader.PropertyToID("_FractalPattern");
        // (power, c.x, c.y, base zoom) + the view centre: filament-rich Julia sets (spirals, dendrites;
        // quadratic and cubic) chosen by rendering candidates offline, each centred on its most
        // filament-rich point (an offline search over centres scoring filaments against empty sky and
        // solid interior). Centred on 0,0 several sets filled the magnified screen with a flat colour,
        // which looked like no fractal at all. Sets that stayed sparse were left out.
        private static readonly (Vector4 Shape, Vector2 Centre)[] FractalPatterns =
        {
            (new(2, -0.8f, 0.156f, 2.3f), new(-0.1f, 0f)), (new(2, -0.4f, 0.6f, 2.3f), new(-0.2f, 0.2f)),
            (new(2, -0.70176f, -0.3842f, 2.3f), new(-0.2f, -0.1f)), (new(2, -0.835f, -0.2321f, 2.3f), new(-0.1f, -0.1f)),
            (new(2, 0.355f, 0.355f, 2.3f), new(0f, -0.4f)), (new(2, -0.54f, 0.54f, 2.3f), new(-0.3f, 0.2f)),
            (new(2, 0.37f, 0.1f, 2.3f), new(-0.1f, -0.5f)), (new(2, 0.285f, 0.013f, 2.0f), new(-0.3f, 0.5f)),
            (new(2, -0.0986f, -0.65186f, 2.4f), new(-0.2f, -0.3f)), (new(2, -0.12f, -0.77f, 2.4f), new(-0.4f, -0.6f)),
            (new(2, -0.194f, 0.6557f, 2.4f), new(0f, -0.1f)), (new(2, 0.3f, 0.5f, 2.3f), new(0f, 0f)),
            (new(2, -0.6f, 0.45f, 2.3f), new(-0.2f, 0.2f)), (new(2, -0.77f, 0.13f, 2.1f), new(-0.1f, 0.1f)),
            (new(3, -0.2f, 0.75f, 2.4f), new(0f, -0.2f)), (new(3, -0.4f, 0.62f, 2.4f), new(-0.5f, -0.4f)),
        };
        private Vector4 _fractalPattern = new(2, -0.8f, 0.156f, 2.3f);
        private Vector2 _fractalCentre = new(-0.1f, 0f);
        private Color _fractalDeep, _fractalMiddle, _fractalAccent, _fractalHigh, _fractalInterior;
        private GameObject _fractalScreen;
        private MeshRenderer _retailBackdropRenderer;
        private float _fractalTime;
        private float _fractalBackdropPhase;
        private int _retailBackdropPackage;
        private int _retailBackdropTicks;
        private float _retailBackdropClock;
        private float _fractalBackdropAngle;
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
            texture.filterMode = texture.width > 1024 ? FilterMode.Bilinear : FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            material = new Material(shader) { name = "Retail tower " + key, mainTexture = texture };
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
        }

        // Approximation of the GTE light the dungeon view installs: a key light from above and the camera side.
        private static readonly Vector3 RetailLight = new Vector3(0.35f, 0.85f, -0.4f).normalized;

        private readonly List<GameObject> _retailSurfaces = new();

        private void BuildRetailFloorMeshes(bool includeBackdrop)
        {
            foreach (var surface in _retailSurfaces)
            {
                if (!surface) continue;
                var filter = surface.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh)
                {
                    _ownedManagedFloorMeshes.Remove(filter.sharedMesh);
                    Destroy(filter.sharedMesh);
                }
                surface.SetActive(false);
                RemoveGenerated(surface);
            }
            _retailSurfaces.Clear();
            var retail = _towerFloorLayout.Retail;
            var geometry = retail.Geometry;
            string set = retail.TextureSet;
            var naturalFoliage = RetailNaturalFoliageMaterial(set);
            // The fixed Beldo track never calls create_wrapped_texture_scroll.
            // Its page 0x99 arena surfaces use their ordinary atlas UVs and flags.
            bool scrollWater = set != "tiles_t1";
            var opaque = RetailTileMaterial(set, false);
            var translucent = RetailTileMaterial(set, true);
            if (!opaque)
            {
                Debug.LogWarning($"Retail tower textures '{set}' are missing; using the generated floor mesh.");
                return;
            }
            var combos = RetailAtlasCombos(set);
            var lookup = new Dictionary<int, int>();
            for (int i = 0; i < combos.Length; i++) lookup[(combos[i].Page << 16) | combos[i].Clut] = i;
            int atlasColumns = 4;
            int atlasRows = Mathf.Max(1, (combos.Length + atlasColumns - 1) / atlasColumns);
            float atlasWidth = atlasColumns * 256f, atlasHeight = atlasRows * 256f;
            var solid = new RetailMeshBuffer();
            var glass = new RetailMeshBuffer();
            var plantSoil = new RetailMeshBuffer();
            var water = new Dictionary<int, RetailMeshBuffer>();
            var points = new Vector3[4];
            var uvs = new Vector2[4];
            var waterUvs = new Vector2[4];

            for (int y = 0; y < retail.SideLength; y++)
            for (int x = 0; x < retail.SideLength; x++)
            {
                int index = retail.Index(x, y);
                int kind = retail.Kind[index];
                if (kind == 0 || kind >= geometry.Count) continue;
                int offset = retail.Value[index];
                foreach (int pos in geometry.ReachableFaces(kind))
                {
                    uint uv0 = geometry.U32(pos + 8), uv1 = geometry.U32(pos + 12);
                    uint attr = geometry.U32(pos + 16), info = geometry.U32(pos + 20);
                    if ((uv0 >> 31) != 0 || uv1 == 0) continue;
                    // Tile 115's five leaf cards only. Its floor face and gameplay cell remain retail.
                    if (naturalFoliage && kind == 115 && (uv1 >> 16) == 0x99 &&
                        ((uv0 >> 16) & 0x7FFF) == 0x70C0) continue;
                    int normal = (int)(attr & 0xFFFF);
                    if (normal >= geometry.NormalCount) continue;
                    bool valid = true;
                    int lowest = int.MaxValue;
                    for (int c = 0; c < 4; c++)
                    {
                        int vertex = geometry.U16(pos + c * 2);
                        if (vertex >= geometry.VertexCount) { valid = false; break; }
                        int vx = geometry.Vertices[vertex * 3], vy = geometry.Vertices[vertex * 3 + 1];
                        int vz = geometry.Vertices[vertex * 3 + 2] - offset;
                        lowest = Math.Min(lowest, vz);
                        points[c] = new Vector3(x - 0.5f + vx * RetailUnit, -vz * RetailUnit, y - 0.5f + vy * RetailUnit);
                        _retailFaceZ[c] = vz;
                    }
                    if (!valid) continue;
                    int nx = geometry.Normals[normal * 3], ny = geometry.Normals[normal * 3 + 1], nz = geometry.Normals[normal * 3 + 2];
                    if (RetailFaceHiddenByNeighbor(retail, x, y, nx, ny, nz, _retailFaceZ)) continue;
                    int page = (int)(uv1 >> 16), clut = (int)(uv0 >> 16) & 0x7FFF;
                    if (!lookup.TryGetValue((page << 16) | clut, out int cell)) continue;
                    int row = cell / atlasColumns, column = cell % atlasColumns;
                    int[] u = { (int)(uv0 & 255), (int)(uv1 & 255), (int)((attr >> 16) & 255), (int)(info & 255) };
                    int[] v = { (int)((uv0 >> 8) & 255), (int)((uv1 >> 8) & 255), (int)((attr >> 24) & 255), (int)((info >> 8) & 255) };
                    bool semi = ((info >> 24) & 1) != 0;
                    bool animated = scrollWater && (page & 0x1F) == 0x19 && Mathf.Min(u[0], Mathf.Min(u[1], Mathf.Min(u[2], u[3]))) >= 96 &&
                        Mathf.Max(v[0], Mathf.Max(v[1], Mathf.Max(v[2], v[3]))) < 64;
                    // Texel centres. Most faces span 0..31 (inclusive). Many span 32 (0..32): the PS1 fill
                    // rule never drew that last row/column, which belongs to the next tile in VRAM; drawn
                    // here it showed a one-texel line of the neighbouring texture (the visible seams).
                    // Spans that are a multiple of 8 are therefore mapped as exclusive at their maximum.
                    int minU = Mathf.Min(Mathf.Min(u[0], u[1]), Mathf.Min(u[2], u[3])), maxU = Mathf.Max(Mathf.Max(u[0], u[1]), Mathf.Max(u[2], u[3]));
                    int minV = Mathf.Min(Mathf.Min(v[0], v[1]), Mathf.Min(v[2], v[3])), maxV = Mathf.Max(Mathf.Max(v[0], v[1]), Mathf.Max(v[2], v[3]));
                    bool exclusiveU = maxU > minU && (maxU - minU) % 8 == 0;
                    bool exclusiveV = maxV > minV && (maxV - minV) % 8 == 0;
                    for (int c = 0; c < 4; c++)
                    {
                        float fu = u[c] + (exclusiveU && u[c] == maxU ? -0.5f : 0.5f);
                        float fv = v[c] + (exclusiveV && v[c] == maxV ? -0.5f : 0.5f);
                        uvs[c] = new Vector2((column * 256 + fu) / atlasWidth, 1f - (row * 256 + fv) / atlasHeight);
                        waterUvs[c] = new Vector2((u[c] - 96 + 0.5f) / 32f, -(v[c] + 0.5f) / 32f);
                    }
                    float rectU0 = (column * 256 + minU + 0.5f) / atlasWidth;
                    float rectU1 = (column * 256 + maxU + (exclusiveU ? -0.5f : 0.5f)) / atlasWidth;
                    float rectV0 = 1f - (row * 256 + minV + 0.5f) / atlasHeight;
                    float rectV1 = 1f - (row * 256 + maxV + (exclusiveV ? -0.5f : 0.5f)) / atlasHeight;
                    var rect = new Vector4(Mathf.Min(rectU0, rectU1), Mathf.Min(rectV0, rectV1), Mathf.Max(rectU0, rectU1), Mathf.Max(rectV0, rectV1));
                    var faceNormal = new Vector3(nx, -nz, ny) / 4096f;
                    float light = 0.62f + 0.38f * Mathf.Max(0f, Vector3.Dot(faceNormal.normalized, RetailLight));
                    byte shade = (byte)Mathf.Clamp(Mathf.RoundToInt(light * 255f), 0, 255);
                    var color = new Color32(shade, shade, shade, 255);
                    if (naturalFoliage && kind == 115 && page == 0x99 && clut == 0x7140)
                    {
                        for (int c = 0; c < 4; c++)
                            uvs[c] = new Vector2(points[c].x - x - 2.5f, points[c].z - y + .5f);
                        AppendRetailQuad(plantSoil, points, uvs, new Color32(255,255,255,255), faceNormal);
                        continue;
                    }
                    RetailMeshBuffer target = solid;
                    if (animated)
                    {
                        if (!water.TryGetValue(clut, out target)) water[clut] = target = new RetailMeshBuffer();
                        AppendRetailQuad(target, points, waterUvs, color, faceNormal);
                        continue;
                    }
                    if (semi && translucent) target = glass;
                    int edges = RetailFaceEdgeMask(retail, points, faceNormal.normalized);
                    DilateRetailFace(points);
                    AppendRetailQuad(target, points, uvs, color, faceNormal, rect, edges);
                }
            }

            _managedFloorMesh = CreateRetailMeshObject("Retail Tower Floor", solid, opaque, collider: true);
            if (plantSoil.Vertices.Count > 0)
                CreateRetailMeshObject("Redesigned plant soil and roots", plantSoil, naturalFoliage, collider: true);
            if (glass.Vertices.Count > 0)
                _managedWallMesh = CreateRetailMeshObject("Retail Tower Translucent", glass, translucent, collider: false);
            _retailWaterMaterials.Clear();
            foreach (var pair in water)
            {
                var material = RetailWaterMaterial(set, pair.Key) ?? translucent;
                if (!material) continue;
                CreateRetailMeshObject("Retail Tower Water", pair.Value, material, collider: false);
                _retailWaterMaterials.Add(material);
            }
            _towerCutawayMesh = null;
            _towerWallVertices = null;
            _towerCutawayFaces.Clear();
            BuildRetailBraziers(retail);
            BuildRetailNaturalFoliage(retail, naturalFoliage);
            if (includeBackdrop) BuildRetailBackdrop(retail);
        }

        private readonly int[] _retailFaceZ = new int[4];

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

        private static void AddRetailCorner(RetailMeshBuffer buffer, Vector3[] points, Vector2[] uvs, Color32 color,
            Vector4 rect, int edges, int corner)
        {
            buffer.Vertices.Add(points[corner]);
            buffer.Uvs.Add(uvs[corner]);
            buffer.Colors.Add(color);
            buffer.Rects.Add(rect);
            var local = RetailCornerLocal[corner];
            buffer.Locals.Add(new Vector4(local.x, local.y, edges, 0f));
        }

        private GameObject CreateRetailMeshObject(string objectName, RetailMeshBuffer buffer, Material material, bool collider)
        {
            var mesh = new Mesh { name = objectName, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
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
            var instance = new GameObject(objectName);
            instance.transform.SetParent(transform, true);
            instance.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = instance.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            Texture2D texture = null;
            if (!AssetMode.IsReimagined)
            {
                texture = LoadClassicBackdrop(package);
                if (!texture) return false;
            }
            if (_retailBackdropMaterial) Destroy(_retailBackdropMaterial);
            _retailBackdropMaterial = new Material(shader) { name = "Retail tower backdrop", mainTexture = texture };
            _retailBackdropPackage = package;
            RefreshFractalBackdrop();
            _retailBackdropSpeed = speed;
            _retailBackdropMode = InSecondTower ? 2 : 0;
            _retailBackdropTicks = 0;
            _retailBackdropClock = 0f;
            _fractalBackdropAngle = 0f;
            _fractalBackdropPhase = 0f;
            _retailBackdropMesh = new Mesh { name = "Retail tower backdrop" };
            _retailBackdropMesh.MarkDynamic();
            _ownedManagedFloorMeshes.Add(_retailBackdropMesh);
            var backdrop = new GameObject("Retail tower backdrop");
            backdrop.transform.SetParent(transform, false);
            backdrop.AddComponent<MeshFilter>().sharedMesh = _retailBackdropMesh;
            var renderer = backdrop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _retailBackdropMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _retailBackdropRenderer = renderer;
            _generated.Add(backdrop);
            _towerBackdrop = backdrop.transform;
            ApplyFractalBackdropGeometry();
            RebuildRetailBackdrop();
            return true;
        }

        private static Texture2D LoadClassicBackdrop(int package)
        {
            // Floors outside the retail table use the first random-floor backdrop.
            var texture = AssetMode.Load<Texture2D>($"Tower/Retail/backdrop_{package:00}");
            if (!texture) texture = AssetMode.Load<Texture2D>("Tower/Retail/backdrop_03");
            if (texture)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            return texture;
        }

        private void ReleaseFractalBackdrop()
        {
            if (_fractalBackdropTexture) Destroy(_fractalBackdropTexture);
            _fractalBackdropTexture = null;
            ReleaseFractalScreenTexture();
        }

        private void RefreshFractalBackdrop()
        {
            if (!_retailBackdropMaterial || _area != Area.Tower) return;
            if (AssetMode.IsReimagined)
            {
                if (!_fractalBackdropTexture) _fractalBackdropTexture = CreateFractalBackdrop();
                _retailBackdropMaterial.mainTexture = _fractalBackdropTexture;
                if (_towerBackdrop) _towerBackdrop.localRotation = Quaternion.identity;
                UpdateFractalFlowMaterial();
                ApplyFractalBackdropGeometry();
                return;
            }

            _retailBackdropMaterial.SetVector(FractalFlow, Vector4.zero);
            if (!_retailBackdropMaterial.mainTexture || _retailBackdropMaterial.mainTexture == _fractalBackdropTexture)
                _retailBackdropMaterial.mainTexture = LoadClassicBackdrop(_retailBackdropPackage);
            ReleaseFractalBackdrop();
            ApplyFractalBackdropGeometry();
        }

        /// <summary>
        /// Reimagined fractal: a full-screen triangle (positions are clip space, see the backdrop shader)
        /// so the pattern fills every background pixel around and below the tower. Classic: the retail
        /// textured cylinder (project_depth_strips_and_quads) as before.
        /// </summary>
        private void ApplyFractalBackdropGeometry()
        {
            bool fractal = _fractalBackdropTexture && _retailBackdropMaterial;
            if (fractal && !_fractalScreen)
            {
                var mesh = new Mesh { name = "Fractal backdrop (full screen)" };
                mesh.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) };
                mesh.triangles = new[] { 0, 1, 2 };
                // Never frustum-culled: the vertices are not world positions.
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                _ownedManagedFloorMeshes.Add(mesh);
                _fractalScreen = new GameObject("Fractal backdrop (full screen)");
                _fractalScreen.transform.SetParent(transform, false);
                _fractalScreen.AddComponent<MeshFilter>().sharedMesh = mesh;
                var screen = _fractalScreen.AddComponent<MeshRenderer>();
                screen.sharedMaterial = _retailBackdropMaterial;
                screen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                screen.receiveShadows = false;
                _generated.Add(_fractalScreen);
            }
            if (_fractalScreen)
            {
                _fractalScreen.GetComponent<MeshRenderer>().sharedMaterial = _retailBackdropMaterial;
                _fractalScreen.SetActive(fractal);
            }
            if (_retailBackdropRenderer) _retailBackdropRenderer.enabled = !fractal;
        }

        // The Julia set is now drawn live by the backdrop shader (FractalBackdropFlow.hlsl): this only
        // picks the per-floor shape and colour (same seeded choice as the old CPU texture) and returns a
        // 1x1 placeholder, which also marks the fractal mode as active. Computing 384x384x64 iterations
        // on the CPU at every floor change is gone.
        private Texture2D CreateFractalBackdrop()
        {
            // A separate RNG keeps artwork independent of encounters and loot.
            var random = new System.Random(unchecked((_towerFloorLayout?.Seed ?? 0) ^ (_floor * 7919)));
            (_fractalPattern, _fractalCentre) = FractalPatterns[random.Next(FractalPatterns.Length)];
            float hue = (float)random.NextDouble();
            // Vivid palette from one hue per floor. The accent is an analogous hue: mixing in the
            // complementary one turned the sky grey.
            _fractalDeep = Color.HSVToRGB(Mathf.Repeat(hue - 0.05f, 1f), 1f, 0.07f);
            _fractalMiddle = Color.HSVToRGB(hue, 1f, 0.9f);
            _fractalAccent = Color.HSVToRGB(Mathf.Repeat(hue + 0.17f, 1f), 0.95f, 1f);
            _fractalHigh = Color.HSVToRGB(Mathf.Repeat(hue + 0.10f, 1f), 0.25f, 1f);
            _fractalInterior = Color.HSVToRGB(Mathf.Repeat(hue - 0.08f, 1f), 0.9f, 0.09f);
            _fractalTime = 0f;
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "Tower Julia fractal (live)" };
            texture.SetPixel(0, 0, Color.black);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// project_depth_strips_and_quads: 14 strips of 0xE00 units on a radius 6*4096 cylinder, two 32 px quads per
        /// 0x80 angle step; texture columns alternate per step, rows per strip; strips darken with depth.
        /// Native radius/height are preserved; the background shader bypasses the world far clip.
        /// </summary>
        private void RebuildRetailBackdrop()
        {
            if (!_retailBackdropMesh) return;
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
            if (_fractalBackdropTexture)
            {
                // Rotation, zoom breathing (one cycle every ~22 s) and the shader's own morph/colour flow.
                const float degreesPerSecond = 4f;
                const float cyclesPerSecond = 0.045f;
                float elapsed = Mathf.Max(0f, deltaTime);
                float direction = InSecondTower ? 1f : -1f;
                _fractalBackdropAngle = Mathf.Repeat(_fractalBackdropAngle +
                    direction * degreesPerSecond * elapsed, 360f);
                _fractalBackdropPhase = Mathf.Repeat(_fractalBackdropPhase + elapsed * cyclesPerSecond, 1f);
                _fractalTime = Mathf.Repeat(_fractalTime + elapsed, 4096f); // keeps float precision
                UpdateFractalFlowMaterial();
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

        private void UpdateFractalFlowMaterial()
        {
            float angle = _fractalBackdropAngle * Mathf.Deg2Rad;
            _retailBackdropMaterial.SetVector(FractalFlow,
                new Vector4(1f, _fractalBackdropPhase, Mathf.Cos(angle), Mathf.Sin(angle)));
            BakeFractal(new Vector4(1f, _fractalBackdropPhase, Mathf.Cos(angle), Mathf.Sin(angle)));
        }

        // ---------------------------------------------------------------- baked fractal
        private static readonly int FractalScreenTexId = Shader.PropertyToID("_FractalScreenTex");
        private static readonly int FractalBakeSizeId = Shader.PropertyToID("_FractalBakeSize");
        private RenderTexture _fractalScreenTexture;
        private Material _fractalBakeMaterial;

        /// <summary>
        /// Renders the fractal into a screen-space texture at about twice the final pixel grid (240p/480p),
        /// or half the screen in the Native mode; the backdrop shader only samples it. Computing the Julia
        /// set per supersampled pixel cost up to ~6 M pixels x 110 iterations per frame.
        /// </summary>
        private void BakeFractal(Vector4 flow)
        {
            if (!_fractalBakeMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/FractalBake");
                if (!shader) shader = Shader.Find("Hidden/AzureDreams/FractalBake");
                if (!shader) return;
                _fractalBakeMaterial = new Material(shader) { name = "Fractal bake", hideFlags = HideFlags.HideAndDontSave };
            }
            FractalBakeSize(out int width, out int height);
            if (!_fractalScreenTexture || _fractalScreenTexture.width != width || _fractalScreenTexture.height != height)
            {
                ReleaseFractalScreenTexture();
                _fractalScreenTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Fractal backdrop (baked)",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _fractalScreenTexture.Create();
            }
            var bake = _fractalBakeMaterial;
            bake.SetVector(FractalFlow, flow);
            bake.SetVector(FractalShape, new Vector4(_fractalTime, _fractalPattern.x, _fractalPattern.y, _fractalPattern.z));
            bake.SetVector(FractalPatternId, new Vector4(_fractalPattern.w, _fractalCentre.x, _fractalCentre.y, 0f));
            bake.SetColor(FractalAccent, _fractalAccent);
            bake.SetColor(FractalDeep, _fractalDeep);
            bake.SetColor(FractalMiddle, _fractalMiddle);
            bake.SetColor(FractalHigh, _fractalHigh);
            bake.SetColor(FractalInterior, _fractalInterior);
            bake.SetVector(FractalBakeSizeId, new Vector4(width, height, 0f, 0f));
            Graphics.Blit(null, _fractalScreenTexture, bake);
            _retailBackdropMaterial.SetTexture(FractalScreenTexId, _fractalScreenTexture);
        }

        private void FractalBakeSize(out int width, out int height)
        {
            var camera = _gameCamera;
            int screenWidth = camera ? camera.pixelWidth : Screen.width;
            int screenHeight = Mathf.Max(1, camera ? camera.pixelHeight : Screen.height);
            int target = screenHeight / 2;
            if (camera && camera.TryGetComponent<Rendering.PsxLowResRender>(out var lowRes) &&
                lowRes.isActiveAndEnabled && !lowRes.nativeResolution)
            {
                lowRes.ResolveTarget(screenWidth, screenHeight, out _, out int lowHeight);
                target = lowHeight * 2;
            }
            if (MobileProfile.Active) target /= 2; // phones: the soft fractal backdrop baked at half size
            height = Mathf.Clamp(target, 180, 1080);
            width = Mathf.Max(1, Mathf.RoundToInt(height * (float)screenWidth / screenHeight));
        }

        private void ReleaseFractalScreenTexture()
        {
            if (!_fractalScreenTexture) return;
            _fractalScreenTexture.Release();
            Destroy(_fractalScreenTexture);
            _fractalScreenTexture = null;
        }
    }
}
