using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Broad, folded leaves and slender stems for the early tower's upright foliage.</summary>
    internal static class TowerNaturalFoliageMesh
    {
        internal static Mesh Build(IReadOnlyList<Vector3> origins)
        {
            var vertices = new List<Vector3>(origins.Count * 640);
            var colors = new List<Color>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(origins.Count * 3200);
            foreach (var origin in origins)
            {
                var random = new System.Random(Mathf.RoundToInt(origin.x) * 173 + Mathf.RoundToInt(origin.z) * 997);
                for (int stem = 0; stem < 6; stem++)
                {
                    float angle = stem * Mathf.PI / 3f + (float)random.NextDouble() * .25f;
                    Vector3 radial = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float height = stem % 2 == 0 ? 1.26f : .96f;
                    height += (float)random.NextDouble() * .12f;
                    Vector3 start = origin + radial * .07f;
                    Vector3 end = origin + radial * .14f + Vector3.up * height;
                    AddStem(vertices, colors, uv, triangles, start, end);
                    for (int leaf = 0; leaf < 5; leaf++)
                    {
                        float t = .14f + leaf * .20f;
                        Vector3 leafBase = Vector3.Lerp(start, end, t);
                        float yaw = angle + (leaf % 2 == 0 ? -.85f : .85f) + (float)random.NextDouble() * .30f;
                        Vector3 direction = new(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        float length = .34f + (float)random.NextDouble() * .10f - leaf * .008f;
                        float width = length * (.34f + (float)random.NextDouble() * .08f);
                        Color green = Color.Lerp(new Color(.14f,.24f,.075f), new Color(.32f,.42f,.16f),
                            .18f + leaf * .12f + (float)random.NextDouble() * .23f);
                        AddLeaf(vertices, colors, uv, triangles, leafBase, direction, length, width, green);
                    }
                }
            }
            var mesh = new Mesh { name = "Redesigned tower broadleaf foliage",
                indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddStem(List<Vector3> vertices, List<Color> colors, List<Vector2> uv,
            List<int> triangles, Vector3 start, Vector3 end)
        {
            Vector3 axis = (end - start).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.forward).normalized;
            Vector3 across = Vector3.Cross(axis, side).normalized;
            int offset = vertices.Count;
            for (int ring = 0; ring < 2; ring++)
            for (int corner = 0; corner < 4; corner++)
            {
                float angle = corner * Mathf.PI * .5f;
                Vector3 radial = side * Mathf.Cos(angle) + across * Mathf.Sin(angle);
                vertices.Add((ring == 0 ? start : end) + radial * (ring == 0 ? .015f : .007f));
                colors.Add(new Color(.22f,.27f,.095f,0f)); uv.Add(Vector2.zero);
            }
            for (int corner = 0; corner < 4; corner++)
                Quad(triangles, offset+corner, offset+(corner+1)%4, offset+4+(corner+1)%4, offset+4+corner);
        }

        private static void AddLeaf(List<Vector3> vertices, List<Color> colors, List<Vector2> uv,
            List<int> triangles, Vector3 start, Vector3 direction, float length, float width, Color green)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            int offset = vertices.Count;
            for (int row = 0; row <= 5; row++)
            {
                float t = row / 5f;
                float profile = Mathf.Pow(Mathf.Max(.015f, Mathf.Sin(t * Mathf.PI)), .8f);
                Vector3 center = start + direction * (length * t) + Vector3.up * length * (.85f*t-.80f*t*t);
                for (int column = 0; column < 3; column++)
                {
                    float across = column - 1f;
                    Vector3 fold = Vector3.up * (column == 1 ? .045f * profile : 0f);
                    vertices.Add(center + side * (width * profile * across) + fold);
                    Color color = green * (column == 1 ? 1.12f : .94f); color.a = 1f;
                    colors.Add(color); uv.Add(new Vector2(column * .5f, t));
                }
            }
            for (int row = 0; row < 5; row++)
            for (int column = 0; column < 2; column++)
            {
                int a = offset + row * 3 + column;
                Quad(triangles, a, a+1, a+4, a+3);
            }
        }

        private static void Quad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }
}
