using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        /// <summary>The first <paramref name="count"/> indices, when a submesh turns out to need a shorter copy.</summary>

        // Monsbaiya OBJ: the well left of Dr. Hal's house (world x25..27, z87..89),
        // The surrounding 4x4 ground also contains the well's painted foundation.
        // Replace it with clean grass east of the foundation, not its brown border tile.
        private void RemoveHalWell(GameObject town)
        {
            if (!town) return;
            const float minX = 23.99f, maxX = 28.01f, minZ = 85.99f, maxZ = 90.01f;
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
                var vertices = TownMeshScratch.Vertices(source);
                var toWorld = filter.transform.localToWorldMatrix; // one native call instead of three per triangle
                var uvs = TownMeshScratch.Uv(source);
                var renderer = filter.GetComponent<Renderer>();
                Mesh copy = null;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    // The foundation, the well above it and the clean grass tile beside them (x28..29).
                    if (!TownMeshScratch.Reaches(source, sub, toWorld, new Vector3(minX, -1000f, minZ), new Vector3(29f, 1000f, maxZ))) continue;
                    var triangles = TownMeshScratch.Triangles(source, sub);
                    List<int> kept = null;
                    bool changed = false;
                    for (int i = 0; i < triangles.Count; i += 3)
                    {
                        Vector3 a = toWorld.MultiplyPoint3x4(vertices[triangles[i]]);
                        Vector3 b = toWorld.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                        Vector3 c = toWorld.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                        Vector3 center = (a + b + c) / 3f;
                        bool flatGround = Mathf.Abs(a.y) < .01f && Mathf.Abs(b.y) < .01f && Mathf.Abs(c.y) < .01f;
                        bool wellVolume = center.x >= 24.99f && center.x <= 27.01f &&
                            center.z >= 86.99f && center.z <= 89.01f;
                        bool inside = center.x >= minX && center.x <= maxX && center.z >= minZ && center.z <= maxZ &&
                            (flatGround || wellVolume);
                        // The x27 tile belongs to the painted foundation. x28 is clean grass.
                        if (flatGround && center.x > 28.01f && center.x < 28.99f &&
                            center.z > 87.01f && center.z < 87.99f && renderer)
                        {
                            grassMaterial = renderer.sharedMaterials[sub];
                            grassVertices.Add(a); grassVertices.Add(b); grassVertices.Add(c);
                            grassUv.Add(uvs[triangles[i]]); grassUv.Add(uvs[triangles[i + 1]]); grassUv.Add(uvs[triangles[i + 2]]);
                        }
                        if (inside)
                        {
                            changed = true;
                            kept ??= TownMeshScratch.Kept(triangles, i);
                            removed++;
                        }
                        else
                        {
                            if (kept == null) continue; // nothing removed so far: the submesh may stay as it is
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
            if (removed > 152 || grassVertices.Count != 6 || !grassMaterial)
            {
                foreach (var r in replacements)
                {
                    if (Application.isPlaying) Destroy(r.Mesh); else DestroyImmediate(r.Mesh);
                }
                Debug.LogWarning("[HalWell] removal validation failed: triangles=" + removed +
                    " (maximum 152), grass sample vertices=" + grassVertices.Count +
                    " (expected 6), grass material=" + (grassMaterial ? grassMaterial.name : "missing") +
                    "; well kept.");
                return;
            }
            foreach (var r in replacements)
            {
                r.Filter.sharedMesh = r.Mesh;
                _constructionGeometry.Add(r.Mesh);
            }
            var patchVertices = new List<Vector3>(96);
            var patchUvs = new List<Vector2>(96);
            var patchIndices = new List<int>(96);
            for (int z = 0; z < 4; z++)
                for (int x = 0; x < 4; x++)
                    for (int i = 0; i < grassVertices.Count; i++)
                    {
                        patchIndices.Add(patchVertices.Count);
                        patchVertices.Add(grassVertices[i] + new Vector3(x - 4, 0f, z - 1));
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
            for (int z = 86; z <= 90; z++)
                for (int x = 24; x <= 28; x++) _constructionGround[z * RetailTownSize + x] = 0f;
            Debug.Log("[HalWell] removed " + removed + " well/base triangles and restored grass.");
        }
    }
}
