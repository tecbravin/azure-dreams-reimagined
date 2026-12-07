using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Uses a clean stone crop on the horizontal well rims in Redesigned.
    public sealed class TownWellRimUv : MonoBehaviour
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
                    if (name != "page_137_clut_28736") continue;
                    var triangles = source.GetTriangles(sub);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        bool rim = true;
                        for (int k = 0; k < 3; k++)
                        {
                            int index = triangles[t+k];
                            var p = filter.transform.TransformPoint(vertices[index]);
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
                            changed = true;
                        }
                    }
                }
                if (!changed) continue;
                var mesh = Instantiate(source);
                mesh.name = source.name + " stone well rim UV";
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
