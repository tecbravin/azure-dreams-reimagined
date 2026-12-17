using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // TOWN capture: Monsbaiya OBJ region 121304..121338 (recess, backing, and front facade).
        private static readonly Vector3 CherrlWindowAnchor = new(14.5f, .325f, 56.02f);
        private static Vector3 CherrlWindowDropOrigin() => CherrlWindowAnchor + Vector3.up * 1.15f;

        private void RepairCherrlWindowFacade(GameObject town)
        {
            if (!town) return;
            var parent = town.transform.parent;
            if (!parent || parent.Find("Cherrl window facade repair")) return;

            const float minX = 13.999f, maxX = 15.001f;
            var replacements = new List<(MeshFilter Filter, Mesh Mesh)>();
            int removedTriangles = 0;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable) continue;
                var vertices = TownMeshScratch.Vertices(source);
                var toWorld = filter.transform.localToWorldMatrix; // one native call instead of three per triangle
                Mesh copy = null;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var triangles = TownMeshScratch.Triangles(source, sub);
                    List<int> kept = null;
                    for (int i = 0; i < triangles.Count; i += 3)
                    {
                        Vector3 a = toWorld.MultiplyPoint3x4(vertices[triangles[i]]);
                        Vector3 b = toWorld.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                        Vector3 c = toWorld.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                        Vector3 center = (a + b + c) / 3f;
                        bool frontPlane = Mathf.Abs(a.z - b.z) < .0005f && Mathf.Abs(a.z - c.z) < .0005f;
                        bool inFacadeBounds = center.x >= 14f && center.x <= 15f && center.y >= 0f && center.y <= 2.001f && center.z >= 55.99f && center.z <= 56.26f;
                        bool verticesFit = a.x >= minX && a.x <= maxX && b.x >= minX && b.x <= maxX && c.x >= minX && c.x <= maxX &&
                                           a.y >= -.001f && a.y <= 2.001f && b.y >= -.001f && b.y <= 2.001f && c.y >= -.001f && c.y <= 2.001f &&
                                           a.z >= 55.99f && a.z <= 56.26f && b.z >= 55.99f && b.z <= 56.26f && c.z >= 55.99f && c.z <= 56.26f;
                        if (frontPlane && inFacadeBounds && verticesFit)
                        {
                            kept ??= TownMeshScratch.Kept(triangles, i);
                            removedTriangles++;
                        }
                        else
                        {
                            if (kept == null) continue; // nothing removed so far: the submesh may stay as it is
                            kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                        }
                    }
                    if (kept != null)
                    {
                        if (!copy)
                        {
                            copy = Instantiate(source);
                            copy.name = source.name + " (Cherrl window opening)";
                        }
                        copy.SetTriangles(kept, sub, false);
                    }
                }
                if (copy) replacements.Add((filter, copy));
            }

            // Six triangles: lower wall, original window face and overlapping black backing.
            // Keep the captured awning at y2..3 exactly as on the adjacent houses.
            // Refuse to touch a different mesh or an already-patched/rebuilt town.
            if (removedTriangles == 0 || removedTriangles != 6)
            {
                foreach (var replacement in replacements) ReleaseCherrlFacadeObject(replacement.Mesh);
                return;
            }

            var stone = CherrlFacadeSourceTexture(town, "page_8_clut_29956");
            var window = CherrlFacadeSourceTexture(town, "page_8_clut_29957");
            var stoneShader = Shader.Find("AzureDreams/TownCaptured");
            var darkShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!stone || !window || !stoneShader || !darkShader)
            {
                foreach (var replacement in replacements) ReleaseCherrlFacadeObject(replacement.Mesh);
                return;
            }

            foreach (var replacement in replacements)
            {
                ReleaseTownMeshCopy(replacement.Filter.sharedMesh);
                replacement.Filter.sharedMesh = replacement.Mesh;
                _constructionGeometry.Add(replacement.Mesh);
            }

            var root = new GameObject("Cherrl window facade repair");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var parentScale = parent.lossyScale;
            root.transform.localScale = new Vector3(
                Mathf.Abs(parentScale.x) > .0001f ? 1f / parentScale.x : 1f,
                Mathf.Abs(parentScale.y) > .0001f ? 1f / parentScale.y : 1f,
                Mathf.Abs(parentScale.z) > .0001f ? 1f / parentScale.z : 1f);
            var stoneMaterial = new Material(stoneShader) { name = "page_8_clut_29956", mainTexture = stone };
            var windowMaterial = new Material(stoneShader) { name = "page_8_clut_29957", mainTexture = window };
            var darkMaterial = new Material(darkShader) { name = "Cherrl window dark recess" };
            if (darkMaterial.HasProperty("_BaseColor")) darkMaterial.SetColor("_BaseColor", new Color(.075f, .035f, .018f, 1f));
            if (darkMaterial.HasProperty("_Color")) darkMaterial.SetColor("_Color", new Color(.075f, .035f, .018f, 1f));
            if (darkMaterial.HasProperty("_Cull")) darkMaterial.SetFloat("_Cull", 0f);
            _constructionGeometry.Add(stoneMaterial); _constructionGeometry.Add(windowMaterial); _constructionGeometry.Add(darkMaterial);

            // Native neighbours: wall y0..1, window y1..2, awning y2..3.
            // Keep the original wall tile and the perimeter of its normal window tile;
            // omit only the curtain/glazing centre so Cherrl can appear in the opening.
            CherrlFacadeQuad(root.transform, "lower wall", new Vector3(14f, 0f, 56.04f), new Vector3(15f, 0f, 56.04f), new Vector3(15f, 1f, 56.04f), new Vector3(14f, 1f, 56.04f),
                new Vector2(.00195313f, .00195313f), new Vector2(.123047f, .00195313f), new Vector2(.123047f, .123047f), new Vector2(.00195313f, .123047f), stoneMaterial);
            CherrlFacadeQuad(root.transform, "window recess", new Vector3(14.08f, 1.08f, 55.94f), new Vector3(14.92f, 1.08f, 55.94f), new Vector3(14.92f, 1.92f, 55.94f), new Vector3(14.08f, 1.92f, 55.94f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up, darkMaterial);
            CherrlWindowFrameStrip(root.transform, "left stone jamb", 14f, 1.08f, 14.08f, 1.92f, windowMaterial);
            CherrlWindowFrameStrip(root.transform, "right stone jamb", 14.92f, 1.08f, 15f, 1.92f, windowMaterial);
            CherrlWindowFrameStrip(root.transform, "stone sill", 14f, 1f, 15f, 1.08f, windowMaterial);
            CherrlWindowFrameStrip(root.transform, "stone header", 14f, 1.92f, 15f, 2f, windowMaterial);
            var stoneUvA = new Vector2(.00195313f, .00195313f); var stoneUvB = new Vector2(.123047f, .00195313f);
            var stoneUvC = new Vector2(.123047f, .123047f); var stoneUvD = new Vector2(.00195313f, .123047f);
            CherrlFacadeQuad(root.transform, "left reveal", new Vector3(14.08f, 1.08f, 55.94f), new Vector3(14.08f, 1.08f, 56.04f), new Vector3(14.08f, 1.92f, 56.04f), new Vector3(14.08f, 1.92f, 55.94f), stoneUvA, stoneUvB, stoneUvC, stoneUvD, stoneMaterial);
            CherrlFacadeQuad(root.transform, "right reveal", new Vector3(14.92f, 1.08f, 56.04f), new Vector3(14.92f, 1.08f, 55.94f), new Vector3(14.92f, 1.92f, 55.94f), new Vector3(14.92f, 1.92f, 56.04f), stoneUvA, stoneUvB, stoneUvC, stoneUvD, stoneMaterial);
            _generated.Add(root);
        }

        private void CherrlWindowFrameStrip(Transform parent, string label, float x0, float y0, float x1, float y1, Material material)
        {
            // Monsbaiya.obj faces121304/121305: normal window tile, with U mirrored
            // across x14..15 and V ascending across y1..2. Preserve its frame pixels.
            Vector2 Uv(float x, float y) => new(Mathf.Lerp(.123047f, .00195313f, x - 14f), Mathf.Lerp(.126953f, .248047f, y - 1f));
            CherrlFacadeQuad(parent, label, new Vector3(x0, y0, 56.04f), new Vector3(x1, y0, 56.04f), new Vector3(x1, y1, 56.04f), new Vector3(x0, y1, 56.04f),
                Uv(x0, y0), Uv(x1, y0), Uv(x1, y1), Uv(x0, y1), material);
        }

        private static Texture2D CherrlFacadeSourceTexture(GameObject town, string materialName)
        {
            foreach (var renderer in town.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && material.mainTexture is Texture2D texture &&
                        (material.name.Replace(" (Instance)", "") == materialName || texture.name == materialName))
                        return texture;
            return null;
        }

        private static void ReleaseCherrlFacadeObject(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        private void CherrlFacadeQuad(Transform parent, string label, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var normal = Vector3.Cross(b - a, c - a).normalized;
            var mesh = new Mesh { name = "Cherrl facade " + label };
            mesh.vertices = new[] { parent.InverseTransformPoint(a), parent.InverseTransformPoint(b), parent.InverseTransformPoint(c), parent.InverseTransformPoint(d) };
            mesh.uv = new[] { uvA, uvB, uvC, uvD };
            mesh.normals = new[] { normal, normal, normal, normal };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            _constructionGeometry.Add(mesh);
        }
    }
}
