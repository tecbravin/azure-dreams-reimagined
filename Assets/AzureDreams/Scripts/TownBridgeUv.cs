using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Keeps bridge masonry away from roof, ornament and prop islands in Redesigned.
    public sealed class TownBridgeUv : MonoBehaviour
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
                    bool arch = name == "page_7_clut_29634" || name == "page_7_clut_30019";
                    bool edge = name == "page_7_clut_29633";
                    bool bank = name == "page_137_clut_28800" || name == "page_137_clut_28872";
                    if (!arch && !edge && !bank) continue;
                    var triangles = source.GetTriangles(sub);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        bool bridge = true;
                        for (int k = 0; k < 3; k++)
                        {
                            int index = triangles[t+k];
                            var p = filter.transform.TransformPoint(vertices[index]);
                            var uv = native[index] * 256f;
                            // Captured Monsbaiya.obj: two canal spans and the small garden bridge.
                            bool canal = p.x >= 54.99f && p.x <= 62.01f &&
                                ((p.z >= 82.49f && p.z <= 85.51f) || (p.z >= 100.49f && p.z <= 103.51f));
                            bool small = p.x >= 56.99f && p.x <= 60.01f && p.z >= 74.99f && p.z <= 78.01f;
                            bridge &= (canal || (bank && small)) && p.y >= -1.01f && p.y <= 2.51f &&
                                (bank ? uv.x >= 64f && uv.x <= 96f && uv.y >= 192f :
                                 edge ? uv.x >= 128f && uv.x <= 160f && uv.y >= 229f && uv.y <= 239f :
                                 uv.x >= 160f && uv.x <= 192f && uv.y >= 224f);
                        }
                        if (!bridge) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int i = triangles[t+k];
                            var uv = native[i] * 256f;
                            float u = Mathf.Clamp01((uv.x - (bank ? 64.5f : edge ? 128.5f : 160.5f)) / 31f);
                            float v = Mathf.Clamp01((uv.y - (bank ? 192.5f : edge ? 229.5f : 224.5f)) / (bank ? 63f : edge ? 9f : 31f));
                            // Clean rectangular masonry crops, inset from adjacent atlas islands.
                            wood[i] = bank
                                ? new Vector2(Mathf.Lerp(130f,157f,u), Mathf.Lerp(140f,154f,v)) / 256f
                                : new Vector2(Mathf.Lerp(162f,189f,u), Mathf.Lerp(195f,220f,v)) / 256f;
                            changed = true;
                        }
                    }
                }
                if (!changed) continue;
                var mesh = Instantiate(source);
                mesh.name = source.name + " stone bridge UV";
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
