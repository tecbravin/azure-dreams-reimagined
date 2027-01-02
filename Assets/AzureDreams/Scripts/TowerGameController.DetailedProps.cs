using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned only: small props that were bare Unity cubes, cylinders and spheres (gym bench, Dr. Hal's
    /// falling books, the Takopoo's ink), modelled with the painted atlas of the town details. Classic keeps the old ones.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private Material _propMaterial;
        private Texture2D _propAtlas; // held here: a texture known only to a material can be unloaded
        private readonly Dictionary<string, Mesh> _propMeshes = new();

        /// <summary>False in Classic, or while the art has not arrived: the plain part stays.</summary>
        private bool DetailProp(GameObject part, string prop, Vector3 size, Color tint)
        {
            if (!part || !AssetMode.IsReimagined || !part.TryGetComponent<MeshFilter>(out var filter)) return false;
            if (!_propAtlas) _propAtlas = AssetMode.Load<Texture2D>(TownDetailArt + "TownDetails");
            if (!_propAtlas) return false;
            if (!_propMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/TownDetail");
                if (!shader) return false;
                _propMaterial = new Material(shader) { name = "HD small props", hideFlags = HideFlags.DontSave };
            }
            _propMaterial.mainTexture = _propAtlas;
            string key = prop + ColorUtility.ToHtmlStringRGB(tint);
            if (!_propMeshes.TryGetValue(key, out var mesh) || !mesh)
            {
                var cells = TownDetailCells("TownDetails");
                if (cells == null) return false;
                var builder = new TownDetailBuilder(cells, Matrix4x4.identity) { Tint = tint };
                switch (prop)
                {
                    case "Bench": builder.Bench(size); break;
                    case "Book": builder.Book(size); break;
                }
                mesh = builder.Finish("HD " + prop);
                mesh.RecalculateBounds();
                mesh.hideFlags = HideFlags.DontSave;
                _propMeshes[key] = mesh;
            }
            part.transform.localScale = Vector3.one;
            filter.sharedMesh = mesh;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = _propMaterial;
            renderer.SetPropertyBlock(null);
            return true;
        }

        private static Mesh s_inkDrop;

        /// <summary>A drop of ink one unit across: round in front (+Z), drawn out behind.</summary>
        private static Mesh InkDrop()
        {
            if (s_inkDrop) return s_inkDrop;
            const int rows = 14, sides = 18;
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows * Mathf.PI, back = .5f - .5f * Mathf.Cos(t);
                float radius = .5f * Mathf.Sin(t) * Mathf.Lerp(1f, .55f, back * back), z = .5f - 1.35f * back;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    points.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z));
                    if (row == rows || i == sides) continue;
                    int p = row * (sides + 1) + i, q = p + sides + 1;
                    faces.Add(p); faces.Add(p + 1); faces.Add(q);
                    faces.Add(p + 1); faces.Add(q + 1); faces.Add(q);
                }
            }
            s_inkDrop = new Mesh { name = "Ink drop", hideFlags = HideFlags.DontSave };
            s_inkDrop.SetVertices(points);
            s_inkDrop.SetTriangles(faces, 0);
            s_inkDrop.RecalculateNormals();
            return s_inkDrop;
        }
    }

    internal sealed partial class TownDetailBuilder
    {
        internal Color Tint = Color.white;

        private void Block(Vector3 low, Vector3 high, string name, float light = 1f, float u0 = .04f, float v0 = .04f, float u1 = .96f, float v1 = .96f)
        {
            var cell = _cells[name];
            Vector3 a = low, b = high;
            Face(new(a.x, b.y, b.z), new(b.x, b.y, b.z), new(b.x, b.y, a.z), new(a.x, b.y, a.z), Vector3.up, cell, light, u0, v0, u1, v1);
            Face(new(a.x, a.y, a.z), new(b.x, a.y, a.z), new(b.x, a.y, b.z), new(a.x, a.y, b.z), Vector3.down, cell, light * .6f, u0, v0, u1, v1);
            Face(new(a.x, a.y, b.z), new(b.x, a.y, b.z), new(b.x, b.y, b.z), new(a.x, b.y, b.z), Vector3.forward, cell, light * .9f, u0, v0, u1, v1);
            Face(new(b.x, a.y, a.z), new(a.x, a.y, a.z), new(a.x, b.y, a.z), new(b.x, b.y, a.z), Vector3.back, cell, light * .9f, u0, v0, u1, v1);
            Face(new(b.x, a.y, b.z), new(b.x, a.y, a.z), new(b.x, b.y, a.z), new(b.x, b.y, b.z), Vector3.right, cell, light * .8f, u0, v0, u1, v1);
            Face(new(a.x, a.y, a.z), new(a.x, a.y, b.z), new(a.x, b.y, b.z), new(a.x, b.y, a.z), Vector3.left, cell, light * .8f, u0, v0, u1, v1);
        }

        /// <summary>A plank seat with iron corners over a closed wooden base and four posts (Barry has no legs to show).</summary>
        internal void Bench(Vector3 size)
        {
            Vector3 h = size * .5f;
            float seat = h.y - size.y * .2f, inset = .05f;
            Block(new(-h.x, seat, -h.z), h, "SquareBacking");
            Block(new(-h.x + inset * 1.5f, -h.y, -h.z + inset), new(h.x - inset * 1.5f, seat, h.z - inset), "SquareBacking", .72f, .14f, .1f, .86f, .9f);
            foreach (float x in new[] { -h.x + .06f, h.x - .06f })
                foreach (float z in new[] { -h.z + .05f, h.z - .05f })
                    Beam(new Vector3(x, -h.y, z), new Vector3(x, seat, z), .04f, "WellPost", true);
        }

        /// <summary>Two boards with corner pieces, a rounded spine and the paper a little inside.</summary>
        internal void Book(Vector3 size)
        {
            Vector3 h = size * .5f;
            float board = size.y * .16f, inset = size.x * .06f;
            Block(new(-h.x, h.y - board, -h.z), h, "SquareBacking");
            Block(new(-h.x, -h.y, -h.z), new(h.x, -h.y + board, h.z), "SquareBacking");
            var cell = _cells["SquareBacking"];
            const int steps = 6;
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = At(i), b = At(i + 1), n = ((a + b) * .5f - new Vector3(-h.x, 0f, 0f)).normalized;
                Face(a + Vector3.back * h.z, a + Vector3.forward * h.z, b + Vector3.forward * h.z, b + Vector3.back * h.z, n, cell, .85f, .3f, .3f, .7f, .7f);
            }
            var cover = Tint;
            Tint = new Color(1f, .96f, .84f);
            Block(new(-h.x, -h.y + board, -h.z + inset), new(h.x - inset, h.y - board, h.z - inset), "HospitalSign", 1f, .47f, .1f, .53f, .3f);
            Tint = cover;

            Vector3 At(int i)
            {
                float a = Mathf.PI * i / steps;
                return new Vector3(-h.x - Mathf.Sin(a) * h.y * .5f, Mathf.Cos(a) * h.y, 0f);
            }
        }
    }
}
