using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned only: the round objects of the capture are regular octagons. Their triangles are divided and the outline
    /// goes out to the circle through the same corners; art, UVs and collision stay. Places measured in the captured
    /// meshes (Validation/Art68/round.py, phase.py and fount.py): corners every 45 degrees, starting at Phase. Two objects of
    /// the lots are more than that: the bowling pin (six sides, turned along a profile) and the ball of the racetrack gate.
    /// </summary>
    internal readonly struct RoundedPart
    {
        internal const int Steps = 4; // each side becomes four
        private readonly float _x, _z, _radius, _low, _high, _phase, _ball, _cap;
        private readonly int _sides;
        private readonly bool _tiltedNeck;
        private readonly Vector2[] _profile; // height, radius: the rings of a turned object

        internal RoundedPart(float x, float z, float radius, float low, float high, float phase = 0f, int sides = 8,
            Vector2[] profile = null, float cap = 0f, float ball = 0f, bool tiltedNeck = false)
        {
            _x = x; _z = z; _radius = radius; _low = low; _high = high; _phase = phase;
            _tiltedNeck = tiltedNeck; _sides = sides; _profile = profile; _cap = cap; _ball = ball;
        }

        private float Side => Mathf.PI * 2f / _sides;
        internal Vector3 Middle => new(_x, (_low + _high) * .5f, _z);

        internal Vector3 Min => new(_x - _radius, _low, _z - _radius);
        internal Vector3 Max => new(_x + _radius, _high, _z + _radius);

        internal bool Contains(Vector3 p)
        {
            float x = p.x - _x, z = p.z - _z;
            if (!(p.y > _low && p.y < _high && x * x + z * z < _radius * _radius)) return false;
            // Original vertices are in 1/64-tile units. Exclude the gate blocks
            // and the underside of the sphere sharing this bounding cylinder.
            return !_tiltedNeck || Mathf.RoundToInt(p.y*64f) is 146 or 162 or 174 or 202 or 210 or 222;
        }

        internal Vector3 Curve(Vector3 p)
        {
            // The collar runs up towards the viewer. Round its diamond section
            // in a plane perpendicular to the neck rather than in horizontal rings.
            if (_tiltedNeck)
            {
                var across = new Vector3(0f,-.68f,.733f).normalized;
                float u = p.x - _x;
                float v = Vector3.Dot(p - new Vector3(_x,2.53125f,40.25f), across);
                float r = Mathf.Sqrt(u*u + v*v);
                if (r < .001f) return p;
                return p + (Vector3.right*u + across*v)*((Mathf.Abs(u)+Mathf.Abs(v))/r - 1f);
            }
            if (_ball > 0f) return Middle + (p - Middle).normalized * _ball;
            float x = p.x - _x, z = p.z - _z;
            float share = OnCap(p) ? CapShare(p) : 1f, rise = _cap * Mathf.Sqrt(1f - share * share);
            if (x * x + z * z < 1e-8f) return new Vector3(p.x, p.y + rise, p.z);
            float inSide = Mathf.Repeat(Mathf.Atan2(z, x) - _phase, Side) - Side * .5f;
            float grow = Mathf.Cos(inSide) / Mathf.Cos(Side * .5f);
            if (_profile != null) grow *= Turned(p.y, out _) / Straight(p.y);
            return new Vector3(_x + x * grow, p.y + rise, _z + z * grow);
        }

        private bool OnCap(Vector3 p) => _cap > 0f && p.y > _profile[^1].x - .01f;

        /// <summary>0 in the middle of the flat top, 1 on its rim.</summary>
        private float CapShare(Vector3 p)
        {
            float x = p.x - _x, z = p.z - _z;
            float inSide = Mathf.Repeat(Mathf.Atan2(z, x) - _phase, Side) - Side * .5f;
            return Mathf.Clamp01(Mathf.Sqrt(x * x + z * z) * Mathf.Cos(inSide) / (Mathf.Cos(Side * .5f) * _profile[^1].y));
        }

        private int Ring(float y)
        {
            int i = 0;
            while (i < _profile.Length - 2 && y > _profile[i + 1].x) i++;
            return i;
        }

        private float Straight(float y)
        {
            int i = Ring(y);
            return Mathf.Lerp(_profile[i].y, _profile[i + 1].y, Mathf.InverseLerp(_profile[i].x, _profile[i + 1].x, y));
        }

        /// <summary>The same rings joined by a curve that never goes past them.</summary>
        private float Turned(float y, out float slope)
        {
            int i = Ring(y);
            Vector2 a = _profile[i], b = _profile[i + 1];
            float height = b.x - a.x, t = Mathf.Clamp01((y - a.x) / height), t2 = t * t, t3 = t2 * t;
            float from = Tangent(i) * height, to = Tangent(i + 1) * height;
            slope = ((6f * t2 - 6f * t) * (a.y - b.y) + (3f * t2 - 4f * t + 1f) * from + (3f * t2 - 2f * t) * to) / height;
            return (2f * t3 - 3f * t2 + 1f) * a.y + (t3 - 2f * t2 + t) * from + (3f * t2 - 2f * t3) * b.y + (t3 - t2) * to;
        }

        private float Tangent(int i)
        {
            if (i == 0 || i == _profile.Length - 1) return 0f;
            float before = Rise(i - 1), after = Rise(i);
            return before * after <= 0f ? 0f : 2f * before * after / (before + after);
        }

        private float Rise(int i) => (_profile[i + 1].y - _profile[i].y) / (_profile[i + 1].x - _profile[i].x);

        /// <summary>The normal of a flat side, turned to where the point lies on the curve. Tops and bottoms keep theirs.</summary>
        internal Vector3 Turn(Vector3 normal, Vector3 p, Vector3 middle)
        {
            if (_ball > 0f) return Facing((p - Middle).normalized, normal);
            if (_profile != null)
            {
                var away = new Vector3(p.x - _x, 0f, p.z - _z).normalized;
                if (OnCap(p) && normal.y * normal.y > .8f)
                {
                    float share = CapShare(p);
                    return Facing((away * share + Vector3.up * Mathf.Sqrt(1f - share * share)).normalized, normal);
                }
                Turned(p.y, out float slope);
                return Facing((away - Vector3.up * slope).normalized, normal);
            }
            float x = p.x - _x, z = p.z - _z, flat = normal.x * normal.x + normal.z * normal.z;
            if (flat < .02f) return normal;
            float side = (Mathf.Floor((Mathf.Atan2(middle.z - _z, middle.x - _x) - _phase) / Side) + .5f) * Side + _phase;
            float cos = Mathf.Cos(side), sin = Mathf.Sin(side), along = normal.x * cos + normal.z * sin;
            if (along * along < .8f * flat || x * x + z * z < 1e-8f) return normal; // not a side of the octagon
            float turn = Mathf.Clamp(Mathf.Repeat(Mathf.Atan2(z, x) - side + Mathf.PI, Mathf.PI * 2f) - Mathf.PI, -Side * .5f, Side * .5f);
            float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
            return new Vector3(normal.x * c - normal.z * s, normal.y, normal.x * s + normal.z * c);
        }

        // The captured normals point in or out as a whole (TownInteriorScene.CapturedFaceSide): keep their side.
        private static Vector3 Facing(Vector3 smooth, Vector3 captured) => Vector3.Dot(smooth, captured) < 0f ? -smooth : smooth;

        // Square bases, posts and water jets share the place with some of them: only what the octagon is made of.
        internal static readonly string[] TownMaterials =
        {
            "page_11_clut_29314", "page_13_clut_32256", "page_11_clut_29313", // roofs of the wells
            "page_13_clut_32335", "page_8_clut_29641" // stone mounds; barrel beside Koh's house
        };

        // The buildings of the lots, where the original puts them; the player may build some on another lot.
        internal static readonly RoundedPart[] Lots =
        {
            new(63.5f, 71.5f, 1.1f, 1.2f, 3.92f), // fountain: bowl and falling water
            new(96f, 94.655f, .56f, 2.45f, 4.25f, Mathf.PI / 6f, 6, new Vector2[] // bowling alley: the pin
                { new(2.5f, .345f), new(3f, .51f), new(3.33f, .385f), new(3.56f, .215f), new(3.95f, .295f), new(4.2f, .205f) }, .12f),
            new(16f, 41.13f, .56f, 3.11f, 4.11f, ball: .47f) // racetrack: the ball over the gate
        };
        // Its pillar (28676) and the still water round it (32390) are square.
        internal static readonly string[] FountainMaterials = { "page_11_clut_28687", "page_11_clut_32397", "page_44_clut_32448" };

        // Rings measured in the racetrack lot before its construction offset (Art67).
        internal static readonly RoundedPart[] Race =
        {
            Lots[2],
            new(16f, 41.13f, .61f, 4.02f, 4.89f, Mathf.PI / 2f, 6),
            new(16f, 40.65f, .67f, 2.27f, 3.48f, tiltedNeck: true)
        };

        internal static readonly RoundedPart[] Town =
        {
            new(58.5f, 49.5f, .54f, .2f, 1.55f, Mathf.PI / 8f),
            Roof(99f, 31f), Roof(16f, 32f), Roof(20f, 48f), Roof(76f, 48f), Roof(102f, 48f), Roof(54f, 49f), Roof(36f, 51f),
            Roof(26f, 88f), Roof(102f, 107f), new(58f, 49f, 1.1f, 2.45f, 2.8f),
            Mound(38.5f, 77.5f), Mound(38.5f, 79.5f), Mound(39.5f, 76.5f), Mound(39.5f, 81.5f), Mound(48.5f, 76.5f), Mound(48.5f, 81.5f),
            Mound(49.5f, 77.5f), Mound(49.5f, 79.5f), Mound(91.5f, 65.5f)
        };

        private static RoundedPart Roof(float x, float z) => new(x, z, 1.1f, 1.95f, 2.55f);
        private static RoundedPart Mound(float x, float z) => new(x, z, .4f, -.05f, .27f);
        private static RoundedPart Stool(float x, float z) => new(x, z, .48f, .3f, .62f);

        private static readonly RoundedPart[] s_arcadeStools =
        {
            Stool(10.5f, 11.5f), Stool(10.5f, 21.5f), Stool(11.5f, 13.5f), Stool(11.5f, 19.5f), Stool(12.5f, 16.5f),
            Stool(25.5f, 13.5f), Stool(25.5f, 19.5f), Stool(26.5f, 10.5f), Stool(26.5f, 22.5f)
        };
        private static readonly RoundedPart[] s_casinoStep = { new(17.5f, 13.5f, .48f, -.05f, .3f) };

        internal static RoundedPart[] Room(string interiorId) => interiorId switch
        {
            "Interior_2a_arcade_2" => s_arcadeStools,
            "Interior_2b_casino_1" => s_casinoStep,
            _ => null
        };
    }

    /// <summary>New points of the parts of one mesh, to be put after its own.</summary>
    internal sealed class RoundedMesh
    {
        internal readonly List<Vector3> Points = new(), Normals = new();
        internal readonly List<Vector2> Uv = new();
        internal readonly List<int> From = new(); // point of the mesh whose other data (colour, tangent) it takes

        /// <summary>Points and normals in the space of the parts; the triangle's indices leave through <paramref name="into"/>.</summary>
        internal void Add(in RoundedPart part, int first, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc,
            Vector2 ua, Vector2 ub, Vector2 uc, int ia, int ib, int ic, List<int> into)
        {
            const int n = RoundedPart.Steps;
            var middle = (a + b + c) / 3f;
            int start = first + Points.Count;
            // On a flat top the picture stays where it was (a painted ring keeps its shape); only the rim shows a little more of it.
            float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
            bool top = Mathf.Abs(area) > 1e-5f && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - Mathf.Min(a.y, Mathf.Min(b.y, c.y)) < .02f;
            for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n - i; j++)
            {
                float v = i / (float)n, w = j / (float)n, u = 1f - v - w;
                var p = a * u + b * v + c * w;
                var curved = part.Curve(p);
                Points.Add(curved);
                Normals.Add(part.Turn((na * u + nb * v + nc * w).normalized, p, middle));
                if (top)
                {
                    float vb = ((curved.x - a.x) * (c.z - a.z) - (c.x - a.x) * (curved.z - a.z)) / area;
                    float vc = ((b.x - a.x) * (curved.z - a.z) - (curved.x - a.x) * (b.z - a.z)) / area;
                    Uv.Add(ua + (ub - ua) * vb + (uc - ua) * vc);
                }
                else Uv.Add(ua * u + ub * v + uc * w);
                From.Add(u >= v && u >= w ? ia : v >= w ? ib : ic);
            }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n - i; j++)
            {
                int p = At(i, j), q = At(i + 1, j), r = At(i, j + 1);
                into.Add(p); into.Add(q); into.Add(r);
                if (j == n - i - 1) continue;
                into.Add(q); into.Add(At(i + 1, j + 1)); into.Add(r);
            }

            int At(int i, int j) => start + i * (n + 1) - i * (i - 1) / 2 + j;
        }
    }

    public sealed partial class TowerGameController
    {
        private void RoundTownParts(GameObject town)
        {
            if (!town || !AssetMode.IsReimagined) return;
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>()) RoundTownMesh(filter);
            if (_retailTownObjectRoot) // the buildings of the lots, the fountain among them
                foreach (var filter in _retailTownObjectRoot.GetComponentsInChildren<MeshFilter>()) RoundTownMesh(filter);
        }

        private void RoundTownMesh(MeshFilter filter)
        {
            var source = filter.sharedMesh;
            if (!source || !source.isReadable || !filter.TryGetComponent<MeshRenderer>(out var renderer)) return;
            // The main mesh covers the town; each building of the lots is a mesh of its own, moved with its lot.
            var parts = RoundedPart.Town;
            var names = RoundedPart.TownMaterials;
            var toWorld = filter.transform.localToWorldMatrix;
            if (_retailTownObjectRoot && filter.transform.IsChildOf(_retailTownObjectRoot))
            {
                if (filter.transform.parent != _retailTownObjectRoot) return; // flowers and other things added to it
                var moved = filter.transform.localPosition;
                var bounds = renderer.bounds;
                bounds.center -= moved;
                int here = 0;
                while (here < RoundedPart.Lots.Length && !bounds.Contains(RoundedPart.Lots[here].Middle)) here++;
                if (here == RoundedPart.Lots.Length) return;
                parts = here == 2 ? RoundedPart.Race : new[] { RoundedPart.Lots[here] };
                names = here == 0 ? RoundedPart.FountainMaterials : null; // the other lots' materials have no name
                toWorld = Matrix4x4.Translate(-moved) * toWorld;
            }
            var materials = renderer.sharedMaterials;
            var toLocal = toWorld.inverse;
            Mesh mesh = null;
            RoundedMesh added = null;
            List<Vector3> points = null, normals = null;
            List<Vector2> uv = null;
            for (int sub = 0; sub < Mathf.Min(source.subMeshCount, materials.Length); sub++)
            {
                if (!materials[sub]) continue;
                if (names != null && System.Array.IndexOf(names, materials[sub].name.Replace(" (Instance)", "")) < 0) continue;
                if (points == null)
                {
                    points = TownMeshScratch.Vertices(source);
                    normals = TownMeshScratch.Normals(source);
                    uv = TownMeshScratch.Uv(source);
                    if (normals.Count != points.Count || uv.Count != points.Count) break;
                }
                var indices = TownMeshScratch.Triangles(source, sub);
                List<int> kept = null, round = null;
                for (int t = 0; t + 2 < indices.Count; t += 3)
                {
                    int ia = indices[t], ib = indices[t + 1], ic = indices[t + 2], found = -1;
                    Vector3 a = toWorld.MultiplyPoint3x4(points[ia]), b = toWorld.MultiplyPoint3x4(points[ib]), c = toWorld.MultiplyPoint3x4(points[ic]);
                    for (int p = 0; p < parts.Length && found < 0; p++)
                        if (parts[p].Contains(a) && parts[p].Contains(b) && parts[p].Contains(c)) found = p;
                    if (found < 0)
                    {
                        if (kept != null) { kept.Add(ia); kept.Add(ib); kept.Add(ic); }
                        continue;
                    }
                    kept ??= TownMeshScratch.Kept(indices, t);
                    round ??= new List<int>();
                    added ??= new RoundedMesh();
                    added.Add(parts[found], points.Count, a, b, c, toWorld.MultiplyVector(normals[ia]).normalized,
                        toWorld.MultiplyVector(normals[ib]).normalized, toWorld.MultiplyVector(normals[ic]).normalized,
                        uv[ia], uv[ib], uv[ic], ia, ib, ic, round);
                }
                if (round == null) continue;
                if (!mesh)
                {
                    mesh = IsTownMeshCopy(source) ? source : Instantiate(source);
                    if (mesh != source) { filter.sharedMesh = mesh; _constructionGeometry.Add(mesh); }
                }
                kept.AddRange(round);
                _roundedTriangles.Add((sub, kept.ToArray()));
            }
            if (added == null) return;
            AppendRounded(mesh, added, toLocal, points, normals, uv);
            foreach (var (sub, triangles) in _roundedTriangles) mesh.SetTriangles(triangles, sub, false);
            _roundedTriangles.Clear();
        }

        private readonly List<(int sub, int[] triangles)> _roundedTriangles = new();

        private static void AppendRounded(Mesh mesh, RoundedMesh added, Matrix4x4 toLocal, List<Vector3> points, List<Vector3> normals, List<Vector2> uv)
        {
            int old = points.Count;
            var colors = TownMeshScratch.Colors(mesh);
            var tangents = TownMeshScratch.Tangents(mesh);
            for (int i = 0; i < added.Points.Count; i++)
            {
                points.Add(toLocal.MultiplyPoint3x4(added.Points[i]));
                normals.Add(toLocal.MultiplyVector(added.Normals[i]).normalized);
                if (colors.Count >= old) colors.Add(colors[added.From[i]]);
                if (tangents.Count >= old) tangents.Add(tangents[added.From[i]]);
            }
            uv.AddRange(added.Uv);
            if (points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            if (colors.Count == points.Count) mesh.SetColors(colors);
            if (tangents.Count == points.Count) mesh.SetTangents(tangents);
        }
    }

    public sealed partial class TownInteriorScene
    {
        private readonly List<(int surface, int[] original, int[] rounded)> _roundedSurfaces = new();
        private RoundedMesh _roundedPoints;
        private int _roundedFirst;

        /// <summary>Puts the round version of the furniture after the captured points; the style says which one is drawn.</summary>
        private void PrepareRoundedParts(Geometry data)
        {
            _roundedSurfaces.Clear();
            _roundedPoints = null;
            var parts = RoundedPart.Room(interiorId);
            if (parts == null || data.vertices == null || data.uv == null || data.uv.Length != data.vertices.Length) return;
            var added = new RoundedMesh();
            _roundedFirst = data.vertices.Length;
            for (int s = 0; s < data.surfaces.Length; s++)
            {
                var triangles = data.surfaces[s].triangles;
                if (triangles == null) continue;
                List<int> kept = null, round = null;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    int ia = triangles[t], ib = triangles[t + 1], ic = triangles[t + 2], found = -1;
                    Vector3 a = data.vertices[ia], b = data.vertices[ib], c = data.vertices[ic];
                    for (int p = 0; p < parts.Length && found < 0; p++)
                        if (parts[p].Contains(a) && parts[p].Contains(b) && parts[p].Contains(c)) found = p;
                    if (found < 0)
                    {
                        if (kept != null) { kept.Add(ia); kept.Add(ib); kept.Add(ic); }
                        continue;
                    }
                    if (kept == null)
                    {
                        kept = new List<int>(triangles.Length);
                        for (int i = 0; i < t; i++) kept.Add(triangles[i]);
                    }
                    round ??= new List<int>();
                    var normal = Vector3.Cross(b - a, c - a).normalized;
                    added.Add(parts[found], _roundedFirst, a, b, c, normal, normal, normal, data.uv[ia], data.uv[ib], data.uv[ic], ia, ib, ic, round);
                }
                if (round == null) continue;
                kept.AddRange(round);
                _roundedSurfaces.Add((s, triangles, kept.ToArray()));
            }
            if (_roundedSurfaces.Count == 0) return;
            _roundedPoints = added;
            data.vertices = Joined(data.vertices, added.Points);
            data.uv = Joined(data.uv, added.Uv);

            static T[] Joined<T>(T[] first, List<T> rest)
            {
                var all = new T[first.Length + rest.Count];
                first.CopyTo(all, 0);
                rest.CopyTo(all, first.Length);
                return all;
            }
        }

        private void FinishRoundedParts()
        {
            if (_roundedPoints == null) return;
            var normals = _mesh.normals;
            _roundedPoints.Normals.CopyTo(normals, _roundedFirst);
            _mesh.normals = normals;
            _roundedPoints = null;
        }

        private void ApplyRoundedParts()
        {
            if (!_mesh || _roundedSurfaces.Count == 0) return;
            foreach (var (surface, original, rounded) in _roundedSurfaces)
            {
                if (_indoorFaces.Exists(face => face.surface == surface)) continue; // the 3D plants already changed it
                var shown = AssetMode.IsReimagined ? rounded : original;
                if (_capturedTriangles != null) _capturedTriangles[surface] = shown;
                _mesh.SetTriangles(shown, surface, false);
            }
            if (_lastHiddenGroups != null) HideCapturedVertices(_lastHiddenGroups);
        }
    }
}
