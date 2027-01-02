using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    // Reimagined bridges use one small seamless masonry tile. Split only the captured masonry
    // faces into a dedicated submesh so UVs from atlas islands cannot leave colored patches.
    // Classic keeps the original triangles, materials, UVs and geometry unchanged.
    public sealed class TownBridgeUv : MonoBehaviour
    {
        private const string MasonryResource = "Town/BridgeMasonry";
        private const float TileScale = .8f;

        private sealed class Patch
        {
            internal MeshFilter filter;
            internal Mesh original, mesh;
            internal Material[] originalMaterials;
            internal Material masonryMaterial;
            internal int[][] classicTriangles, redesignedTriangles;
            internal int[] masonryTriangles;
        }

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private readonly List<Patch> _patches = new();

        internal void Configure(GameObject town, Action<Mesh> release = null)
        {
            if (_patches.Count != 0 || !town) return;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable || !filter.TryGetComponent<Renderer>(out var renderer)) continue;
                var materials = renderer.sharedMaterials;
                if (materials.Length < source.subMeshCount) continue;

                Material sourceMasonry = null;
                for (int i = 0; i < source.subMeshCount && i < materials.Length; i++)
                    if (IsMasonryMaterial(MaterialName(materials[i])) && materials[i].HasProperty(MainTex))
                    {
                        sourceMasonry = materials[i];
                        if (MaterialName(materials[i]) == "page_11_clut_28682") break;
                    }
                if (!sourceMasonry) continue;

                var duplicatedVertices = TownMeshScratch.Vertices(source);
                int vertexCount = duplicatedVertices.Count;
                var toWorld = filter.transform.localToWorldMatrix;
                var duplicatedUv = TownMeshScratch.Uv(source);
                if (vertexCount == 0 || duplicatedUv.Count != vertexCount) continue;
                var classic = new int[source.subMeshCount][];
                var redesigned = new int[source.subMeshCount][];
                var stoneIndices = new List<int>();
                // The lists are the mesh's own data; the duplicated stone corners are appended to them.
                var extendedNormals = TownMeshScratch.Normals(source);
                var extendedColors = TownMeshScratch.Colors(source);
                var extendedTangents = TownMeshScratch.Tangents(source);
                if (extendedNormals.Count != vertexCount) extendedNormals = null;
                if (extendedColors.Count != vertexCount) extendedColors = null;
                if (extendedTangents.Count != vertexCount) extendedTangents = null;
                var extraUv = new List<Vector4>[7];
                for (int channel = 1; channel < 8; channel++)
                {
                    if (!source.HasVertexAttribute(VertexAttribute.TexCoord0 + channel)) continue;
                    var values = new List<Vector4>();
                    source.GetUVs(channel, values);
                    if (values.Count == vertexCount) extraUv[channel - 1] = values;
                }

                bool changed = false;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    // The other surfaces are the same in both styles and stay null.
                    if (source.GetTopology(sub) != MeshTopology.Triangles ||
                        sub >= materials.Length || !IsMasonryMaterial(MaterialName(materials[sub]))) continue;
                    var triangles = source.GetTriangles(sub);

                    var classicSubmesh = new List<int>(triangles.Length);
                    var redesignedSubmesh = new List<int>(triangles.Length);
                    string materialName = MaterialName(materials[sub]);
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                        Vector3 wa = toWorld.MultiplyPoint3x4(duplicatedVertices[a]);
                        Vector3 wb = toWorld.MultiplyPoint3x4(duplicatedVertices[b]);
                        Vector3 wc = toWorld.MultiplyPoint3x4(duplicatedVertices[c]);
                        if (!IsBridgeMasonryFace(materialName, wa, wb, wc, duplicatedUv[a], duplicatedUv[b], duplicatedUv[c]))
                        {
                            classicSubmesh.Add(a); classicSubmesh.Add(b); classicSubmesh.Add(c);
                            redesignedSubmesh.Add(a); redesignedSubmesh.Add(b); redesignedSubmesh.Add(c);
                            continue;
                        }

                        changed = true;
                        classicSubmesh.Add(a); classicSubmesh.Add(b); classicSubmesh.Add(c);
                        Vector3 faceNormal = Vector3.Cross(wb - wa, wc - wa).normalized;
                        AddMasonryVertex(a, wa, faceNormal, duplicatedVertices,
                            duplicatedUv, extendedNormals, extendedColors, extendedTangents, extraUv, stoneIndices);
                        AddMasonryVertex(b, wb, faceNormal, duplicatedVertices,
                            duplicatedUv, extendedNormals, extendedColors, extendedTangents, extraUv, stoneIndices);
                        AddMasonryVertex(c, wc, faceNormal, duplicatedVertices,
                            duplicatedUv, extendedNormals, extendedColors, extendedTangents, extraUv, stoneIndices);
                    }
                    classic[sub] = classicSubmesh.ToArray();
                    redesigned[sub] = redesignedSubmesh.ToArray();
                }
                if (!changed || stoneIndices.Count == 0) continue;

                // Raised, tapered voussoirs along the measured lower arch (Art67).
                // Emit once per visible side, only in the replacement stone submesh.
                int captured = stoneIndices.Count;
                var sides = new HashSet<int>();
                var inverse = toWorld.inverse;
                for (int i = 0; i < captured; i += 3)
                {
                    int sample = stoneIndices[i];
                    var v = toWorld.MultiplyPoint3x4(duplicatedVertices[sample]);
                    int side = Mathf.RoundToInt(v.z * 2);
                    bool gardenBridge = v.x >= 56.99f && v.x <= 60.01f &&
                        v.z >= 74.99f && v.z <= 78.01f;
                    if (gardenBridge ? side != 150 && side != 156 :
                        side != 165 && side != 171 && side != 201 && side != 207) continue;
                    if (!sides.Add(side)) continue;
                    var front = side == 150 || side == 165 || side == 201 ? Vector3.back : Vector3.forward;
                    Vector3 Arch(float t, float rise, float depth)
                    {
                        if (gardenBridge)
                        {
                            // The small garden span is half the canal span. Follow its captured
                            // side faces with a shallow arch so the stone joints stay inside the
                            // original bridge silhouette and clear the walkable deck.
                            float x = 1.35f * t;
                            return new Vector3(58.5f + x, .88f - .40f*x*x + rise, side*.5f) + front*depth;
                        }
                        float canalX = 3.02f * t;
                        return new Vector3(58.5f + canalX, 1.245f - .101f*canalX*canalX + rise, side*.5f) + front*depth;
                    }
                    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                    {
                        if (front.z < 0) (b,d) = (d,b);
                        var n = Vector3.Cross(b-a,c-a).normalized;
                        int first = duplicatedVertices.Count;
                        void Corner(Vector3 pos)
                        {
                            AddMasonryVertex(sample,pos,n,duplicatedVertices,duplicatedUv,extendedNormals,
                                extendedColors,extendedTangents,extraUv,stoneIndices);
                            duplicatedVertices[duplicatedVertices.Count-1] = inverse.MultiplyPoint3x4(pos);
                            if (extendedNormals != null) extendedNormals[extendedNormals.Count-1] = toWorld.transpose.MultiplyVector(n).normalized;
                        }
                        // The town root mirrors Z. Keep local winding aligned with the normals.
                        Corner(a);
                        if (toWorld.determinant < 0f) { Corner(d); Corner(c); Corner(b); }
                        else { Corner(b); Corner(c); Corner(d); }
                        stoneIndices.Insert(stoneIndices.Count-1, first);
                        stoneIndices.Insert(stoneIndices.Count-1, first+2);
                    }
                    int blockHalfCount = gardenBridge ? 4 : 8;
                    for (int k=-blockHalfCount;k<=blockHalfCount;k++)
                    {
                        float denominator = blockHalfCount + .5f;
                        float l=(k-.48f)/denominator, r=(k+.48f)/denominator;
                        float h=k==0?(gardenBridge?.34f:.48f):(gardenBridge?.19f:.27f);
                        float depth=k==0?(gardenBridge?.105f:.14f):(gardenBridge?.065f:.085f);
                        var a=Arch(l,0,depth); var b=Arch(r,0,depth);
                        var c=Arch(r,h,depth); var d=Arch(l,h,depth);
                        var back=front*(depth+.01f);
                        Quad(a,b,c,d); Quad(d,c,c-back,d-back); Quad(b,a,a-back,b-back);
                        Quad(a,d,d-back,a-back); Quad(c,b,b-back,c-back);
                    }
                }

                var mesh = Instantiate(source);
                mesh.name = source.name + " continuous bridge masonry";
                if (duplicatedVertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(duplicatedVertices);
                mesh.SetUVs(0, duplicatedUv);
                if (extendedNormals != null) mesh.SetNormals(extendedNormals);
                if (extendedColors != null) mesh.SetColors(extendedColors);
                if (extendedTangents != null) mesh.SetTangents(extendedTangents);
                for (int channel = 1; channel < 8; channel++)
                    if (extraUv[channel - 1] != null) mesh.SetUVs(channel, extraUv[channel - 1]);
                mesh.subMeshCount = source.subMeshCount + 1;
                if (mesh.indexFormat != source.indexFormat) // the copy keeps its indices otherwise; Refresh sets the bridge ones
                    for (int sub = 0; sub < source.subMeshCount; sub++)
                        if (classic[sub] == null) mesh.SetTriangles(TownMeshScratch.Triangles(source, sub), sub, false);
                        else mesh.SetTriangles(classic[sub], sub, false);

                var masonryMaterial = new Material(sourceMasonry)
                {
                    name = "Bridge continuous masonry (Reimagined)",
                    hideFlags = HideFlags.HideAndDontSave
                };
                // Keep the catalog from treating this new tile as the original atlas texture.
                // TownExteriorArtView swaps registered atlas materials; this one is already
                // bound explicitly from Reimagined/Town/BridgeMasonry by Refresh().
                masonryMaterial.SetTexture(MainTex, Texture2D.whiteTexture);
                masonryMaterial.SetTextureOffset(MainTex, Vector2.zero);
                masonryMaterial.SetTextureScale(MainTex, Vector2.one);
                var expandedMaterials = new Material[source.subMeshCount + 1];
                Array.Copy(materials, expandedMaterials, source.subMeshCount);
                expandedMaterials[expandedMaterials.Length - 1] = masonryMaterial;
                _patches.Add(new Patch
                {
                    filter = filter, original = source, mesh = mesh,
                    originalMaterials = materials, masonryMaterial = masonryMaterial,
                    classicTriangles = classic, redesignedTriangles = redesigned,
                    masonryTriangles = stoneIndices.ToArray()
                });
                filter.sharedMesh = mesh;
                renderer.sharedMaterials = expandedMaterials;
                release?.Invoke(source); // destroyed when it was one of the game's own copies
            }
            Refresh();
        }

        private static string MaterialName(Material material) =>
            material ? material.name.Replace(" (Instance)", "") : string.Empty;

        private static bool IsMasonryMaterial(string name) =>
            name == "page_7_clut_29633" || name == "page_7_clut_29634" || name == "page_7_clut_30019" ||
            name == "page_11_clut_28682" || name == "page_137_clut_28800" || name == "page_137_clut_28872";

        private static bool IsBridgeMasonryFace(string material, Vector3 a, Vector3 b, Vector3 c,
            Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            if (!InBridge(a) || !InBridge(b) || !InBridge(c)) return false;
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < .0001f) return false;

            // Restrict each source atlas to the masonry island identified in the captured UVs.
            // Page 11 contains the small bridge blockwork; page 7/137 hold canal-bridge stone.
            float minX = Mathf.Min(uvA.x, Mathf.Min(uvB.x, uvC.x)) * 256f;
            float maxX = Mathf.Max(uvA.x, Mathf.Max(uvB.x, uvC.x)) * 256f;
            float minY = Mathf.Min(uvA.y, Mathf.Min(uvB.y, uvC.y)) * 256f;
            float maxY = Mathf.Max(uvA.y, Mathf.Max(uvB.y, uvC.y)) * 256f;
            if (material == "page_11_clut_28682")
                return minX >= 31f && maxX <= 65f && minY >= 159f && maxY <= 256f;
            if (material == "page_137_clut_28800" || material == "page_137_clut_28872")
                return minX >= 63f && maxX <= 97f && minY >= 191f && maxY <= 256f;
            if (material == "page_7_clut_29633")
                return minX >= 127f && maxX <= 161f && minY >= 228f && maxY <= 240f;
            return minX >= 159f && maxX <= 193f && minY >= 223f;
        }

        private static bool InBridge(Vector3 point)
        {
            // Captured Monsbaiya.obj: two canal spans and the small garden bridge.
            bool canal = point.x >= 54.99f && point.x <= 62.01f &&
                ((point.z >= 82.49f && point.z <= 85.51f) || (point.z >= 100.49f && point.z <= 103.51f));
            bool small = point.x >= 56.99f && point.x <= 60.01f && point.z >= 74.99f && point.z <= 78.01f;
            return (canal || small) && point.y >= -1.01f && point.y <= 2.51f;
        }

        private static void AddMasonryVertex(int sourceIndex, Vector3 world, Vector3 faceNormal,
            List<Vector3> vertices, List<Vector2> uv,
            List<Vector3> normals, List<Color32> colors, List<Vector4> tangents,
            List<Vector4>[] extraUv, List<int> triangles)
        {
            int index = vertices.Count;
            vertices.Add(vertices[sourceIndex]);
            uv.Add(ProjectMasonryUv(world, faceNormal));
            if (normals != null) normals.Add(normals[sourceIndex]);
            if (colors != null) colors.Add(colors[sourceIndex]);
            if (tangents != null) tangents.Add(tangents[sourceIndex]);
            for (int channel = 0; channel < extraUv.Length; channel++)
                if (extraUv[channel] != null) extraUv[channel].Add(extraUv[channel][sourceIndex]);
            triangles.Add(index);
        }

        private static Vector2 ProjectMasonryUv(Vector3 world, Vector3 normal)
        {
            Vector2 plane;
            if (Mathf.Abs(normal.y) >= Mathf.Max(Mathf.Abs(normal.x), Mathf.Abs(normal.z)))
                plane = new Vector2(world.x, world.z);
            else if (Mathf.Abs(normal.x) >= Mathf.Abs(normal.z))
                plane = new Vector2(world.z, world.y);
            else
                plane = new Vector2(world.x, world.y);
            return plane * TileScale;
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; }

        private void Refresh()
        {
            bool redesigned = AssetMode.IsReimagined;
            Texture2D texture = redesigned ? AssetMode.Load<Texture2D>(MasonryResource) : null;
            foreach (var patch in _patches)
            {
                if (!patch.mesh) continue;
                // Only the few masonry surfaces differ between the styles (the others are null).
                for (int sub = 0; sub < patch.classicTriangles.Length; sub++)
                    if (patch.classicTriangles[sub] != patch.redesignedTriangles[sub]) patch.mesh.SetTriangles(redesigned ? patch.redesignedTriangles[sub] : patch.classicTriangles[sub], sub, false);
                patch.mesh.SetTriangles(redesigned ? patch.masonryTriangles : Array.Empty<int>(), patch.classicTriangles.Length, false);
                patch.mesh.RecalculateBounds();
                if (patch.masonryMaterial)
                {
                    var masonryTexture = texture ? texture : Texture2D.whiteTexture;
                    patch.masonryMaterial.SetTexture(MainTex, masonryTexture);
                    // URP/Lit samples _BaseMap; setting only the legacy alias _MainTex
                    // leaves the dedicated HD masonry material showing the default gray.
                    if (patch.masonryMaterial.HasProperty(BaseMap))
                        patch.masonryMaterial.SetTexture(BaseMap, masonryTexture);
                }
            }
        }

        internal bool Owns(Mesh mesh)
        {
            foreach (var patch in _patches) if (patch.mesh == mesh) return true;
            return false;
        }

        /// <summary>The Redesigned faces of a masonry surface after their edges were rounded.</summary>
        internal void Soften(Mesh mesh, int surface, int[] triangles)
        {
            foreach (var patch in _patches)
            {
                if (patch.mesh != mesh) continue;
                if (surface == patch.classicTriangles.Length) patch.masonryTriangles = triangles;
                else if (patch.classicTriangles[surface] != null) patch.redesignedTriangles[surface] = triangles;
            }
        }

        private void OnDestroy()
        {
            foreach (var patch in _patches)
            {
                if (patch.original && patch.filter && patch.filter.sharedMesh == patch.mesh)
                {
                    patch.filter.sharedMesh = patch.original;
                    if (patch.filter.TryGetComponent<Renderer>(out var renderer)) renderer.sharedMaterials = patch.originalMaterials;
                }
                if (patch.mesh)
                {
                    if (Application.isPlaying) Destroy(patch.mesh); else DestroyImmediate(patch.mesh);
                }
                if (patch.masonryMaterial)
                {
                    if (Application.isPlaying) Destroy(patch.masonryMaterial); else DestroyImmediate(patch.masonryMaterial);
                }
            }
        }
    }
}
