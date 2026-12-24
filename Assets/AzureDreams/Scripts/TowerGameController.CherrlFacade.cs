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
            BuildCherrlCasement(root.transform, windowMaterial, darkMaterial);
            _generated.Add(root);
        }

        private void BuildCherrlCasement(Transform parent, Material window, Material dark)
        {
            // Inner edge of page_8_clut_29957, measured on the 320px reference
            // tile. The lattice and the opening share the same semicircular head.
            const float radius = .21875f, sill = .2f, spring = .64f;
            const float left = .5f - radius, right = .5f + radius;
            const int steps = 20;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            Vector3 Point(float x, float y, float depth = 0f) => new(x, y, depth);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int j = i; j < i+4; j++)
                {
                    var p = vertices[j];
                    uv.Add(new Vector2(31.5f - 31f*p.x, 32.5f + 31f*p.y) / 256f);
                }
                faces.Add(i); faces.Add(i+1); faces.Add(i+2);
                faces.Add(i); faces.Add(i+2); faces.Add(i+3);
            }
            Transform Finish(string label, Material material)
            {
                var mesh = new Mesh { name = "Cherrl " + label };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateNormals();
                _constructionGeometry.Add(mesh);
                var go = new GameObject(label);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(14f, 1f, 56.04f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                vertices.Clear(); uv.Clear(); faces.Clear();
                return go.transform;
            }
            Vector3 Crown(int i)
            {
                float angle = Mathf.PI * i / steps;
                return Point(.5f - radius * Mathf.Cos(angle), spring + radius * Mathf.Sin(angle));
            }
            void Panel(float depth)
            {
                for (int i = 0; i < steps; i++)
                {
                    var a = Crown(i);
                    var b = Crown(i+1);
                    Quad(Point(a.x,sill,depth), Point(b.x,sill,depth),
                        Point(b.x,b.y,depth), Point(a.x,a.y,depth));
                }
            }
            void Edge(Vector3 a, Vector3 b, float depth)
            {
                var offset = Vector3.back * depth;
                Quad(a, b, b+offset, a+offset);
            }
            void Rim(float depth)
            {
                Edge(Point(left,sill), Point(right,sill), depth);
                Edge(Point(right,sill), Crown(steps), depth);
                Edge(Crown(0), Point(left,sill), depth);
                for (int i = 0; i < steps; i++) Edge(Crown(i+1), Crown(i), depth);
            }

            Quad(Point(0,0), Point(1,0), Point(1,sill), Point(0,sill));
            Quad(Point(0,sill), Point(left,sill), Point(left,1), Point(0,1));
            Quad(Point(right,sill), Point(1,sill), Point(1,1), Point(right,1));
            for (int i = 0; i < steps; i++)
            {
                var a = Crown(i);
                var b = Crown(i+1);
                Quad(a, b, Point(b.x,1), Point(a.x,1));
            }
            Rim(.10f);
            Finish("arched stone surround", window);
            Panel(-.10f);
            Finish("arched recess", dark);

            // Shut like the neighbours' windows; it only opens while Cherrl stands there (SetCherrlCasement).
            Panel(0);
            Panel(-.025f);
            Rim(.025f);
            _cherrlCasement = Finish("lattice", window);
            _cherrlCasementShut = _cherrlCasement.localPosition;
            _cherrlCasementHinge = Point(left, sill);
            SetCherrlCasement(false);
        }

        private Transform _cherrlCasement;
        private Vector3 _cherrlCasementShut, _cherrlCasementHinge;

        /// <summary>Open, the leaf hangs away from the front door, clear of Cherrl; an open window without her was a black hole.</summary>
        private void SetCherrlCasement(bool open)
        {
            if (!_cherrlCasement) return;
            var rotation = open ? Quaternion.Euler(0f, -128f, 0f) : Quaternion.identity;
            _cherrlCasement.localRotation = rotation;
            _cherrlCasement.localPosition = _cherrlCasementShut + _cherrlCasementHinge - rotation * _cherrlCasementHinge +
                Vector3.forward * (open ? .03f : -.004f);
            var town = GetComponentInChildren<TownExteriorArtView>(); // none yet while the town is being built (shut)
            if (town) town.ShowSharedInClassic(open);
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
