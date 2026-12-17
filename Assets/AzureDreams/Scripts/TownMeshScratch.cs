using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reusable buffers for the repairs made to the captured town mesh (102k vertices, 123 submeshes). The town is
    /// rebuilt every time Koh leaves a room, and reading mesh.vertices / uv / GetTriangles in each repair left
    /// 27 MB of garbage per exit. A list is valid until the next call of the same method.
    /// </summary>
    internal static class TownMeshScratch
    {
        private static readonly List<Vector3> s_vertices = new(), s_normals = new();
        private static readonly List<Vector2> s_uv = new();
        private static readonly List<Vector4> s_tangents = new();
        private static readonly List<Color32> s_colors = new();
        private static readonly List<int> s_triangles = new(), s_kept = new();

        internal static List<Vector3> Vertices(Mesh mesh) { mesh.GetVertices(s_vertices); return s_vertices; }
        internal static List<Vector3> Normals(Mesh mesh) { mesh.GetNormals(s_normals); return s_normals; }
        internal static List<Vector4> Tangents(Mesh mesh) { mesh.GetTangents(s_tangents); return s_tangents; }
        internal static List<Color32> Colors(Mesh mesh) { mesh.GetColors(s_colors); return s_colors; }
        internal static List<Vector2> Uv(Mesh mesh) { mesh.GetUVs(0, s_uv); return s_uv; }
        internal static List<int> Triangles(Mesh mesh, int submesh) { mesh.GetTriangles(s_triangles, submesh); return s_triangles; }

        /// <summary>The triangles of a submesh that stay, starting with the first <paramref name="count"/> indices.</summary>
        internal static List<int> Kept(List<int> triangles, int count)
        {
            s_kept.Clear();
            for (int i = 0; i < count; i++) s_kept.Add(triangles[i]);
            return s_kept;
        }
    }
}
