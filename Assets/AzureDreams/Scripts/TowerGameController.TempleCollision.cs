using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string TempleTwoRoom = "Interior_12_temple_2";
        private bool InTempleTwo => _interior && _interior.interiorId == TempleTwoRoom;
        private readonly List<TempleFace> _templeFloors = new();
        private readonly List<TempleWall> _templeWalls = new();
        private bool _templeSliding;
        private float _templeSlideSpeed;
        private struct TempleFace
        {
            internal Vector3 a, b, c;
            internal Vector2 gradient;
            internal Rect bounds;
            internal float determinant;
        }
        private struct TempleWall
        {
            internal Vector2 a, b;
            internal float bottom, top;
            internal Vector3 p, q, r;
        }

        private void LoadTempleCollision()
        {
            if (_templeFloors.Count != 0) return;
            var source = AssetMode.Load<TextAsset>("Town/Interiors/" + TempleTwoRoom + "/geometry");
            if (!source) return;
            var geometry = JsonUtility.FromJson<TownInteriorScene.Geometry>(source.text);
            // Positions come directly from the captured temple2 geometry. Ignore
            // winding: the capture includes double-sided faces and mirrored sides.
            foreach (var surface in geometry.surfaces)
            {
                var indices = surface.triangles;
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    var a = geometry.vertices[indices[i]];
                    var b = geometry.vertices[indices[i + 1]];
                    var c = geometry.vertices[indices[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a);
                    if (normal.sqrMagnitude < .000001f) continue;
                    if (Mathf.Abs(normal.normalized.y) >= .65f)
                    {
                        float det = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                        var gradient = new Vector2(((b.y - a.y) * (c.z - a.z) - (c.y - a.y) * (b.z - a.z)) / det,
                            ((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / det);
                        _templeFloors.Add(new TempleFace { a = a, b = b, c = c, determinant = det,
                            gradient = gradient, bounds = Rect.MinMaxRect(Mathf.Min(a.x, b.x, c.x),
                                Mathf.Min(a.z, b.z, c.z), Mathf.Max(a.x, b.x, c.x), Mathf.Max(a.z, b.z, c.z)) });
                    }
                    else if (Mathf.Abs(normal.normalized.y) < .1f)
                    {
                        var x = new Vector2(a.x, a.z); var y = new Vector2(b.x, b.z); var z = new Vector2(c.x, c.z);
                        if ((z - x).sqrMagnitude > (y - x).sqrMagnitude) y = z;
                        if ((z - new Vector2(b.x, b.z)).sqrMagnitude > (y - x).sqrMagnitude)
                        { x = new Vector2(b.x, b.z); y = z; }
                        if ((y - x).sqrMagnitude < .00001f) continue;
                        _templeWalls.Add(new TempleWall { a = x, b = y, p = a, q = b, r = c,
                            bottom = Mathf.Min(a.y, b.y, c.y), top = Mathf.Max(a.y, b.y, c.y) });
                    }
                }
            }
            AddTempleFrontWall();
        }

        // The capture has no front (door) wall: at z 30 only the corner pieces x 8–9 and 37–38 exist, so Koh could
        // walk out past the exit mat (22.75, 29.5). Close x 9–37 with an invisible wall 3 high (two triangles).
        private void AddTempleFrontWall()
        {
            var p = new Vector3(9f, 0f, 30f); var q = new Vector3(37f, 0f, 30f);
            var r = new Vector3(9f, 3f, 30f); var s = new Vector3(37f, 3f, 30f);
            var a = new Vector2(9f, 30f); var b = new Vector2(37f, 30f);
            _templeWalls.Add(new TempleWall { a = a, b = b, p = p, q = q, r = r, bottom = 0f, top = 3f });
            _templeWalls.Add(new TempleWall { a = a, b = b, p = q, q = s, r = r, bottom = 0f, top = 3f });
        }

        private bool TempleSurface(Vector3 position, float ceiling, out float height, out Vector2 gradient)
        {
            LoadTempleCollision();
            height = float.NegativeInfinity; gradient = Vector2.zero;
            foreach (var face in _templeFloors)
            {
                if (position.x < face.bounds.xMin - .0001f || position.x > face.bounds.xMax + .0001f ||
                    position.z < face.bounds.yMin - .0001f || position.z > face.bounds.yMax + .0001f) continue;
                float x = position.x - face.a.x, z = position.z - face.a.z;
                float u = (x * (face.c.z - face.a.z) - z * (face.c.x - face.a.x)) / face.determinant;
                float v = ((face.b.x - face.a.x) * z - (face.b.z - face.a.z) * x) / face.determinant;
                if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
                float top = face.a.y + u * (face.b.y - face.a.y) + v * (face.c.y - face.a.y);
                if (top > ceiling + .001f || top < height) continue;
                height = top; gradient = face.gradient;
            }
            return !float.IsNegativeInfinity(height);
        }

        private float TempleGround(Vector3 position)
        {
            float feet = _player ? _player.transform.position.y - TownActorFootOffset : 0f;
            return TempleSurface(position, feet + .4f, out float height, out _) ? height : -128f;
        }

        private bool TempleBlocks(Vector3 position, float feet, float radius)
        {
            LoadTempleCollision();
            var point = new Vector2(position.x, position.z);
            bool ramp = TempleSurface(position, feet + .4f, out float support, out var slope) &&
                slope.sqrMagnitude > .25f && Mathf.Abs(support - feet) < .4f;
            foreach (var wall in _templeWalls)
            {
                if (wall.top <= feet + TownGroundTolerance || wall.bottom >= feet + 1.2f) continue;
                var edge = wall.b - wall.a;
                float t = Mathf.Clamp01(Vector2.Dot(point - wall.a, edge) / edge.sqrMagnitude);
                if ((point - wall.a - edge * t).sqrMagnitude >= radius * radius) continue;
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                TempleWallEdge(wall.p, wall.q, wall.a, edge, t, ref low, ref high);
                TempleWallEdge(wall.q, wall.r, wall.a, edge, t, ref low, ref high);
                TempleWallEdge(wall.r, wall.p, wall.a, edge, t, ref low, ref high);
                // Captured ramp sections include short internal riser triangles.
                // They must not stop the capsule before the continuous slope.
                float clearance = ramp ? .4f : TownGroundTolerance;
                if (high > feet + clearance && low < feet + 1.2f) return true;
            }
            return false;
        }

        private static void TempleWallEdge(Vector3 a, Vector3 b, Vector2 origin, Vector2 edge, float t,
            ref float low, ref float high)
        {
            float u = Vector2.Dot(new Vector2(a.x, a.z) - origin, edge) / edge.sqrMagnitude;
            float v = Vector2.Dot(new Vector2(b.x, b.z) - origin, edge) / edge.sqrMagnitude;
            if (t < Mathf.Min(u, v) - .0001f || t > Mathf.Max(u, v) + .0001f) return;
            if (Mathf.Abs(v - u) < .0001f)
            { low = Mathf.Min(low, a.y, b.y); high = Mathf.Max(high, a.y, b.y); }
            else
            {
                float y = Mathf.Lerp(a.y, b.y, (t - u) / (v - u));
                low = Mathf.Min(low, y); high = Mathf.Max(high, y);
            }
        }

        private void SetupTempleCollision()
        {
            ResetTempleSlide();
            if (!InTempleTwo) return;
            LoadTempleCollision();
            var source = AssetMode.Load<TextAsset>("Town/Interiors/" + TempleTwoRoom + "/geometry");
            if (!source) return;
            var geometry = JsonUtility.FromJson<TownInteriorScene.Geometry>(source.text);
            var triangles = new List<int>();
            foreach (var surface in geometry.surfaces) triangles.AddRange(surface.triangles);
            var mesh = new Mesh { name = "Temple2 captured collision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = geometry.vertices; mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            _constructionGeometry.Add(mesh);
            var body = new GameObject("Temple2 walls pillars ramps collision"); body.transform.SetParent(transform, false);
            body.AddComponent<MeshCollider>().sharedMesh = mesh; _generated.Add(body);
        }

        private bool TickTempleSlide(Vector2 input, float deltaTime)
        {
            if (!InTempleTwo || !_player || _townJumpVelocity != 0f || _carriedItem != null || _heldTownPot)
            { ResetTempleSlide(); return false; }
            var before = _player.transform.position;
            float feet = before.y - TownActorFootOffset;
            if (!TempleSurface(before, feet + .1f, out float ground, out var gradient) || gradient.sqrMagnitude < .25f ||
                Mathf.Abs(feet - ground) > .15f)
            { ResetTempleSlide(); return false; }
            var downhill = -gradient.normalized;
            if (!_templeSliding)
            {
                if (Vector2.Dot(input, downhill) <= .2f) return false;
                _templeSliding = true; _templeSlideSpeed = 2.5f; _townMomentum = Vector2.zero;
                _kohSprite?.PresentDining(true);
            }
            float dt = Mathf.Min(deltaTime, .1f);
            _templeSlideSpeed = Mathf.MoveTowards(_templeSlideSpeed, 7f, 9f * dt);
            float travel = _templeSlideSpeed * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .08f));
            var position = before; bool finished = false;
            for (int i = 0; i < steps; i++)
            {
                var next = position + new Vector3(downhill.x, 0f, downhill.y) * (travel / steps);
                float support = position.y - TownActorFootOffset;
                if (!TempleSurface(next, support + .1f, out float top, out _) || TempleBlocks(next, top, TownActorRadius) ||
                    !TownPlayerPositionOpen(next, position, support)) { finished = true; break; }
                next.y = top + TownActorFootOffset;
                position = next;
                if (top <= .02f) { finished = true; break; }
            }
            _player.transform.position = position;
            _playerCell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
            _townFacing = downhill; _kohSprite?.SetFacing(downhill);
            _playerLocomotion?.Present(position - before, 0f, false);
            if (finished) ResetTempleSlide();
            return true;
        }

        private void ResetTempleSlide()
        {
            if (_templeSliding) _kohSprite?.PresentDining(false);
            _templeSliding = false; _templeSlideSpeed = 0f;
        }
    }
}
