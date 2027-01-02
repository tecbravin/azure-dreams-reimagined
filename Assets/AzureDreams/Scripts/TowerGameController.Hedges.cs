using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned only: the hedges of the capture are straight boxes with a picture of leaves. Small sprigs of the town's
    /// leaf art stand out of every face, so the outline is leaves and moves with the wind; the box stays behind them.
    /// </summary>
    internal sealed partial class TownDetailBuilder
    {
        /// <summary>Corners of the hedge faces, three by three, in world space. Always the same sprigs for the same faces.</summary>
        internal void Sprigs(List<Vector3> corners, float perSquare, float size)
        {
            uint state = 2463534242;
            float due = 0f;
            for (int i = 0; i + 2 < corners.Count; i += 3)
            {
                Vector3 a = corners[i], b = corners[i + 1], c = corners[i + 2], cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * .5f;
                if (area < 1e-5f) continue;
                var normal = cross / (area * 2f);
                // The capture is not consistent about which side its triangles face: the corners are given from outside.
                for (due += area * perSquare; due >= 1f; due -= 1f)
                {
                    float u = Next(), v = Next();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    Sprig(a + (b - a) * u + (c - a) * v, normal, size * (.8f + .45f * Next()), Next(), Next());
                }
            }

            float Next()
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                return (state & 0xFFFFFF) / 16777216f;
            }
        }

        private void Sprig(Vector3 at, Vector3 normal, float size, float turn, float other)
        {
            bool top = normal.y > .6f;
            var cell = _cells[other < .4f ? "TreeBranch" : other < .7f ? "TreeUnderstory" : "TreeCrown"];
            // Leaves hang a little over the face and look up towards the light.
            var face = (normal + Vector3.up * (top ? 0f : .55f) + new Vector3(Mathf.Cos(turn * 6.283f), 0f, Mathf.Sin(turn * 6.283f)) * .45f).normalized;
            var side = Vector3.Cross(Mathf.Abs(face.y) > .9f ? Vector3.forward : Vector3.up, face).normalized;
            var up = Vector3.Cross(face, side);
            float angle = (turn - .5f) * (top ? 6.283f : 1.3f), cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            (side, up) = (side * cos + up * sin, up * cos - side * sin);
            float half = size * .5f, wide = half * cell.width * 2f / cell.height; // the atlas is 2:1
            var middle = at + normal * (size * .10f);
            float light = (top ? 1f : .80f) * (.88f + .2f * other);
            int first = _points.Count;
            for (int k = 0; k < 4; k++)
            {
                float u = k is 1 or 2 ? 1f : 0f, v = k > 1 ? 1f : 0f;
                var p = middle + side * ((u * 2f - 1f) * wide) + up * ((v * 2f - 1f) * half);
                Point(p, (normal + Vector3.up * .35f).normalized, cell, turn > .5f ? 1f - u : u, v, light * (v > 0f ? 1f : .8f), .25f + .3f * v);
            }
            Quad(first, first + 1, first + 2, first + 3);
        }
    }

    public sealed partial class TowerGameController
    {
        // Leaf cell of the monster shop's hedge on its page, in eighths.
        private const string HedgePage = "page_8_clut_29583";

        private void BuildTownHedges(GameObject town)
        {
            if (!town || !AssetMode.IsReimagined) return;
            var corners = new List<Vector3>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var materials = renderer.sharedMaterials;
                for (int sub = 0; sub < Mathf.Min(mesh.subMeshCount, materials.Length); sub++)
                {
                    if (!materials[sub] || !materials[sub].name.StartsWith(HedgePage, System.StringComparison.Ordinal)) continue;
                    var points = TownMeshScratch.Vertices(mesh);
                    var uv = TownMeshScratch.Uv(mesh);
                    var triangles = TownMeshScratch.Triangles(mesh, sub);
                    var normals = TownMeshScratch.Normals(mesh);
                    if (normals.Count != points.Count) continue;
                    var toWorld = filter.transform.localToWorldMatrix;
                    for (int t = 0; t + 2 < triangles.Count; t += 3)
                    {
                        var at = (uv[triangles[t]] + uv[triangles[t + 1]] + uv[triangles[t + 2]]) * (8f / 3f);
                        if (Mathf.FloorToInt(at.x) != 7 || Mathf.FloorToInt(at.y) != 2) continue;
                        HedgeFace(corners, toWorld.MultiplyPoint3x4(points[triangles[t]]), toWorld.MultiplyPoint3x4(points[triangles[t + 1]]),
                            toWorld.MultiplyPoint3x4(points[triangles[t + 2]]), -toWorld.MultiplyVector(normals[triangles[t]])); // they point inwards (_FaceSide -1)
                    }
                }
            }
            if (corners.Count == 0) return;
            var material = NewTownDetailMaterial("HD hedges", _townDetailAtlas ? _townDetailAtlas : AssetMode.Load<Texture2D>(TownDetailArt + "TownDetails"), .05f);
            var cells = TownDetailCells("TownDetails");
            if (!material || cells == null) return;
            ulong key = MeshKey(MeshKey(MeshKeyStart, 72), corners.Count);
            foreach (var corner in corners) key = MeshKey(key, corner.GetHashCode());
            if (!KeptTownMesh(key, out var leaves))
            {
                var builder = new TownDetailBuilder(cells, transform.worldToLocalMatrix) { Tint = new Color(.86f, .96f, .72f) };
                builder.Sprigs(corners, MobileProfile.Active ? 9f : 17f, .34f);
                leaves = builder.Finish("HD hedges");
                KeepTownMesh(key, leaves);
            }
            var root = new GameObject("Redesigned - hedges");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            AddTownDetailRenderer(root.transform, "Hedges", leaves, material);
        }

        internal static void HedgeFace(List<Vector3> corners, Vector3 a, Vector3 b, Vector3 c, Vector3 outwards)
        {
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), outwards) < 0f;
            corners.Add(a); corners.Add(turned ? c : b); corners.Add(turned ? b : c);
        }
    }

    public sealed partial class TownInteriorScene
    {
        /// <summary>The hedges of the racetrack and its entrance. Their own faces stay as the dark inside.</summary>
        private void PrepareHedges(Geometry data)
        {
            (string page, int low, int high, int column, int second) = interiorId switch
            {
                "Interior_37_racetrack_course" => ("page_21_clut_28928", 2, 3, 0, 0),
                "Interior_0a_racetrack_entrance" => ("page_22_clut_29056", 6, 7, 4, 4),
                _ => (null, 0, 0, 0, 0)
            };
            if (page == null || materials == null || data.uv == null) return;
            var shader = AssetMode.Load<Shader>("Shaders/TownDetail");
            var atlas = AssetMode.LoadForOwner<Texture2D>("Town/Details/TownDetails", this);
            var cells = TowerGameController.TownDetailCells("TownDetails");
            if (!shader || !atlas || cells == null) return;
            var corners = new List<Vector3>();
            int up = 0; // the floors tell to which side the triangles are turned
            foreach (var surface in data.surfaces)
                for (int i = 0; surface.triangles != null && i + 2 < surface.triangles.Length; i += 3)
                {
                    var a = data.vertices[surface.triangles[i]];
                    float y = Vector3.Cross(data.vertices[surface.triangles[i + 1]] - a, data.vertices[surface.triangles[i + 2]] - a).normalized.y;
                    up += y > .95f ? 1 : y < -.95f ? -1 : 0;
                }
            for (int s = 0; s < data.surfaces.Length && s < materials.Length; s++)
            {
                if (!materials[s] || materials[s].name != page || data.surfaces[s].triangles == null) continue;
                var t = data.surfaces[s].triangles;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var at = (data.uv[t[i]] + data.uv[t[i + 1]] + data.uv[t[i + 2]]) * (8f / 3f);
                    int row = Mathf.FloorToInt(at.y);
                    if (Mathf.FloorToInt(at.x) != column || row < low || row > high) continue;
                    Vector3 a = data.vertices[t[i]], b = data.vertices[t[i + 1]], c = data.vertices[t[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a);
                    TowerGameController.HedgeFace(corners, a, b, c, up < 0 ? -normal : normal);
                }
            }
            if (corners.Count == 0) return;
            var builder = new TownDetailBuilder(cells, Matrix4x4.identity) { Tint = new Color(.72f, 1f, .42f) };
            builder.Sprigs(corners, MobileProfile.Active ? 7f : 13f, .36f);
            var material = new Material(shader) { mainTexture = atlas };
            material.SetFloat("_Bend", .05f);
            material.SetFloat("_Gain", 1.4f); // the hedges of the racetrack are a bright green
            AddIndoorDetail("HD hedges", builder.Finish("HD hedges"), material);
        }
    }
}
