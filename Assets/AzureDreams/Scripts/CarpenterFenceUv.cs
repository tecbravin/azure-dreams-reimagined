using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // HD UV corrections for the captured page 8 fences and residential walls.
    public sealed class CarpenterFenceUv : MonoBehaviour
    {
        private readonly TownUvPatches _patches = new();

        private Mesh _archMesh;
        private MeshRenderer _arches;
        private Mesh _slatMesh;
        private MeshRenderer _slats;

        internal void Configure(GameObject town, System.Func<Mesh, bool> generated = null)
        {
            if (_patches.Count != 0) return;
            Material fenceWood = null;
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
                        case "page_8_clut_29957":
                            if (!_archMesh)
                                BuildArchCorners(source, sub, vertices, native, toWorld, materials[sub]);
                            MapResidenceWalls(source, sub, vertices, native, toWorld, wood);
                            continue;
                        case "page_8_clut_29769": fenceWood ??= materials[sub]; origin = new Vector2(160.5f,64.5f); width = 15f; break;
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
            if (fenceWood) BuildFenceSlats(fenceWood);
            Refresh();
        }

        // Fill the long gaps between captured posts with visual wooden bars.
        // The central entrance gaps stay open, and these bars have no collider.
        private void BuildFenceSlats(Material material)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var toLocal = transform.worldToLocalMatrix;
            var normalMatrix = transform.localToWorldMatrix.transpose;

            void RunX(float z, float from, float to)
            {
                for (float x = from + .25f; x < to - .1f; x += .5f)
                    Box(x, .02f, z, .105f, 1.21f, .105f);
            }
            void RunZ(float x, float from, float to)
            {
                for (float z = from + .25f; z < to - .1f; z += .5f)
                    Box(x, .02f, z, .105f, 1.21f, .105f);
            }
            void Box(float x, float y, float z, float w, float h, float d)
            {
                var a = new Vector3(x-w*.5f,y,z-d*.5f);
                var b = new Vector3(x+w*.5f,y,z-d*.5f);
                var c = new Vector3(x+w*.5f,y,z+d*.5f);
                var e = new Vector3(x-w*.5f,y,z+d*.5f);
                var up = Vector3.up*h;
                Face(a+up,e+up,c+up,b+up);
                Face(a,b,c,e);
                Face(b,a,a+up,b+up);
                Face(c,b,b+up,c+up);
                Face(e,c,c+up,e+up);
                Face(a,e,e+up,a+up);

                void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
                {
                    var n = Vector3.Cross(p1-p0,p2-p0).normalized;
                    if (toLocal.determinant < 0f) (p1,p3) = (p3,p1);
                    int start = vertices.Count;
                    vertices.Add(toLocal.MultiplyPoint3x4(p0));
                    vertices.Add(toLocal.MultiplyPoint3x4(p1));
                    vertices.Add(toLocal.MultiplyPoint3x4(p2));
                    vertices.Add(toLocal.MultiplyPoint3x4(p3));
                    for (int i=0;i<4;i++) normals.Add(normalMatrix.MultiplyVector(n).normalized);
                    uv.Add(new Vector2(36f,195f)/256f);
                    uv.Add(new Vector2(59f,195f)/256f);
                    uv.Add(new Vector2(59f,220f)/256f);
                    uv.Add(new Vector2(36f,220f)/256f);
                    triangles.Add(start); triangles.Add(start+1); triangles.Add(start+2);
                    triangles.Add(start); triangles.Add(start+2); triangles.Add(start+3);
                }
            }

            foreach (float z in new[] { 63.5f, 69.5f })
            {
                RunX(z, 79.5f, 82f);
                RunX(z, 86f, 88.5f);
            }
            RunZ(79.5f, 64f, 69f);
            RunZ(88.5f, 64f, 69f);
            RunX(81.5f, 93.5f, 96f);
            RunX(81.5f, 100f, 102.5f);

            _slatMesh = new Mesh { name = "Redesigned wooden fence slats", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _slatMesh.SetVertices(vertices);
            _slatMesh.SetNormals(normals);
            _slatMesh.SetUVs(0, uv);
            _slatMesh.SetTriangles(triangles, 0, false);
            var child = new GameObject("Redesigned wooden fence slats");
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = _slatMesh;
            _slats = child.AddComponent<MeshRenderer>();
            _slats.sharedMaterial = material;
        }

        // Fill only the missing corners of the rectangular opening. Continue the
        // mirrored UVs of the stone arch on page 8 across the original lintel.
        private void BuildArchCorners(Mesh source, int sub, List<Vector3> vertices,
            List<Vector2> uv, Matrix4x4 toWorld, Material stone)
        {
            var indices = TownMeshScratch.Triangles(source, sub);
            var centers = new HashSet<Vector2Int>();
            for (int t = 0; t < indices.Count; t++)
            {
                int i = indices[t];
                if ((uv[i] * 256f - new Vector2(63.5f, 55.5f)).sqrMagnitude > .01f) continue;
                var p = toWorld.MultiplyPoint3x4(vertices[i]);
                int x = Mathf.RoundToInt(p.x), z = Mathf.RoundToInt(p.z);
                if (Mathf.Abs(p.y - 1.75f) < .001f && TownHouseDoor.HasStoneArch(x, z))
                    centers.Add(new Vector2Int(x, z));
            }
            if (centers.Count == 0) return;
            _archMesh = MakeArchCorners(centers, transform.worldToLocalMatrix);
            var trim = new GameObject("Residence arch stones");
            trim.transform.SetParent(transform, false);
            trim.AddComponent<MeshFilter>().sharedMesh = _archMesh;
            _arches = trim.AddComponent<MeshRenderer>();
            _arches.sharedMaterial = stone;
        }

        private static Mesh MakeArchCorners(HashSet<Vector2Int> centers, Matrix4x4 toLocal)
        {
            var points = new List<Vector3>();
            var coords = new List<Vector2>();
            var faces = new List<int>();
            foreach (var center in centers)
            for (int side = -1; side <= 1; side += 2)
            {
                void Add(float x, float drop, float overlap = 0)
                {
                    points.Add(toLocal.MultiplyPoint3x4(new Vector3(center.x + side*x, 1.75f-drop+overlap, center.y+.003f)));
                    coords.Add(new Vector2(63.5f - 30f*x - 4f*drop, 56.4f + 16f*drop) / 256f);
                }
                int corner = points.Count;
                // Mirror stone above the black atlas cutout, covering its filtered edge.
                Add(.5f, 0, .026f);
                Add(0, 0, .026f);
                for (int step = 0; step <= 10; step++)
                {
                    float x = step * .05f;
                    Add(x, .64f - Mathf.Sqrt(.64f*.64f - x*x));

                    faces.Add(corner);
                    faces.Add(corner + step + 1);
                    faces.Add(corner + step + 2);
                }
            }
            var mesh = new Mesh { name = "Residence arch stones" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, coords);
            mesh.SetTriangles(faces, 0);
            return mesh;
        }

        // Keep just the two panels flanking the doorway. The next tile down
        // in the HD atlas is plain plaster. Leave the doorway UVs untouched.
        private static void MapResidenceWalls(Mesh source, int sub, List<Vector3> vertices,
            List<Vector2> native, Matrix4x4 toWorld, Dictionary<int, Vector2> changes)
        {
            var indices = TownMeshScratch.Triangles(source, sub);
            for (int t = 0; t < indices.Count; t += 3)
            {
                int a = indices[t], b = indices[t+1], c = indices[t+2];
                if (native[a].x >= .125f || native[b].x >= .125f || native[c].x >= .125f) continue;
                var center = toWorld.MultiplyPoint3x4((vertices[a] + vertices[b] + vertices[c]) / 3f);
                int x = Mathf.FloorToInt(center.x), z = Mathf.RoundToInt(center.z);
                if (center.y < 2f && Mathf.Abs(center.z - z) < .001f &&
                    (TownHouseDoor.HasStoneArch(x + 2, z) || TownHouseDoor.HasStoneArch(x - 1, z))) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = indices[t+k];
                    changes[i] = native[i] - new Vector2(0f,.125f);
                }
            }
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; }
        private void Refresh()
        {
            _patches.Refresh();
            if (_arches) _arches.enabled = AssetMode.IsReimagined;
            if (_slats) _slats.enabled = AssetMode.IsReimagined;
        }
        private void OnDestroy()
        {
            _patches.Release();
            if (_archMesh)
            {
                if (Application.isPlaying) Destroy(_archMesh);
                else DestroyImmediate(_archMesh);
            }
            if (_slatMesh)
            {
                if (Application.isPlaying) Destroy(_slatMesh);
                else DestroyImmediate(_slatMesh);
            }
        }
    }
}
