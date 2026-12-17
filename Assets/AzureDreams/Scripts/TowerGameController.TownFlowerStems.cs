using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // HD flower sprites are horizontal cards in the retail capture. Add a short stem under
        // each card so its centre visibly grows out of the redesigned ground foliage.
        private void BuildTownFlowerStems(GameObject town)
        {
            if (!AssetMode.IsReimagined || !town) return;

            const float quantize = 1000f;
            var stems = new Dictionary<(Vector3Int min, Vector3Int max), Vector3>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var materials = renderer.sharedMaterials;
                var uv = TownMeshScratch.Uv(source);
                var vertices = TownMeshScratch.Vertices(source);
                for (int sub = 0; sub < Mathf.Min(source.subMeshCount, materials.Length); sub++)
                {
                    var material = materials[sub];
                    if (!material) continue;
                    string name = material.mainTexture ? material.mainTexture.name : material.name.Replace(" (Instance)", "");
                    if (name != "page_8_clut_29708" && name != "page_8_clut_29709" && name != "page_8_clut_29710") continue;
                    var triangles = TownMeshScratch.Triangles(source, sub);
                    for (int t = 0; t + 2 < triangles.Count; t += 3)
                    {
                        int ia = triangles[t], ib = triangles[t + 1], ic = triangles[t + 2];
                        if (ia >= uv.Count || ib >= uv.Count || ic >= uv.Count) continue;
                        if (!IsTownFlowerPetalUv(name, uv[ia]) || !IsTownFlowerPetalUv(name, uv[ib]) || !IsTownFlowerPetalUv(name, uv[ic])) continue;

                        Vector3 a = filter.transform.TransformPoint(vertices[ia]);
                        Vector3 b = filter.transform.TransformPoint(vertices[ib]);
                        Vector3 c = filter.transform.TransformPoint(vertices[ic]);
                        Vector3 min = Vector3.Min(a, Vector3.Min(b, c));
                        Vector3 max = Vector3.Max(a, Vector3.Max(b, c));
                        var key = (
                            new Vector3Int(Mathf.RoundToInt(min.x * quantize), Mathf.RoundToInt(min.y * quantize), Mathf.RoundToInt(min.z * quantize)),
                            new Vector3Int(Mathf.RoundToInt(max.x * quantize), Mathf.RoundToInt(max.y * quantize), Mathf.RoundToInt(max.z * quantize)));
                        if (!stems.ContainsKey(key)) stems.Add(key, (min + max) * .5f);
                    }
                }
            }
            if (stems.Count == 0) return;

            var mesh = new Mesh { name = "Redesigned town flower stems" };
            if (stems.Count * 35 > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var meshVertices = new List<Vector3>(stems.Count * 35);
            var meshUv = new List<Vector2>(stems.Count * 35);
            var meshColors = new List<Color>(stems.Count * 35);
            var meshTriangles = new List<int>(stems.Count * 168);
            var green = NewTownSurface("Redesigned town flower stems", 0, Color.white, true);
            if (!green) { Destroy(mesh); return; }

            foreach (var pair in stems)
            {
                // Both triangles share the same quantized quad bounds, so each flower gets one stem.
                Vector3 top = pair.Value;
                float variation = Mathf.Sin(pair.Value.x * 1.73f + pair.Value.z * 2.19f) * .018f;
                Vector3 bottom = top + new Vector3(variation, -.40f, -variation * .65f);
                bottom.y = Mathf.Max(.03f, bottom.y);
                AddTownFlowerStem(meshVertices, meshUv, meshColors, meshTriangles, top, bottom,
                    transform, new Color(.34f, .62f, .22f), new Color(.19f, .42f, .14f));
            }
            mesh.SetVertices(meshVertices);
            mesh.SetUVs(0, meshUv);
            mesh.SetColors(meshColors);
            mesh.SetTriangles(meshTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var root = new GameObject("Redesigned - flower stems");
            root.transform.SetParent(transform, false);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = green;
            _generated.Add(root);
            _constructionGeometry.Add(mesh);
        }

        private static bool IsTownFlowerPetalUv(string materialName, Vector2 uv)
        {
            Vector2 origin = materialName switch
            {
                "page_8_clut_29708" => new Vector2(128.5f, 48.5f),
                "page_8_clut_29709" => new Vector2(128.5f, 32.5f),
                _ => new Vector2(144.5f, 32.5f)
            };
            Vector2 pixel = uv * 256f;
            return pixel.x >= origin.x - .1f && pixel.x <= origin.x + 15.1f &&
                   pixel.y >= origin.y - .1f && pixel.y <= origin.y + 15.1f;
        }

        private static void AddTownFlowerStem(List<Vector3> vertices, List<Vector2> uv, List<Color> colors,
            List<int> triangles, Vector3 worldTop, Vector3 worldBottom, Transform localSpace, Color topColor, Color bottomColor)
        {
            const int sides = 7;
            const int segments = 4;
            const float radius = .014f;
            int start = vertices.Count;
            for (int row = 0; row <= segments; row++)
            {
                float along = row / (float)segments;
                Vector3 center = Vector3.Lerp(worldBottom, worldTop, along);
                center.x += Mathf.Sin(along * Mathf.PI) * .018f;
                float ringRadius = radius * Mathf.Lerp(.72f, 1f, along);
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * (Mathf.PI * 2f / sides);
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 world = center + radial * ringRadius;
                    vertices.Add(localSpace.InverseTransformPoint(world));
                    uv.Add(new Vector2(side / (float)sides, along));
                    colors.Add(Color.Lerp(bottomColor, topColor, along) * (side % 2 == 0 ? 1f : .88f));
                }
            }
            for (int row = 0; row < segments; row++)
            for (int side = 0; side < sides; side++)
            {
                int a = start + row * sides + side;
                int b = start + row * sides + (side + 1) % sides;
                int c = start + (row + 1) * sides + side;
                int d = start + (row + 1) * sides + (side + 1) % sides;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
    }
}






