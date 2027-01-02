using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Dr. Hal's overflowing books (user request, not original props): four more columns of the house's own bookcases on
    /// the back wall (opposite the door) and piles of books on the floor of Interior_24 (free floor x 10–15, z 10–17), clear of Hal (12, 11), the door
    /// (12.5, 15.5) and the walkway between them. They disappear once the library is built, when Hal's line changes.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly Vector3[] HalBookPiles =
        {
            new(10.9f, 0f, 15.1f), new(11.1f, 0f, 14.4f), new(14.1f, 0f, 14.6f), new(13.9f, 0f, 10.6f),
        };

        private void SetupDrHalClutter(string interiorId)
        {
            if (interiorId != DrHalHouse || StoryBuilding("library")) return;
            var bookColors = new[] { new Color(.55f, .18f, .12f), new Color(.2f, .32f, .55f), new Color(.25f, .45f, .2f),
                new Color(.6f, .48f, .2f), new Color(.45f, .2f, .45f) };
            var random = new System.Random(2402);
            AddHalBackWallBookcases();
            foreach (var spot in HalBookPiles)
            {
                var floor = new Vector3(spot.x, RetailTownHeight(spot), spot.z);
                var pile = new GameObject("Dr. Hal books on the floor");
                pile.transform.SetParent(transform, false);
                pile.transform.position = floor;
                _generated.Add(pile);
                int count = 3 + random.Next(4);
                float y = 0f;
                for (int i = 0; i < count; i++)
                {
                    float thickness = 0.05f + (float)random.NextDouble() * 0.03f;
                    var book = HalBox(pile, new Vector3((float)random.NextDouble() * 0.1f - 0.05f, y + thickness * 0.5f,
                            (float)random.NextDouble() * 0.1f - 0.05f), new Vector3(0.3f, thickness, 0.22f),
                        bookColors[random.Next(bookColors.Length)]);
                    book.transform.localRotation = Quaternion.Euler(0f, random.Next(-35, 35), 0f);
                    y += thickness;
                }
            }
        }

        // The house's bookcases are flat book-texture panels on the left wall (x 9.5), one unit wide, in columns of 2–3
        // units at z 10, 11, 12 and 13 (Interior_24 geometry). Those four columns are copied, turned to face the door,
        // onto the back wall (z 9, the windows) at x 10.5–14.5, with the room's own materials.
        private void AddHalBackWallBookcases()
        {
            if (!_interior || !_interior.CapturedMesh ||
                !_interior.TryGetComponent<MeshRenderer>(out var roomRenderer)) return;
            var source = _interior.CapturedMesh; // not the rounded copy on screen: the panels are found by their flat plane
            var vertices = source.vertices;
            var uvs = source.uv;
            var room = _interior.transform;
            var newVertices = new System.Collections.Generic.List<Vector3>();
            var newUvs = new System.Collections.Generic.List<Vector2>();
            var submeshes = new System.Collections.Generic.List<int>[source.subMeshCount];
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                submeshes[sub] = new System.Collections.Generic.List<int>();
                var triangles = source.GetTriangles(sub);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    int column = -1;
                    for (int c = 0; c < 4 && column < 0; c++)
                    {
                        bool inside = true;
                        for (int k = 0; k < 3 && inside; k++)
                        {
                            var v = vertices[triangles[t + k]];
                            inside = Mathf.Abs(v.x - 9.5f) < 0.02f && v.z >= 10f + c - 0.01f && v.z <= 11f + c + 0.01f;
                        }
                        if (inside) column = c;
                    }
                    if (column < 0) continue;
                    // Rotate the column (-90° about Y: its +x face turns to +z) and place it on the back wall.
                    float centreX = 14f - column, centreZ = 10.5f + column;
                    for (int k = 0; k < 3; k++)
                    {
                        var v = vertices[triangles[t + k]];
                        newVertices.Add(new Vector3(centreX - (v.z - centreZ), v.y, 9.03f + (v.x - 9.5f)));
                        newUvs.Add(uvs[triangles[t + k]]);
                        submeshes[sub].Add(newVertices.Count - 1);
                    }
                }
            }
            if (newVertices.Count == 0) return;
            var mesh = new Mesh { name = "Dr. Hal extra bookcases (copied panels)" };
            mesh.SetVertices(newVertices);
            mesh.SetUVs(0, newUvs);
            mesh.subMeshCount = submeshes.Length;
            for (int sub = 0; sub < submeshes.Length; sub++) mesh.SetTriangles(submeshes[sub], sub);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var shelves = new GameObject("Dr. Hal extra bookcases");
            shelves.transform.SetParent(room, false);
            shelves.AddComponent<MeshFilter>().sharedMesh = mesh;
            _constructionGeometry.Add(mesh);
            shelves.AddComponent<MeshRenderer>().sharedMaterials = roomRenderer.sharedMaterials;
            _generated.Add(shelves);
        }

        private GameObject HalBox(GameObject parent, Vector3 localPosition, Vector3 size, Color color)
        {
            var box = CreatePrimitive(PrimitiveType.Cube, "part", parent.transform.position + localPosition, size, null, false);
            box.transform.SetParent(parent.transform, true);
            var renderer = box.GetComponent<Renderer>();
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            renderer.SetPropertyBlock(tint);
            return box;
        }
    }
}
