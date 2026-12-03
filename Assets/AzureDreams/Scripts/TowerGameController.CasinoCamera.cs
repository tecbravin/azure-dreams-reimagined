using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<(Vector3 A, Vector3 B, Vector3 C)> _casinoCameraWalls = new();

        private void BuildCasinoCameraWalls()
        {
            _casinoCameraWalls.Clear();
            if (!_interior || !_interior.geometry) return;
            var geometry = JsonUtility.FromJson<TownInteriorScene.Geometry>(_interior.geometry.text);
            foreach (var surface in geometry.surfaces)
                for (int i = 0; i + 2 < surface.triangles.Length; i += 3)
                {
                    var a = geometry.vertices[surface.triangles[i]];
                    var b = geometry.vertices[surface.triangles[i + 1]];
                    var c = geometry.vertices[surface.triangles[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a);
                    // Include the elevated wooden platform/incline: excluding these let
                    // the camera sit inside the wood when Koh approached from the wheel.
                    // Ground-level floor triangles remain excluded.
                    if (normal.sqrMagnitude > .0001f && (Mathf.Abs(normal.normalized.y) < .1f || Mathf.Max(a.y, b.y, c.y) > .25f))
                        _casinoCameraWalls.Add((a, b, c));
                }
        }

        private Vector3 ConstrainCasinoCamera(Vector3 focus, Vector3 desired)
        {
            if (!AtCasinoRoulette) return desired;
            var offset = desired - focus;
            float distance = offset.magnitude;
            if (distance < .001f) return desired;
            var direction = offset / distance;
            float safeDistance = distance;
            foreach (var face in _casinoCameraWalls)
            {
                // Two-sided segment/triangle intersection: captured faces have retail inward winding.
                var edge1 = face.B - face.A;
                var edge2 = face.C - face.A;
                var cross = Vector3.Cross(direction, edge2);
                float determinant = Vector3.Dot(edge1, cross);
                if (Mathf.Abs(determinant) < .00001f) continue;
                float inverse = 1f / determinant;
                var origin = focus - face.A;
                float u = Vector3.Dot(origin, cross) * inverse;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(origin, edge1);
                float v = Vector3.Dot(direction, q) * inverse;
                if (v < 0f || u + v > 1f) continue;
                float hit = Vector3.Dot(edge2, q) * inverse;
                if (hit > .1f && hit < safeDistance + .35f)
                    safeDistance = Mathf.Min(safeDistance, Mathf.Max(.1f, hit - .35f));
            }
            return focus + direction * safeDistance;
        }
    }
}
