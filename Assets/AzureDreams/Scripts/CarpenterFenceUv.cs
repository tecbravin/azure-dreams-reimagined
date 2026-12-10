using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Restricts the HD timber crop to the carpenter and bar fences.
    public sealed class CarpenterFenceUv : MonoBehaviour
    {
        private sealed class Patch
        {
            internal MeshFilter filter;
            internal Mesh original, mesh;
            internal Vector2[] native, wood;
        }
        private readonly List<Patch> _patches = new();

        internal void Configure(GameObject town)
        {
            if (_patches.Count != 0) return;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable || !filter.TryGetComponent<Renderer>(out var renderer)) continue;
                var materials = renderer.sharedMaterials;
                var vertices = source.vertices;
                var native = source.uv;
                var wood = (Vector2[])native.Clone();
                bool changed = false;
                for (int sub = 0; sub < source.subMeshCount && sub < materials.Length; sub++)
                {
                    if (!materials[sub]) continue;
                    string name = materials[sub].name.Replace(" (Instance)", "");
                    Vector2 origin;
                    float width;
                    switch (name)
                    {
                        case "page_8_clut_29769": origin = new Vector2(160.5f,64.5f); width = 15f; break;
                        case "page_8_clut_29771": origin = new Vector2(160.5f,32.5f); width = 15f; break;
                        case "page_8_clut_29772": origin = new Vector2(176.5f,32.5f); width = 15f; break;
                        default: continue;
                    }
                    var triangles = source.GetTriangles(sub);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        var center = filter.transform.TransformPoint((vertices[triangles[t]] +
                            vertices[triangles[t+1]] + vertices[triangles[t+2]]) / 3f);
                        // Captured Monsbaiya.obj: carpenter lot and the bar's front fence.
                        // Bar identity: retail Doors/placements.json, Interior_20_bar at (98,80).
                        bool carpenter = center.x >= 78.9f && center.x <= 89.1f &&
                            center.z >= 62.9f && center.z <= 69.9f;
                        bool bar = center.x >= 92.9f && center.x <= 103.1f &&
                            center.z >= 80.9f && center.z <= 82.1f;
                        if ((!carpenter && !bar) || center.y < 0f || center.y > 1.45f) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int i = triangles[t+k];
                            var uv = native[i] * 256f;
                            wood[i] = new Vector2(Mathf.Lerp(36f,59f,Mathf.Clamp01((uv.x-origin.x)/width)),
                                Mathf.Lerp(195f,220f,Mathf.Clamp01((uv.y-origin.y)/31f))) / 256f;
                            changed = true;
                        }
                    }
                }
                if (!changed) continue;
                var mesh = Instantiate(source);
                mesh.name = source.name + " carpenter fence UV";
                _patches.Add(new Patch { filter=filter, original=source, mesh=mesh, native=native, wood=wood });
                filter.sharedMesh = mesh;
            }
            Refresh();
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; }
        private void Refresh()
        {
            foreach (var patch in _patches)
                if (patch.mesh) patch.mesh.uv = AssetMode.IsReimagined ? patch.wood : patch.native;
        }
        private void OnDestroy()
        {
            foreach (var patch in _patches)
            {
                if (patch.filter && patch.filter.sharedMesh == patch.mesh) patch.filter.sharedMesh = patch.original;
                if (!patch.mesh) continue;
                if (Application.isPlaying) Destroy(patch.mesh); else DestroyImmediate(patch.mesh);
            }
        }
    }
}
