using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned only: the tower's blocks, platforms and pits with rounded edges (SoftEdges), and plain floors whose
    /// squares do not all repeat the same picture. Drawing only: heights, cells, clicks and seeds stay as they are.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum FloorLook { AsPainted, Continuous, TurnedTiles }

        // Continuous: ground without a pattern of its own, read as one painting across the squares (RetailTowerTile.shader).
        // TurnedTiles: square slabs with a joint around each; every square shows its slab mirrored its own way.
        private static FloorLook FloorPainting(string set) => set switch
        {
            "tiles_v22" or "tiles_v11" or "tiles_v20" or "tiles_v07" or DeepForestTextureSet or VolcanicTextureSet => FloorLook.Continuous,
            "tiles_v19" or "tiles_v03" or "tiles_v14" or "tiles_v17" or "tiles_v00" or "tiles_v01" => FloorLook.TurnedTiles,
            _ => FloorLook.AsPainted
        };

        private static void TurnFloorTile(Vector2[] uvs, in RetailFace face, int x, int y)
        {
            // Only whole squares: a part of one would no longer meet the rest.
            int left = Mathf.Min(Mathf.Min(face.X0, face.X1), Mathf.Min(face.X2, face.X3)), right = Mathf.Max(Mathf.Max(face.X0, face.X1), Mathf.Max(face.X2, face.X3));
            int low = Mathf.Min(Mathf.Min(face.Y0, face.Y1), Mathf.Min(face.Y2, face.Y3)), high = Mathf.Max(Mathf.Max(face.Y0, face.Y1), Mathf.Max(face.Y2, face.Y3));
            if (right - left != 64 || high - low != 64) return;
            uint h = unchecked((uint)(x * 73856093 ^ y * 19349663));
            h = unchecked((h ^ (h >> 16)) * 0x7feb352du);
            h ^= h >> 15;
            for (int c = 0; c < 4; c++)
            {
                if ((h & 1) != 0) uvs[c].x = face.Rect.x + face.Rect.z - uvs[c].x;
                if ((h & 2) != 0) uvs[c].y = face.Rect.y + face.Rect.w - uvs[c].y;
            }
        }

        private const float SoftTowerRadius = .06f;
        private readonly Vector3[] _retailExact = new Vector3[4];
        private readonly RetailMeshBuffer _retailSoft = new(), _retailAround = new() { Exact = new List<Vector3>() };
        private readonly List<int> _softFaces = new();   // first corner of each face that may have an edge to round
        private readonly List<Vector3> _softPoints = new();
        private readonly List<Vector2> _softUvs = new();
        private readonly HashSet<Vector2Int> _softForeign = new();
        private int _softNoted;
        private bool _softChunk;

        // Cutting a plant builds the whole floor again. Rounding is by far its slowest part, and almost every block comes out
        // the same: those keep their meshes.
        private readonly Dictionary<Mesh, ulong> _softKeys = new();
        private readonly Dictionary<ulong, (Mesh round, Mesh sharp)> _softKept = new();

        private ulong SoftChunkKey(RetailTowerFloor retail, string set, int left, int bottom, int right, int top, RetailMeshBuffer solid)
        {
            if (!_softChunk) return 0;
            ulong key = MeshKey(MeshKey(MeshKeyStart, set.GetHashCode()), left * 1024 + bottom);
            for (int i = 0; i < solid.Vertices.Count; i++)
            {
                key = MeshKey(key, solid.Vertices[i].GetHashCode());
                key = MeshKey(key, solid.Uvs[i].GetHashCode());
                key = MeshKey(key, solid.Locals[i].GetHashCode());
            }
            for (int y = Mathf.Max(0, bottom - 3); y < Mathf.Min(retail.SideLength, top + 3); y++)
                for (int x = Mathf.Max(0, left - 3); x < Mathf.Min(retail.SideLength, right + 3); x++)
                    key = MeshKey(MeshKey(key, retail.Kind[retail.Index(x, y)]), TowerTileHeight(new Vector2Int(x, y)));
            return key;
        }

        private bool KeepSoftChunk(MeshFilter block)
        {
            var mesh = block.sharedMesh;
            if (!_softKeys.Remove(mesh, out ulong key)) return false;
            if (!block.TryGetComponent<MeshCollider>(out var collider) || !_softKept.TryAdd(key, (mesh, collider.sharedMesh))) return false;
            return true;
        }

        private bool TakeKeptSoftChunk(ulong key, out Mesh round, out Mesh sharp)
        {
            bool found = _softKept.Remove(key, out var kept) && kept.round && kept.sharp;
            (round, sharp) = found ? kept : default;
            if (found) _softKeys[round] = key;
            return found;
        }

        private void DropKeptSoftChunks()
        {
            foreach (var (round, sharp) in _softKept.Values)
            {
                _ownedManagedFloorMeshes.Remove(round); _ownedManagedFloorMeshes.Remove(sharp);
                DestroyGenerated(round); DestroyGenerated(sharp);
            }
            _softKept.Clear();
        }

        private void KeepExact(Vector3[] points)
        {
            for (int c = 0; c < 4; c++) _retailExact[c] = points[c];
        }

        private void BeginSoftChunk(RetailMeshBuffer solid)
        {
            _softChunk = AssetMode.IsReimagined && !MobileProfile.Active;
            solid.Exact = _softChunk ? solid.Exact ?? new List<Vector3>() : null;
            _softFaces.Clear();
            _softNoted = 0;
        }

        private void NoteSoftCell(RetailTowerFloor retail, int x, int y, RetailMeshBuffer solid)
        {
            if (!_softChunk) return;
            int first = _softNoted;
            _softNoted = solid.Indices.Count;
            if (!UnevenCell(retail, x, y)) return;
            for (int i = first; i < _softNoted; i += 3) _softFaces.Add(i);
        }

        /// <summary>Has a step to one of the squares around it, or is more than a plain block.</summary>
        private bool UnevenCell(RetailTowerFloor retail, int x, int y)
        {
            int kind = retail.Kind[retail.Index(x, y)];
            if (kind == 0) return false;
            if (kind is not (3 or 104 or >= 19 and <= 38)) return true;
            float here = TowerGroundY(new Vector2Int(x, y));
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = x + dx, cy = y + dy;
                    if (cx < 0 || cy < 0 || cx >= retail.SideLength || cy >= retail.SideLength) continue;
                    if (Mathf.Abs(TowerGroundY(new Vector2Int(cx, cy)) - here) > .01f) return true;
                }
            return false;
        }

        /// <summary>Leaves the block with rounded edges in _retailSoft and returns the original one for the collider; null = nothing to round.</summary>
        private Mesh SoftenRetailChunk(RetailTowerFloor retail, string set, (ushort Page, ushort Clut)[] combos, int left, int bottom,
            int right, int top, Material translucent, Material naturalFoliage, RetailMeshBuffer solid)
        {
            if (!_softChunk || _softFaces.Count == 0) return null;
            // Two squares around the block: its edges go on there, and must end or go on the same way on both sides.
            var around = _retailAround;
            around.Clear();
            for (int y = Mathf.Max(0, bottom - 2); y < Mathf.Min(retail.SideLength, top + 2); y++)
                for (int x = Mathf.Max(0, left - 2); x < Mathf.Min(retail.SideLength, right + 2); x++)
                    if ((x < left || x >= right || y < bottom || y >= top) && UnevenCell(retail, x, y))
                        EmitRetailCell(retail, set, combos, x, y, around, translucent, naturalFoliage);

            // The soil of the plants is another mesh, level with the floor: no gap may open beside it.
            _softForeign.Clear();
            for (int y = Mathf.Max(0, bottom - 3); y < Mathf.Min(retail.SideLength, top + 3); y++)
                for (int x = Mathf.Max(0, left - 3); x < Mathf.Min(retail.SideLength, right + 3); x++)
                    if (retail.IsPlantBed(retail.Index(x, y)) || retail.Kind[retail.Index(x, y)] == 115 || retail.CrystalIceCells.Contains(new Vector2Int(x, y)))
                        _softForeign.Add(new Vector2Int(x, y));

            _softPoints.Clear(); _softUvs.Clear();
            foreach (int face in _softFaces)
                for (int k = 0; k < 3; k++) { _softPoints.Add(solid.Exact[face + k]); _softUvs.Add(solid.Uvs[face + k]); }
            var mine = new int[_softPoints.Count];
            var near = new int[around.Exact.Count];
            _softPoints.AddRange(around.Exact);
            _softUvs.AddRange(around.Uvs);
            for (int i = 0; i < mine.Length; i++) mine[i] = i;
            for (int i = 0; i < near.Length; i++) near[i] = mine.Length + i;
            int first = _softPoints.Count;
            var soft = new SoftEdges(_softPoints, _softUvs, first, 1f, SoftTowerRadius) { Shares = new(), Drawn = 1, Coarse = true, Foreign = _softForeign };
            soft.Run(new[] { mine, near }, null);
            if (soft.Surfaces.Count == 0) return null;

            var into = _retailSoft;
            into.Clear();
            int next = 0;
            for (int face = 0; face < solid.Indices.Count; face += 3)
            {
                if (next < _softFaces.Count && _softFaces[next] == face) { next++; continue; }
                for (int k = 0; k < 3; k++) Copy(face + k);
            }
            foreach (int index in soft.Surfaces[0].triangles)
                if (index < first) Copy(_softFaces[index / 3] + index % 3);
                else AddRounded(index - first);

            var sharp = new Mesh { name = "Retail Tower Floor collider", indexFormat = solid.Vertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            sharp.SetVertices(solid.Vertices);
            sharp.SetTriangles(solid.Indices, 0);
            _ownedManagedFloorMeshes.Add(sharp);
            return sharp;

            void Copy(int from)
            {
                into.Indices.Add(into.Vertices.Count);
                into.Vertices.Add(solid.Vertices[from]); into.Uvs.Add(solid.Uvs[from]); into.Colors.Add(solid.Colors[from]);
                into.Rects.Add(solid.Rects[from]); into.Locals.Add(solid.Locals[from]);
            }

            void AddRounded(int added)
            {
                var (ia, ib, ic, v, w) = soft.Shares[added];
                int a = _softFaces[ia / 3] + ia % 3, b = _softFaces[ib / 3] + ib % 3, c = _softFaces[ic / 3] + ic % 3;
                float u = 1f - v - w;
                Vector3 pa = solid.Exact[a], pb = solid.Exact[b], pc = solid.Exact[c];
                // The 2 mm every face reaches over its neighbours.
                var over = (solid.Vertices[a] - pa) * u + (solid.Vertices[b] - pb) * v + (solid.Vertices[c] - pc) * w;
                into.Indices.Add(into.Vertices.Count);
                into.Vertices.Add(soft.Added.Points[added] + over);
                into.Uvs.Add(soft.Added.Uv[added]);
                // The light painted on a face follows the curve to that of the face beyond it.
                float light = FaceLight(soft.Added.Normals[added]) / FaceLight(Vector3.Cross(pb - pa, pc - pa).normalized);
                var color = ((Color)solid.Colors[a] * u + (Color)solid.Colors[b] * v + (Color)solid.Colors[c] * w) * light;
                color.a = 1f;
                into.Colors.Add(color);
                into.Rects.Add(solid.Rects[a]);
                var local = solid.Locals[a] * u + solid.Locals[b] * v + solid.Locals[c] * w;
                local.z = solid.Locals[a].z; local.w = solid.Locals[a].w; // edge bits and the kind of floor are the face's
                into.Locals.Add(local);
            }

            static float FaceLight(Vector3 normal) => 0.62f + 0.38f * Mathf.Max(0f, Vector3.Dot(normal, RetailLight));
        }
    }
}
