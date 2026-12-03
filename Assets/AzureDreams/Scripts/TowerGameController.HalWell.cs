using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Monsbaiya OBJ: the well left of Dr. Hal's house (world x25..27, z87..89),
        // 96 volume triangles plus 32 flat base triangles. Replace the whole 2x2 footprint
        // with the adjacent native grass tile, including its UVs/material (user request).
        private void RemoveHalWell(GameObject town)
        {
            if (!town) return;
            const float minX = 24.99f, maxX = 27.01f, minZ = 86.99f, maxZ = 89.01f;
            var replacements = new List<(MeshFilter Filter, Mesh Mesh)>();
            int removed = 0;
            var grassVertices = new List<Vector3>();
            var grassUv = new List<Vector2>();
            Material grassMaterial = null;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name == "Hal well grass replacement") continue;
                var source = filter.sharedMesh;
                if (!source || !source.isReadable) continue;
                var vertices = source.vertices;
                var uvs = source.uv;
                var renderer = filter.GetComponent<Renderer>();
                Mesh copy = null;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var triangles = source.GetTriangles(sub);
                    var kept = new List<int>(triangles.Length);
                    bool changed = false;
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Vector3 a = filter.transform.TransformPoint(vertices[triangles[i]]);
                        Vector3 b = filter.transform.TransformPoint(vertices[triangles[i + 1]]);
                        Vector3 c = filter.transform.TransformPoint(vertices[triangles[i + 2]]);
                        Vector3 center = (a + b + c) / 3f;
                        bool inside = center.x >= minX && center.x <= maxX && center.z >= minZ && center.z <= maxZ;
                        bool flatGround = Mathf.Abs(a.y) < .01f && Mathf.Abs(b.y) < .01f && Mathf.Abs(c.y) < .01f;
                        // Intact grass immediately east of the well: two native triangles.
                        if (flatGround && center.x > 27.01f && center.x < 27.99f &&
                            center.z > 87.01f && center.z < 87.99f && renderer)
                        {
                            grassMaterial = renderer.sharedMaterials[sub];
                            grassVertices.Add(a); grassVertices.Add(b); grassVertices.Add(c);
                            grassUv.Add(uvs[triangles[i]]); grassUv.Add(uvs[triangles[i + 1]]); grassUv.Add(uvs[triangles[i + 2]]);
                        }
                        if (inside)
                        {
                            changed = true;
                            removed++;
                        }
                        else
                        {
                            kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                        }
                    }
                    if (!changed) continue;
                    if (!copy)
                    {
                        copy = Instantiate(source);
                        copy.name = source.name + " (no Hal well)";
                    }
                    copy.SetTriangles(kept, sub, false);
                }
                if (copy) replacements.Add((filter, copy));
            }

            // Construction may already have removed part of the captured footprint.
            if (removed == 0) return;
            if (removed > 128 || grassVertices.Count != 6 || !grassMaterial)
            {
                foreach (var r in replacements)
                {
                    if (Application.isPlaying) Destroy(r.Mesh); else DestroyImmediate(r.Mesh);
                }
                Debug.LogWarning("[HalWell] unexpected triangle count " + removed + "; well kept.");
                return;
            }
            foreach (var r in replacements)
            {
                r.Filter.sharedMesh = r.Mesh;
                _constructionGeometry.Add(r.Mesh);
            }
            var patchVertices = new List<Vector3>(24);
            var patchUvs = new List<Vector2>(24);
            var patchIndices = new List<int>(24);
            for (int z = 0; z < 2; z++)
                for (int x = 0; x < 2; x++)
                    for (int i = 0; i < grassVertices.Count; i++)
                    {
                        patchIndices.Add(patchVertices.Count);
                        patchVertices.Add(grassVertices[i] + new Vector3(x - 2, 0f, z));
                        patchUvs.Add(grassUv[i]);
                    }
            var patchMesh = new Mesh { name = "Hal well grass replacement" };
            patchMesh.SetVertices(patchVertices); patchMesh.SetUVs(0, patchUvs);
            patchMesh.SetTriangles(patchIndices, 0); patchMesh.RecalculateNormals(); patchMesh.RecalculateBounds();
            var patch = new GameObject("Hal well grass replacement");
            patch.transform.SetParent(town.transform, true);
            patch.AddComponent<MeshFilter>().sharedMesh = patchMesh;
            patch.AddComponent<MeshRenderer>().sharedMaterial = grassMaterial;
            _constructionGeometry.Add(patchMesh);
            // The removed well must not leave its round collision or sunken ground behind.
            if (_townRoundObstacles != null)
            {
                var obstacles = new List<TownRoundObstacle>();
                foreach (var obstacle in _townRoundObstacles)
                    if ((obstacle.center - new Vector2(26f, 88f)).sqrMagnitude > .01f) obstacles.Add(obstacle);
                _townRoundObstacles = obstacles.ToArray();
            }
            for (int z = 87; z <= 89; z++)
                for (int x = 25; x <= 27; x++) _constructionGround[z * RetailTownSize + x] = 0f;
            Debug.Log("[HalWell] removed " + removed + " well/base triangles and restored grass.");
        }
    }
}
