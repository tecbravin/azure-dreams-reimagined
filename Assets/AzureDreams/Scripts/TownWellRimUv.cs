using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Uses a clean stone crop on the horizontal well rims in Redesigned.
    public sealed class TownWellRimUv : MonoBehaviour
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
                    if (name != "page_137_clut_28736") continue;
                    var triangles = TownMeshScratch.Triangles(source, sub);
                    for (int t = 0; t < triangles.Count; t += 3)
                    {
                        bool rim = true;
                        for (int k = 0; k < 3; k++)
                        {
                            int index = triangles[t+k];
                            var p = toWorld.MultiplyPoint3x4(vertices[index]);
                            var uv = native[index] * 256f;
                            rim &= Mathf.Abs(p.y - .5f) < .002f && uv.x >= 0f && uv.x <= 32f &&
                                uv.y >= 129f && uv.y <= 144f;
                        }
                        if (!rim) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int i = triangles[t+k];
                            var uv = native[i] * 256f;
                            wood[i] = new Vector2(Mathf.Lerp(1f,30f,Mathf.Clamp01((uv.x-.5f)/31f)),
                                Mathf.Lerp(147f,158f,Mathf.Clamp01((uv.y-129.5f)/14f))) / 256f;
                        }
                    }
                }
                _patches.Add(filter, native, wood, " stone well rim UV", generated);
            }
            Refresh();
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; }
        private void Refresh() => _patches.Refresh();
        private void OnDestroy() => _patches.Release();
    }
}
