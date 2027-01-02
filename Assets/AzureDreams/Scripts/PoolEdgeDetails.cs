using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Rounded stone coping around the captured pool water, Redesigned rooms only.</summary>
    internal static class PoolEdgeDetails
    {
        private const int WaterSurface = 15; // Art67: page_44 water surface in both pool variants.
        private const int StoneSurface = 14; // Art67: page_22 pool surround and steps.
        private const int RingSides = 8;
        private const float Radius = .105f;

        private readonly struct Edge : IEquatable<Edge>
        {
            internal readonly int A;
            internal readonly int B;
            internal Edge(int a, int b) { A = Mathf.Min(a, b); B = Mathf.Max(a, b); }
            public bool Equals(Edge other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is Edge other && Equals(other);
            public override int GetHashCode() => unchecked(A * 397 ^ B);
        }

        /// <summary>
        /// Adds a small rounded coping tube to the exposed boundary of the water surface.
        /// Call after the room's SoftEdges pass and before assigning the final submesh triangles.
        /// The source mesh is used only to read the captured water boundary and stone UVs.
        /// </summary>
        internal static bool Apply(string room, Mesh source, int[][] surfaces,
            List<Vector3> points, List<Vector3> normals, List<Vector2> uv,
            bool outward, bool aligned)
        {
            if ((room != "Interior_0d_pool_quest_done" && room != "Interior_0d_pool_quest_not_done") ||
                !source || source.subMeshCount <= StoneSurface || source.subMeshCount <= WaterSurface ||
                surfaces == null || surfaces.Length <= StoneSurface || surfaces[StoneSurface] == null ||
                points == null || normals == null || uv == null || points.Count != normals.Count || points.Count != uv.Count)
                return false;

            var water = source.GetTriangles(WaterSurface);
            if (water == null || water.Length < 6) return false;
            var sourceVertices = source.vertices;
            var sourceUv = source.uv;
            if (sourceUv.Length != sourceVertices.Length) return false;

            var welded = new Dictionary<Vector3,int>();
            for (int i=0; i<water.Length; i++)
            {
                var p = sourceVertices[water[i]];
                if (!welded.TryGetValue(p, out int index)) welded[p] = index = water[i];
                water[i] = index;
            }
            var edgeUse = new Dictionary<Edge, int>(water.Length);
            for (int i = 0; i + 2 < water.Length; i += 3)
            {
                if (water[i]==water[i+1] || water[i]==water[i+2] || water[i+1]==water[i+2]) continue;
                Count(water[i], water[i + 1]);
                Count(water[i + 1], water[i + 2]);
                Count(water[i + 2], water[i]);
            }

            var boundary = new List<Edge>();
            var directions = new Dictionary<int, Vector3>();
            var center = new Vector2(23.5f, 24f); // Center of the captured water footprint in Art67.
            foreach (var pair in edgeUse)
            {
                if (pair.Value != 1) continue;
                int a = pair.Key.A, b = pair.Key.B;
                var pa = sourceVertices[a];
                var pb = sourceVertices[b];
                if (Mathf.Abs(pa.y - .75f) > .01f || Mathf.Abs(pb.y - .75f) > .01f) continue;
                var mid = (pa + pb) * .5f;
                var radial = Vector3.Cross(Vector3.up,pb-pa);
                if (Vector3.Dot(radial,mid-new Vector3(center.x,0,center.y))<0) radial=-radial;
                if (radial.sqrMagnitude < .01f) continue;
                radial.Normalize();
                boundary.Add(pair.Key);
                AddDirection(a, radial);
                AddDirection(b, radial);
            }
            if (boundary.Count < 12) return false;

            var ringVertex = new Dictionary<long, int>(directions.Count * RingSides);
            var stoneUv = sourceUv;
            var sourceStone = source.GetTriangles(StoneSurface);
            if (sourceStone.Length < 3) return false;
            var low = stoneUv[sourceStone[0]];
            var high = low;
            for (int i=1;i<3;i++)
            {
                low = Vector2.Min(low,stoneUv[sourceStone[i]]);
                high = Vector2.Max(high,stoneUv[sourceStone[i]]);
            }
            var meshIndices = new List<int>(surfaces[StoneSurface]);

            foreach (var edge in boundary)
            {
                for (int k = 0; k < RingSides; k++)
                {
                    int a = GetRing(edge.A, k);
                    int b = GetRing(edge.B, k);
                    int c = GetRing(edge.B, (k + 1) % RingSides);
                    int d = GetRing(edge.A, (k + 1) % RingSides);
                    var desired = (directions[edge.A] + directions[edge.B]).normalized *
                        Mathf.Cos((k + .5f) * Mathf.PI * 2f / RingSides) +
                        Vector3.up * Mathf.Sin((k + .5f) * Mathf.PI * 2f / RingSides);
                    AddTriangle(a, b, c, desired);
                    AddTriangle(a, c, d, desired);
                }
            }

            surfaces[StoneSurface] = meshIndices.ToArray();
            return true;

            void Count(int a, int b)
            {
                var edge = new Edge(a, b);
                edgeUse.TryGetValue(edge, out int count);
                edgeUse[edge] = count + 1;
            }

            void AddDirection(int index, Vector3 direction)
            {
                directions.TryGetValue(index, out var sum);
                directions[index] = sum + direction;
            }

            int GetRing(int index, int side)
            {
                long key = ((long)index << 4) | (uint)side;
                if (ringVertex.TryGetValue(key, out int found)) return found;
                Vector3 radial = directions[index].normalized;
                float angle = side * Mathf.PI * 2f / RingSides;
                Vector3 offset = radial * (Mathf.Cos(angle) * Radius) +
                    Vector3.up * (Mathf.Sin(angle) * Radius);
                var origin = sourceVertices[index];
                origin.y = 1.25f;
                float along = Mathf.PingPong(origin.x + origin.z,1f);
                int created = points.Count;
                points.Add(origin + offset);
                normals.Add(offset.normalized * (outward == aligned ? 1f : -1f));
                uv.Add(new Vector2(Mathf.Lerp(low.x,high.x,along), Mathf.Lerp(low.y,high.y,.5f+.32f*Mathf.Cos(angle))));
                ringVertex.Add(key, created);
                return created;
            }

            void AddTriangle(int a, int b, int c, Vector3 desired)
            {
                var face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if ((Vector3.Dot(face, desired) > 0f) != outward) (b, c) = (c, b);
                meshIndices.Add(a);
                meshIndices.Add(b);
                meshIndices.Add(c);
            }
        }
    }
}
