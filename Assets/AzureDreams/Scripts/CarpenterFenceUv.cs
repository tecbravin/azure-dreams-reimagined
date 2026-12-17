using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Restricts the HD timber crop to the carpenter and bar fences.
    public sealed class CarpenterFenceUv : MonoBehaviour
    {
        private readonly TownUvPatches _patches = new();

        internal void Configure(GameObject town, System.Func<Mesh, bool> generated = null)
        {
            if (_patches.Count != 0) return;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable || !filter.TryGetComponent<Renderer>(out var renderer)) continue;
                var materials = renderer.sharedMaterials;
                var vertices = TownMeshScratch.Vertices(source);
                var toWorld = filter.transform.localToWorldMatrix;
                var native = TownMeshScratch.Uv(source);
                var wood = new Dictionary<int, Vector2>();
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
                    var triangles = TownMeshScratch.Triangles(source, sub);
                    for (int t = 0; t < triangles.Count; t += 3)
                    {
                        var center = toWorld.MultiplyPoint3x4((vertices[triangles[t]] +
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
                        }
                    }
                }
                _patches.Add(filter, native, wood, " carpenter fence UV", generated);
            }
            Refresh();
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; }
        private void Refresh() => _patches.Refresh();
        private void OnDestroy() => _patches.Release();
    }
}
