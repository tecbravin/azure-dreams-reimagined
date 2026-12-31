using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The redesigned plants and props of one 8 x 8 block of tower cells. Each block is its own object, so only the ones
    /// in view are drawn (a deep forest floor has 150 plants and 100,000 triangles). On phones a block far from the camera
    /// shows a lighter copy of the same plants.
    /// </summary>
    internal sealed class TowerPlantSector : MonoBehaviour
    {
        internal const int Size = 8;
        /// <summary>Detail smaller than this (in tiles) is merged in the distant copy.</summary>
        private const float FarDetail = .11f;
        internal const float FarDistance = 14f;
        private const float DesktopWebFarDistance = 17f;
        private static ushort[] s_zeroU16;
        private static int[] s_zeroI32;

        private readonly List<int> _cells = new(); // map index of each plant, in mesh order
        private MeshFilter _filter;
        private Mesh _near, _far;
        private Bounds _bounds;
        private int _nearStride, _farStride;
        private float _nextCheck;

        internal bool ShowingFar { get; private set; }
        internal Mesh Far => _far;

        internal void Initialize(MeshFilter filter, List<int> cells, int stride, bool distantCopy)
        {
            _filter = filter;
            _near = filter.sharedMesh;
            _bounds = _near.bounds;
            _cells.AddRange(cells);
            _nearStride = stride;
            if (distantCopy) _far = Simplify(_near, cells.Count, stride, out _farStride);
            enabled = _far; // only the distance check needs Update
        }

        /// <summary>Removes one plant by collapsing its triangles; nothing else on the floor is rebuilt.</summary>
        internal bool Cut(int cell)
        {
            int slot = _cells.IndexOf(cell);
            if (slot < 0) return false;
            Collapse(_near, slot, _nearStride);
            if (_far) Collapse(_far, slot, _farStride);
            return true;
        }

        private static void Collapse(Mesh mesh, int slot, int stride)
        {
            if (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16)
            {
                if (s_zeroU16 == null || s_zeroU16.Length < stride) s_zeroU16 = new ushort[stride];
                mesh.SetIndexBufferData(s_zeroU16, 0, slot * stride, stride);
            }
            else
            {
                if (s_zeroI32 == null || s_zeroI32.Length < stride) s_zeroI32 = new int[stride];
                mesh.SetIndexBufferData(s_zeroI32, 0, slot * stride, stride);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + .2f;
            var camera = Rendering.ActorVisualBudget.Camera;
            if (camera) ShowFar(IsFar(camera.transform.position));
        }

        // A little slack on the way back, so a block on the limit does not switch back and forth.
        internal bool IsFar(Vector3 eye)
        {
            float baseDist = MobileProfile.Active ? FarDistance : DesktopWebFarDistance;
            float limit = ShowingFar ? baseDist - 1f : baseDist;
            return _bounds.SqrDistance(eye) > limit * limit;
        }

        internal void ShowFar(bool far)
        {
            far &= (bool)_far;
            if (far == ShowingFar || !_filter) return;
            ShowingFar = far;
            _filter.sharedMesh = far ? _far : _near;
        }

        // The floor's owner releases the mesh it finds in the filter: that must be the near one.
        private void OnDisable() => ShowFar(false);

        private void OnDestroy()
        {
            if (!_far) return;
            if (Application.isPlaying) Destroy(_far); else DestroyImmediate(_far);
        }

        /// <summary>
        /// Same plants with fewer triangles: vertices of the same leaf or part that fall in the same small cell become one.
        /// Every plant of a floor has the same topology, so the merge is worked out once and applied to all of them.
        /// Returns null when that is not true or when it would not save much.
        /// </summary>
        internal static Mesh Simplify(Mesh source, int plants, int stride, out int farStride)
        {
            farStride = 0;
            if (plants == 0 || stride == 0) return null;
            var vertices = new List<Vector3>(); source.GetVertices(vertices);
            var normals = new List<Vector3>(); source.GetNormals(normals);
            var colors = new List<Color>(); source.GetColors(colors);
            var uvs = new List<Vector2>(); source.GetUVs(0, uvs);
            var triangles = new List<int>(); source.GetTriangles(triangles, 0);
            int count = 0;
            for (int i = 0; i < stride; i++) count = Mathf.Max(count, triangles[i] + 1);
            for (int plant = 1; plant < plants; plant++)
                for (int i = 0; i < stride; i++)
                    if (triangles[plant * stride + i] != triangles[i] + plant * count) return null;

            var part = new int[count];
            for (int i = 0; i < count; i++) part[i] = i;
            int Root(int i) { while (part[i] != i) i = part[i] = part[part[i]]; return i; }
            for (int i = 0; i < stride; i += 3)
            {
                int a = Root(triangles[i]);
                part[Root(triangles[i + 1])] = a;
                part[Root(triangles[i + 2])] = a;
            }
            var kept = new List<int>();
            var merged = new int[count];
            var clusters = new Dictionary<(int, int, Vector3Int), int>();
            for (int i = 0; i < count; i++)
            {
                var key = (Root(i), Mathf.FloorToInt(uvs[i].x * .5f), Vector3Int.RoundToInt((vertices[i] - vertices[0]) / FarDetail));
                if (!clusters.TryGetValue(key, out int slot)) { clusters.Add(key, slot = kept.Count); kept.Add(i); }
                merged[i] = slot;
            }
            var shape = new List<int>();
            for (int i = 0; i < stride; i += 3)
            {
                int a = merged[triangles[i]], b = merged[triangles[i + 1]], c = merged[triangles[i + 2]];
                if (a == b || b == c || a == c) continue;
                shape.Add(a); shape.Add(b); shape.Add(c);
            }
            if (shape.Count == 0 || shape.Count > stride * .75f) return null;
            farStride = shape.Count;

            int rest = vertices.Count - plants * count; // the brazier bowls stay as they are
            var farVertices = new List<Vector3>(plants * kept.Count + rest);
            var farNormals = new List<Vector3>(farVertices.Capacity);
            var farColors = new List<Color>(farVertices.Capacity);
            var farUvs = new List<Vector2>(farVertices.Capacity);
            var farTriangles = new List<int>(plants * shape.Count);
            void Copy(int i) { farVertices.Add(vertices[i]); farNormals.Add(normals[i]); farColors.Add(colors[i]); farUvs.Add(uvs[i]); }
            for (int plant = 0; plant < plants; plant++)
            {
                foreach (int i in kept) Copy(plant * count + i);
                foreach (int i in shape) farTriangles.Add(plant * kept.Count + i);
            }
            int shift = farVertices.Count - plants * count;
            for (int i = plants * count; i < vertices.Count; i++) Copy(i);
            for (int i = plants * stride; i < triangles.Count; i++) farTriangles.Add(triangles[i] + shift);
            var mesh = new Mesh { name = source.name + " (distant)", indexFormat = source.indexFormat };
            mesh.SetVertices(farVertices); mesh.SetNormals(farNormals); mesh.SetColors(farColors); mesh.SetUVs(0, farUvs);
            mesh.SetTriangles(farTriangles, 0); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
