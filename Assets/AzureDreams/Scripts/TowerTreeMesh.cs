using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The tree that grows as Koh climbs the tower (TowerGameController.TowerTree.cs). Every stage comes from the same
    /// parts, so it reads as one plant: bent trunk, roots, boughs and a crown of leaf lobes. Submeshes: 0 bark,
    /// 1 leaves, 2 the dark of the hollow (giant only).
    /// </summary>
    internal sealed class TowerTreeMesh
    {
        // Classic: islands of the captured town page the native trees use (Monsbaiya.obj, page 12, 256 px).
        // The bark is drawn darker towards the crown; only its even lower half repeats without bands.
        private static readonly Rect NativeBark = Rect.MinMaxRect(128.5f / 256f, 24.5f / 256f, 159.5f / 256f, 55.5f / 256f);

        internal const float GiantRadius = 3.5f;
        internal const float DoorHalfWidth = .68f, DoorHeight = 2.15f;

        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int>[] _triangles = { new(), new(), new() };
        private readonly System.Random _random;
        private readonly bool _native;
        private bool _paintedGiant;

        private TowerTreeMesh(bool native, int seed) { _native = native; _random = new System.Random(seed); }

        private float Range(float from, float to) => from + (to - from) * (float)_random.NextDouble();

        private static readonly Dictionary<int, Mesh> Built = new();

        /// <summary>Shared by every rebuild of the town: never destroy it.</summary>
        internal static Mesh Build(int stage, bool native)
        {
            int key = stage * 2 + (native ? 1 : 0);
            if (!Built.TryGetValue(key, out var mesh) || !mesh) Built[key] = mesh = Create(stage, native);
            return mesh;
        }

        private static Mesh Create(int stage, bool native)
        {
            var tree = new TowerTreeMesh(native, 40 + stage);
            switch (stage)
            {
                case 1: tree.Sprout(); break;
                case 2: tree.Tree(2.25f, .74f, .085f, 9, 4, false); break;
                case 3: tree.Tree(4f, 1.45f, .28f, 22, 6, false); break;
                default: tree._paintedGiant = !native; tree.Tree(11f, 5.6f, GiantRadius, 46, 13, true); break;
            }
            return tree.Finish("Tower tree " + stage, stage == 1 ? 1.35f : 1f);
        }

        private Mesh Finish(string name, float scale)
        {
            if (scale != 1f) for (int i = 0; i < _vertices.Count; i++) _vertices[i] *= scale;
            var mesh = new Mesh { name = name, subMeshCount = _triangles.Length };
            if (_vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices); mesh.SetNormals(_normals); mesh.SetColors(_colors); mesh.SetUVs(0, _uv);
            for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Sprout()
        {
            Vector3 top = new(.015f, .26f, 0f);
            Tube(Arc(Vector3.zero, top, 0f, 4), .027f, .017f, 6);
            Leaf(top, Polar(15f, .37f, .16f), .14f);
            Leaf(top, Polar(195f, .32f, .12f), .13f);
        }

        private void Tree(float height, float crown, float trunk, int lobes, int roots, bool hollow)
        {
            float fork = height * (hollow ? .46f : .44f);
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 9; i++)
            {
                float t = i / 9f;
                // The giant stays straight up to the top of its doorway.
                path.Add(new Vector3(Mathf.Sin(t * 2.6f) * trunk * (hollow ? .09f : .25f) * (hollow ? Mathf.Clamp01(t * 2f - 1f) : 1f), fork * t, 0f));
                radii.Add(TrunkRadius(trunk, t));
            }
            Tube(path, radii, hollow ? 28 : 12, hollow ? .035f : 0f);

            for (int i = 0; i < roots; i++)
            {
                float angle = 360f * (i + .5f) / roots + Range(-7f, 7f);
                // The front (+z, towards the path) belongs to the doorway.
                if (hollow && Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) < 38f) continue;
                float reach = trunk * (hollow ? Range(1.32f, 1.6f) : Range(2.8f, 3.8f));
                float bend = Range(-12f, 12f);
                if (hollow)
                {
                    var root = new List<Vector3>(11);
                    var widths = new List<float>(11);
                    float start = trunk * Range(.63f, .84f);
                    for (int j = 0; j <= 10; j++)
                    {
                        float t = j / 10f;
                        float angleAt = angle + bend * Mathf.Sin(t * Mathf.PI);
                        root.Add(Polar(angleAt, Mathf.Lerp(trunk * .68f, reach, t),
                            start * (1f - t) * (1f - t) - .15f * t));
                        widths.Add(Mathf.Lerp(.76f, .05f, t * t));
                    }
                    Tube(root, widths, 10);
                }
                else
                    Tube(Arc(Polar(angle, trunk * .7f, trunk * Range(.65f, 1f)), Polar(angle + bend, reach, -trunk * .12f),
                        trunk * .12f, 7), trunk * .5f, trunk * .08f, 7);
            }
            if (hollow) Doorway(trunk, fork);

            Vector3 crotch = path[^1];
            int boughs = hollow ? 7 : 4;
            for (int i = 0; i < boughs; i++)
            {
                Vector3 end = crotch + Polar(360f * i / boughs + Range(-12f, 12f), crown * Range(.45f, .6f), (height - fork) * Range(.3f, .5f));
                Tube(Arc(crotch + Vector3.down * trunk * .4f, end, -crown * .08f, 6), trunk * (hollow ? .29f : .5f), trunk * .12f, 8);
            }

            if (lobes < 12)
            {
                // Small low shoots distinguish a sapling from a scaled-down mature canopy.
                for (int i = 0; i < 2; i++)
                {
                    float angle = 20f + i * 180f;
                    var bud = path[5 + i] + Polar(angle, .29f, .21f);
                    Tube(Arc(path[5 + i], bud, -.03f, 4), .043f, .015f, 6);
                    Leaf(bud, Polar(angle + 27f, .24f, .1f), .09f);
                    Leaf(bud, Polar(angle - 38f, .19f, .16f), .08f);
                }
            }

            int crownStart = _vertices.Count;
            // Crown: lobes on a flattened dome, smaller towards the top, a few hanging at the rim.
            float middle = height * .72f, rise = height - middle;
            Lobe(new Vector3(crotch.x, middle + rise * .1f, crotch.z), crown * .66f, rise * .8f, 1);
            for (int i = 0; i < lobes; i++)
            {
                float t = (i + .5f) / lobes;
                float size = crown * Mathf.Lerp(.36f, .3f, t) * Range(.88f, 1.12f) * (lobes < 12 ? 1.35f : 1f);
                var centre = Polar(i * 137.5f, (crown - size * .7f) * Mathf.Sqrt(1f - t),
                    middle + (rise - size * .55f) * Mathf.Sin(t * Mathf.PI * .5f) - (t < .3f ? size * .35f : 0f));
                Lobe(centre, size, size * .72f, i);
            }

            // Fit the actual canopy, including its irregular outer tufts. Keep the fork and doorway fixed.
            var bounds = new Bounds(_vertices[crownStart], Vector3.zero);
            for (int i = crownStart + 1; i < _vertices.Count; i++) bounds.Encapsulate(_vertices[i]);
            float diameter = hollow ? 11.2f : lobes < 12 ? 1.5f : 3f;
            Vector3 scale = new(diameter / bounds.size.x, (height - fork) / (bounds.max.y - fork), diameter / bounds.size.z);
            Vector3 origin = new(bounds.center.x, fork, bounds.center.z);
            for (int i = crownStart; i < _vertices.Count; i++)
            {
                _vertices[i] = Vector3.Scale(_vertices[i] - origin, scale) + Vector3.up * fork;
                var n = _normals[i];
                _normals[i] = new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z).normalized;
            }
        }

        // Widens into the roots.
        private static float TrunkRadius(float trunk, float t) =>
            trunk == GiantRadius ? trunk * (1f - .19f * t - .24f * t * t) :
            trunk * (Mathf.Lerp(1f, .62f, t) + .32f * Mathf.Pow(1f - Mathf.Clamp01(t * 2.6f), 2f));

        // A dark arch between two roots that rise beside it and meet above: a hole the size of a door.
        private void Doorway(float trunk, float fork)
        {
            const int columns = 10, rows = 12;
            const float arch = DoorHeight - DoorHalfWidth;
            float Surface(float x, float y)
            {
                float r = TrunkRadius(trunk, Mathf.Clamp01(y / fork)) * 1.04f;
                return Mathf.Sqrt(Mathf.Max(.01f, r * r - x * x)) + .05f;
            }
            Vector3 Point(int column, int row, out Color color)
            {
                float y = DoorHeight * row / rows, side = column * 2f / columns - 1f;
                float half = y <= arch ? DoorHalfWidth : Mathf.Sqrt(Mathf.Max(0f, DoorHalfWidth * DoorHalfWidth - (y - arch) * (y - arch)));
                // Light reaches only the rim and the threshold.
                float lit = Mathf.Pow(Mathf.Max(Mathf.Abs(side), y / DoorHeight), 5f) * .16f + Mathf.Pow(1f - y / DoorHeight, 6f) * .12f;
                color = new Color(lit, lit * .68f, lit * .42f, 1f);
                return new Vector3(side * half, y, Surface(side * half, y));
            }
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int at = _vertices.Count;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int c = column + (corner is 1 or 2 ? 1 : 0), r = row + (corner >= 2 ? 1 : 0);
                        Add(Point(c, r, out var color), Vector3.forward, color, new Vector2(c / (float)columns, r / (float)rows));
                    }
                    Quad(2, at);
                }
            for (int side = -1; side <= 1; side += 2)
            {
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 12; i++)
                {
                    // Down the side of the opening, then out over the grass.
                    float t = i / 12f, x, y;
                    if (t < .4f)
                    {
                        float a = Mathf.Lerp(94f, 0f, t / .4f) * Mathf.Deg2Rad;
                        x = Mathf.Cos(a) * (DoorHalfWidth + .16f);
                        y = arch + Mathf.Sin(a) * (DoorHalfWidth + .2f);
                    }
                    else
                    {
                        float s = (t - .4f) / .6f;
                        x = DoorHalfWidth + .16f + s * s * 1.1f;
                        y = Mathf.Lerp(arch, -.08f, s);
                    }
                    float reach = Mathf.Max(0f, t - .55f);
                    path.Add(new Vector3(x * side, y, Surface(Mathf.Min(x, 1.2f), Mathf.Max(0f, y)) + reach * reach * 7f));
                    radii.Add(t < .7f ? .3f : Mathf.Lerp(.3f, .1f, (t - .7f) / .3f));
                }
                Tube(path, radii, 10);
            }
        }

        private static Vector3 Polar(float degrees, float radius, float y) =>
            new(Mathf.Cos(degrees * Mathf.Deg2Rad) * radius, y, Mathf.Sin(degrees * Mathf.Deg2Rad) * radius);

        private static List<Vector3> Arc(Vector3 from, Vector3 to, float bulge, int segments)
        {
            var path = new List<Vector3>(segments + 1);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                path.Add(Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * bulge));
            }
            return path;
        }

        private void Tube(List<Vector3> path, float from, float to, int sides)
        {
            var radii = new List<float>(path.Count);
            for (int i = 0; i < path.Count; i++) radii.Add(Mathf.Lerp(from, to, i / (path.Count - 1f)));
            Tube(path, radii, sides);
        }

        private void Tube(List<Vector3> path, List<float> radii, int sides, float ridges = 0f)
        {
            var points = new Vector3[path.Count, sides];
            var normals = new Vector3[path.Count, sides];
            var along = new float[path.Count];
            var right = Vector3.zero;
            for (int ring = 0; ring < path.Count; ring++)
            {
                var forward = (path[Mathf.Min(ring + 1, path.Count - 1)] - path[Mathf.Max(ring - 1, 0)]).normalized;
                if (ring == 0) right = Mathf.Abs(forward.y) > .9f ? Vector3.right : Vector3.Cross(forward, Vector3.up);
                else along[ring] = along[ring - 1] + (path[ring] - path[ring - 1]).magnitude;
                right = Vector3.ProjectOnPlane(right, forward).normalized;
                var up = Vector3.Cross(forward, right);
                for (int side = 0; side < sides; side++)
                {
                    float angle = Mathf.PI * 2f * side / sides;
                    var radial = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    points[ring, side] = path[ring] + radial * (radii[ring] * (1f + (ring == 0 ? 0f : ridges) * Mathf.Sin(angle * 7f + ring * .25f)));
                    normals[ring, side] = radial;
                }
            }
            // Keep whole repeats around the tube so the bark closes without a seam.
            float repeat = _paintedGiant ? 5.5f : 1.6f;
            float around = Mathf.Max(1f, Mathf.Round(radii[0] * Mathf.PI * 2f / repeat));
            var brown = new Color(.36f, .26f, .16f) * Range(.9f, 1.1f);
            for (int ring = 0; ring < path.Count - 1; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int at = _vertices.Count;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int s = side + (corner is 1 or 2 ? 1 : 0), r = ring + (corner >= 2 ? 1 : 0);
                        var point = points[r, s % sides];
                        var tint = brown;
                        if (_paintedGiant)
                        {
                            // Occlusion beneath the canopy and in the flutes between buttresses.
                            float groove = ridges > 0f ? Mathf.Sin(Mathf.PI * 14f * s / sides + r * .25f) : .5f;
                            float light = (.83f + .17f * groove) * Mathf.Lerp(1f, .72f, Mathf.SmoothStep(0f, 1f, point.y / 6f));
                            tint = new Color(.61f, .57f, .62f) * light;
                        }
                        Add(point, normals[r, s % sides], tint, _native
                            ? Island(NativeBark, s & 1, r & 1) : new Vector2(around * s / sides, along[r] / repeat));
                    }
                    Quad(0, at);
                }
        }

        private static Vector2 Island(Rect island, float u, float v) =>
            new(Mathf.Lerp(island.xMin, island.xMax, u), Mathf.Lerp(island.yMin, island.yMax, v));

        // Four 32 px leaf tiles above each other on the native page.
        private static Rect NativeLeaves(int tile) =>
            Rect.MinMaxRect(224.5f / 256f, (tile * 32 + .5f) / 256f, 255.5f / 256f, (tile * 32 + 31.5f) / 256f);

        private void Lobe(Vector3 centre, float radius, float height, int index)
        {
            int around = radius > 1f ? 14 : 10;
            const int rings = 8;
            float phase = Range(0f, 6f), shade = Range(.88f, 1.12f);
            var green = Color.Lerp(new Color(.24f, .34f, .12f), new Color(.43f, .49f, .21f), Range(0f, 1f)) * shade;
            if (_paintedGiant)
                green = Color.Lerp(new Color(.64f, .77f, .74f), new Color(1f, 1f, .92f), Mathf.Clamp01((centre.y - 6f) / 4f)) * shade;
            (Vector3 point, Vector3 normal) At(int ring, int segment)
            {
                float latitude = Mathf.PI * ring / rings, longitude = Mathf.PI * 2f * (segment % around) / around;
                var n = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude) * Mathf.Sin(longitude));
                float bump = 1f + .07f * Mathf.Sin(longitude * 4f + phase + ring) * Mathf.Sin(latitude);
                return (centre + new Vector3(n.x * radius, n.y * height, n.z * radius) * bump,
                    new Vector3(n.x / radius, n.y / height, n.z / radius).normalized);
            }
            for (int ring = 0; ring < rings; ring++)
                for (int segment = 0; segment < around; segment++)
                {
                    int at = _vertices.Count;
                    var tile = NativeLeaves((index + ring) & 3);
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int s = segment + (corner is 1 or 2 ? 1 : 0), r = ring + (corner >= 2 ? 1 : 0);
                        var (point, normal) = At(r, s);
                        Add(point, normal, green, _native ? Island(tile, s & 1, r & 1) : new Vector2(.5f + normal.x * .5f, .5f + normal.z * .5f));
                    }
                    Quad(1, at);
                }
        }

        private void Leaf(Vector3 from, Vector3 reach, float width)
        {
            // Two-sided blade folded along its vein.
            var side = Vector3.Cross(reach, Vector3.up).normalized * width;
            var normal = Vector3.Cross(side, reach).normalized;
            if (normal.y < 0f) normal = -normal;
            var tile = NativeLeaves(0);
            const int slices = 8;
            for (int half = -1; half <= 1; half += 2)
                for (int face = -1; face <= 1; face += 2)
                    for (int i = 0; i < slices; i++)
                    {
                        int at = _vertices.Count;
                        for (int j = 0; j < 4; j++)
                        {
                            float t = (i + (j >= 2 ? 1 : 0)) / (float)slices;
                            float edge = j is 1 or 2 ? half : 0;
                            float curve = Mathf.Sin(t * Mathf.PI);
                            var point = from + reach * t + side * (edge * curve)
                                + Vector3.up * (curve * width * (edge == 0 ? .65f : .38f));
                            float u = .5f + edge * curve * .49f;
                            Add(point, (normal + side.normalized * edge * .35f).normalized * face,
                                edge == 0 ? new Color(.62f, .8f, .22f) : new Color(.35f, .55f, .12f),
                                _native ? Island(tile, u, t) : new Vector2(u, t));
                        }
                        Quad(1, at);
                    }
        }

        private void Add(Vector3 position, Vector3 normal, Color color, Vector2 uv)
        {
            color.a = 1f;
            _vertices.Add(position); _normals.Add(normal); _colors.Add(color); _uv.Add(uv);
        }

        private void Quad(int surface, int at)
        {
            Triangle(surface, at, at + 1, at + 2);
            Triangle(surface, at, at + 2, at + 3);
        }

        // Wound so the face looks along its normals; collapsed ones (poles) are dropped.
        private void Triangle(int surface, int a, int b, int c)
        {
            var face = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            if (face.sqrMagnitude < 1e-12f) return;
            bool outward = Vector3.Dot(face, _normals[a] + _normals[b] + _normals[c]) >= 0f;
            var list = _triangles[surface];
            list.Add(a); list.Add(outward ? b : c); list.Add(outward ? c : b);
        }
    }
}
