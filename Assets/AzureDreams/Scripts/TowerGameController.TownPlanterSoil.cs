using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<Rect> _townPlanters = new();

        private float TownPlanterTop(Vector3 position, float radius)
        {
            foreach (var pot in _townPlanters)
                if (position.x > pot.xMin - radius && position.x < pot.xMax + radius &&
                    position.z > pot.yMin - radius && position.z < pot.yMax + radius)
                    return .5f;
            return float.NegativeInfinity;
        }

        private HashSet<Vector2Int> BuildTownPlanterSoil(GameObject town)
        {
            var pots = new HashSet<Vector2Int>();
            var points = new List<Vector3>();
            var indices = new List<int>();
            var uv = new List<Vector2>();
            // The actual planter top is page 11 at Y=.5; page 8 at Y=1 is a leaf card.
            // Inset the soil within the stone border rather than covering the whole tile.
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !filter.TryGetComponent<Renderer>(out var renderer)) continue;
                var vertices = TownMeshScratch.Vertices(mesh);
                var sourceUv = TownMeshScratch.Uv(mesh);
                var materials = renderer.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    if (!materials[sub]) continue;
                    string name = materials[sub].name.Replace(" (Instance)", "");
                    if (name != "page_11_clut_29261" && name != "page_11_clut_29262") continue;
                    var triangles = TownMeshScratch.Triangles(mesh, sub);
                    for (int t = 0; t < triangles.Count; t += 3)
                    {
                        var a = filter.transform.TransformPoint(vertices[triangles[t]]);
                        var b = filter.transform.TransformPoint(vertices[triangles[t+1]]);
                        var c = filter.transform.TransformPoint(vertices[triangles[t+2]]);
                        if (Mathf.Abs(a.y-.5f) > .002f || Mathf.Abs(b.y-.5f) > .002f || Mathf.Abs(c.y-.5f) > .002f) continue;
                        bool lid = true;
                        for (int k = 0; k < 3; k++)
                        {
                            var p = sourceUv[triangles[t+k]] * 256f;
                            lid &= p.x >= 128.4f && p.x <= 159.6f && p.y >= 128.4f && p.y <= 159.6f;
                        }
                        if (!lid) continue;
                        var center = (Vector3.Min(a, Vector3.Min(b,c)) + Vector3.Max(a, Vector3.Max(b,c))) * .5f;
                        pots.Add(new Vector2Int(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.z)));
                        if (!AssetMode.IsReimagined) continue;
                        int start = points.Count;
                        foreach (var p in new[] { a, b, c })
                        {
                            var inset = center + (p-center) * .76f;
                            points.Add(transform.InverseTransformPoint(inset + Vector3.up * .003f));
                            uv.Add(new Vector2(p.x, p.z));
                        }
                        bool up = Vector3.Cross(b-a, c-a).y > 0f;
                        indices.Add(start); indices.Add(start+(up ? 1 : 2)); indices.Add(start+(up ? 2 : 1));
                    }
                }
            }
            if (points.Count == 0) return pots;
            var soil = new Mesh { name = "HD planter soil and roots" };
            soil.SetVertices(points); soil.SetUVs(0, uv); soil.SetTriangles(indices, 0);
            soil.RecalculateNormals(); soil.RecalculateBounds();
            soil.UploadMeshData(true);
            _constructionGeometry.Add(soil);
            var material = NewTownSurface("HD planter soil", 4, Color.white);
            var root = new GameObject("Redesigned - planter soil and roots");
            root.transform.SetParent(transform, false);
            root.AddComponent<MeshFilter>().sharedMesh = soil;
            var soilRenderer = root.AddComponent<MeshRenderer>();
            soilRenderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(soilRenderer);
            _generated.Add(root);
            return pots;
        }
    }
}
