using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned town only: signs, wells, windmill bases, the south gate's studs and the two leafy trees, rebuilt with
    /// painted art (Tools/build_town_details_atlas.py). In the capture they are a few pixels of the PS1 pages. The original
    /// triangles leave the visible mesh and one mesh with one atlas takes their place; Classic keeps the capture.
    /// Positions come from Monsbaiya.obj and Construction/hospital.bytes (world coordinates).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string TownDetailArt = "Town/Details/";
        private Texture2D _townDetailAtlas;

        // Material of the capture -> world box of the triangles that are replaced.
        private static readonly (string material, Bounds box)[] s_replacedTownDetails =
        {
            ("page_8_clut_29702", DetailBox(97f, 2.3f, 79.8f, 99f, 4.4f, 81.1f)),    // bar: bunch of grapes
            ("page_13_clut_32264", DetailBox(97f, 2.9f, 79.8f, 99f, 4.1f, 81.1f)),   // its leaves
            ("page_13_clut_32263", DetailBox(82.7f, 2.2f, 67.9f, 85.4f, 4.2f, 69.1f)), // carpenter: hammer
            ("page_13_clut_32256", DetailBox(28.9f, 1.9f, 67.9f, 31.1f, 4.1f, 69f)),  // monster shop: disc
            ("page_10_clut_30722", DetailBox(62.9f, 3.9f, 118.9f, 65.1f, 4.1f, 120.1f)), // south gate: studs
            ("page_8_clut_29643", DetailBox(0f, 0f, 80f, 128f, .3f, 110f)),          // windmills: the four plates
            ("page_8_clut_29706", DetailBox(0f, -.1f, 80f, 128f, 1.1f, 110f)),       // and the four entrances
            ("page_11_clut_29384", DetailBox(0f, 1f, 36f, 128f, 5f, 44f)),           // trees beside the way to the tower
            ("page_11_clut_29376", DetailBox(0f, 1f, 36f, 128f, 5f, 44f)),
            ("page_11_clut_29383", DetailBox(0f, 1f, 36f, 128f, 5f, 44f)),
        };
        private static readonly Vector2[] s_townWells =
        {
            new(99f, 31f), new(16f, 32f), new(20f, 48f), new(76f, 48f), new(102f, 48f), new(54f, 49f), new(36f, 51f),
            new(26f, 88f), new(102f, 107f)
        };
        private static readonly Vector2[] s_townLeafyTrees = { new(60f, 40f), new(80f, 40f) };

        private static Bounds DetailBox(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return box;
        }

        private static bool ReplacedHospitalCross(string texture) => texture is "page_13_clut_32325" or "page_13_clut_32327";

        private void BuildTownDetails(GameObject town)
        {
            if (!town || !AssetMode.IsReimagined) return;
            _townDetailAtlas = AssetMode.Load<Texture2D>(TownDetailArt + "TownDetails");
            var cells = TownDetailCells("TownDetails");
            var material = NewTownDetailMaterial("HD town details", _townDetailAtlas, .12f);
            if (cells == null || !material) return;

            var wells = new List<Vector2>();
            var trees = new List<Vector2>();
            var mills = new HashSet<Vector2Int>();
            var signs = new HashSet<string>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>())
                RemoveReplacedDetails(filter, wells, trees, mills, signs);

            ulong key = MeshKey(MeshKeyStart, 70);
            foreach (var arch in TownHouseDoor.StoneArches)
                key = MeshKey(key, IsBuiltLot(arch) ? 1 : 0);
            foreach (var lot in _builtTownLots)
                if (lot.Id == "temple") key = MeshKey(MeshKey(key, 70), lot.WorldOffset.GetHashCode());
            foreach (string sign in signs) key = MeshKey(key, sign[^1] * 31 + sign[^2]);
            foreach (var well in wells) key = MeshKey(MeshKey(key, (int)well.x), (int)well.y);
            foreach (var tree in trees) key = MeshKey(MeshKey(key, (int)tree.x), (int)tree.y);
            foreach (var mill in mills) key = MeshKey(MeshKey(key, mill.x), mill.y);
            foreach (var project in _builtTownLots)
                if (project.Id == "hospital") key = MeshKey(MeshKey(key, 10), project.WorldOffset.GetHashCode());
            if (!KeptTownMesh(key, out var mesh))
            {
                mesh = TownDetailMesh(cells, wells, trees, mills, signs);
                KeepTownMesh(key, mesh);
            }
            var root = new GameObject("Redesigned - town details");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            AddTownDetailRenderer(root.transform, "Details", mesh, material);
        }

        private Mesh TownDetailMesh(Dictionary<string, Rect> cells, List<Vector2> wells, List<Vector2> trees, HashSet<Vector2Int> mills, HashSet<string> signs)
        {
            var builder = new TownDetailBuilder(cells, transform.worldToLocalMatrix);
            // Seen on screen the way they are painted: the town camera mirrors X and looks towards -Z.
            if (signs.Contains("page_8_clut_29702")) builder.Sign("BarSign", new Vector3(98f, 3.3f, 80.3f), 2.05f, .42f);
            if (signs.Contains("page_13_clut_32263")) builder.Sign("CarpenterSign", new Vector3(84.05f, 3.25f, 68.28f), 2.15f, .42f);
            if (signs.Contains("page_13_clut_32256")) builder.Sign("MonsterShopSign", new Vector3(30f, 3.05f, 68.27f), 2.1f, .42f);
            if (signs.Contains("page_10_clut_30722")) builder.Flat("SouthGatePair", 63f, 65f, 119f, 120f, 4.012f);
            foreach (var project in _builtTownLots)
                if (project.Id == "hospital")
                    builder.Sign("HospitalSign", new Vector3(16f + project.WorldOffset.x, 2.88f, 69.5f + project.WorldOffset.y), 1.85f, .28f);
            foreach (var arch in TownHouseDoor.StoneArches)
                if (!IsBuiltLot(arch)) builder.StonePortal(arch);
            foreach (var lot in _builtTownLots)
                if (lot.Id == "temple") builder.Temple(lot.WorldOffset);
            builder.BridgeCaps(84f);
            builder.BridgeCaps(102f);
            foreach (var mill in mills) builder.Mill(mill.x, mill.y);
            foreach (var well in wells) builder.Well(well);
            foreach (var tree in trees) builder.LeafyTree(tree);
            return builder.Finish("HD town details");
        }

        private static void AddTownDetailRenderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
        }

        private Material NewTownDetailMaterial(string label, Texture2D atlas, float bend)
        {
            var shader = AssetMode.Load<Shader>("Shaders/TownDetail");
            if (!shader || !atlas) return null;
            var material = new Material(shader) { name = label, mainTexture = atlas };
            material.SetFloat("_Bend", bend);
            _constructionGeometry.Add(material);
            return material;
        }

        /// <summary>"name x y w h" per line, 0..1 from the bottom left.</summary>
        internal static Dictionary<string, Rect> TownDetailCells(string atlas)
        {
            var text = AssetMode.Load<TextAsset>(TownDetailArt + atlas + "_Cells");
            if (!text) return null;
            var cells = new Dictionary<string, Rect>();
            foreach (string line in text.text.Split('\n'))
            {
                var part = line.Trim().Split(' ');
                if (part.Length == 5) cells[part[0]] = new Rect(Number(1), Number(2), Number(3), Number(4));
                float Number(int i) => float.Parse(part[i], System.Globalization.CultureInfo.InvariantCulture);
            }
            return cells;
        }

        private void RemoveReplacedDetails(MeshFilter filter, List<Vector2> wells, List<Vector2> trees, HashSet<Vector2Int> mills, HashSet<string> signs)
        {
            var source = filter.sharedMesh;
            if (!source || !source.isReadable || !filter.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            var vertices = TownMeshScratch.Vertices(source);
            var toWorld = filter.transform.localToWorldMatrix;
            Mesh copy = null;
            for (int sub = 0; sub < Mathf.Min(source.subMeshCount, materials.Length); sub++)
            {
                if (!materials[sub]) continue;
                string name = materials[sub].name.Replace(" (Instance)", "");
                // The rim is shared with the bridges, the posts and the inside with other objects: by place.
                bool well = name is "page_137_clut_28736" or "page_137_clut_28808" or "page_13_clut_32259" or "page_13_clut_32264";
                bool trunk = name == "page_12_clut_32389";
                bool listed = false;
                foreach (var (material, _) in s_replacedTownDetails) listed |= material == name;
                if (!well && !trunk && !listed) continue;
                var indices = TownMeshScratch.Triangles(source, sub);
                List<int> kept = null;
                for (int t = 0; t + 2 < indices.Count; t += 3)
                {
                    var center = toWorld.MultiplyPoint3x4((vertices[indices[t]] + vertices[indices[t + 1]] + vertices[indices[t + 2]]) / 3f);
                    if (Replaced(center)) kept ??= TownMeshScratch.Kept(indices, t);
                    else if (kept != null) { kept.Add(indices[t]); kept.Add(indices[t + 1]); kept.Add(indices[t + 2]); }
                }
                if (kept == null) continue;
                if (!copy)
                {
                    copy = IsTownMeshCopy(source) ? source : Instantiate(source);
                    if (copy != source) { filter.sharedMesh = copy; _constructionGeometry.Add(copy); }
                }
                copy.SetTriangles(kept, sub, false);

                bool Replaced(Vector3 at)
                {
                    if (listed)
                        foreach (var (material, box) in s_replacedTownDetails)
                            if (material == name && box.Contains(at))
                            {
                                // The middle of a plate or entrance never lies in the tower's own tile: only the plates tell which one it is.
                                if (name == "page_8_clut_29643") AddMill(at);
                                signs.Add(name);
                                return true;
                            }
                    if (well)
                        foreach (var place in s_townWells)
                            if (Mathf.Abs(at.x - place.x) < .8f && Mathf.Abs(at.z - place.y) < .8f && at.y < 2.1f)
                            {
                                if (!wells.Contains(place)) wells.Add(place);
                                return true;
                            }
                    if (trunk)
                        foreach (var place in s_townLeafyTrees)
                            if (Mathf.Abs(at.x - place.x) < .9f && Mathf.Abs(at.z - place.y) < .9f)
                            {
                                if (!trees.Contains(place)) trees.Add(place);
                                return true;
                            }
                    return false;
                }

                void AddMill(Vector3 at)
                {
                    foreach (var corner in s_townMills)
                        if (Mathf.Abs(at.x - corner.x - .5f) < 1.6f && Mathf.Abs(at.z - corner.y - .5f) < 1.6f) mills.Add(corner);
                }
            }
        }

        // Corner of the tile the tower of each windmill stands on (page_8_clut_29706).
        private static readonly Vector2Int[] s_townMills =
        {
            new(44, 90), new(51, 90), new(44, 96), new(51, 96), new(78, 90), new(85, 90), new(78, 96), new(85, 96)
        };
    }

    /// <summary>Collects the pieces of the painted town objects in one mesh.</summary>
    internal sealed partial class TownDetailBuilder
    {
        private readonly Dictionary<string, Rect> _cells;
        private readonly Matrix4x4 _local;
        private readonly List<Vector3> _points = new(), _normals = new();
        private readonly List<Color32> _colors = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int> _faces = new();

        internal TownDetailBuilder(Dictionary<string, Rect> cells, Matrix4x4 local) { _cells = cells; _local = local; }

        private int Point(Vector3 at, Vector3 normal, Rect cell, float u, float v, float light = 1f, float sway = 0f)
        {
            _points.Add(_local.MultiplyPoint3x4(at));
            _normals.Add(_local.MultiplyVector(normal).normalized);
            _uv.Add(new Vector2(cell.x + cell.width * u, cell.y + cell.height * v));
            byte shade = (byte)Mathf.Clamp(light * 255f, 0f, 255f);
            _colors.Add(new Color32((byte)(shade * Tint.r), (byte)(shade * Tint.g), (byte)(shade * Tint.b), (byte)Mathf.Clamp(sway * 255f, 0f, 255f)));
            return _points.Count - 1;
        }

        private void Quad(int a, int b, int c, int d)
        {
            _faces.Add(a); _faces.Add(b); _faces.Add(c);
            _faces.Add(a); _faces.Add(c); _faces.Add(d);
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect cell, float light = 1f,
            float u0 = 0f, float v0 = 0f, float u1 = 1f, float v1 = 1f) =>
            Quad(Point(a, normal, cell, u0, v0, light), Point(b, normal, cell, u1, v0, light),
                Point(c, normal, cell, u1, v1, light), Point(d, normal, cell, u0, v1, light));

        /// <summary>A painted sign with body: its silhouette repeated from the back to the front face (+Z).</summary>
        internal void Sign(string name, Vector3 center, float height, float depth)
        {
            var cell = _cells[name];
            float half = height * .5f, wide = half * cell.width * 2f / cell.height; // the atlas is 2:1
            const int layers = 18;
            for (int i = 0; i < layers; i++)
            {
                float z = center.z + depth * i / (layers - 1f);
                float light = i == layers - 1 ? 1f : .46f + .16f * i / layers;
                Face(new Vector3(center.x - wide, center.y - half, z), new Vector3(center.x + wide, center.y - half, z),
                    new Vector3(center.x + wide, center.y + half, z), new Vector3(center.x - wide, center.y + half, z), Vector3.forward, cell, light);
            }
        }

        internal void Flat(string name, float x0, float x1, float z0, float z1, float y, int turns = 0)
        {
            var cell = _cells[name];
            // A little inside the art: its outer edge is soft.
            var uv = new[] { new Vector2(.02f, .98f), new Vector2(.98f, .98f), new Vector2(.98f, .02f), new Vector2(.02f, .02f) };
            var at = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };
            var p = new int[4];
            for (int i = 0; i < 4; i++) p[i] = Point(at[i], Vector3.up, cell, uv[(i + turns) & 3].x, uv[(i + turns) & 3].y);
            Quad(p[0], p[1], p[2], p[3]);
        }

        /// <summary>A rug over a raised block (its top between the two corners), its border on the sides and a runner down to the floor in front.</summary>
        internal void Carpet(Vector3 low, Vector3 high, float runX0, float runX1, float runZ)
        {
            const float o = .006f; // just off the captured faces
            float y = low.y + o;
            Flat("BarCarpet", low.x - o, high.x + o, low.z - o, high.z + o, y);
            var trim = _cells["BarTrim"];
            float x0 = low.x - o, x1 = high.x + o, z0 = low.z - o, z1 = high.z + o;
            const float a = .02f, b = .98f;
            Face(new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.forward, trim, .8f, a, .06f, b, .94f);
            Face(new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), new Vector3(x0, y, z0), new Vector3(x1, y, z0), Vector3.back, trim, .8f, a, .06f, b, .94f);
            Face(new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), Vector3.right, trim, .7f, a, .06f, b, .94f);
            Face(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x0, y, z1), new Vector3(x0, y, z0), Vector3.left, trim, .7f, a, .06f, b, .94f);
            var runner = _cells["BarRunner"];
            var up = new Vector3(0f, runZ - high.z, low.y).normalized;
            Vector3 lift = up * (2f * o);
            Face(new Vector3(runX0, 0f, runZ) + lift, new Vector3(runX1, 0f, runZ) + lift, new Vector3(runX1, low.y, high.z) + lift,
                new Vector3(runX0, low.y, high.z) + lift, up, runner, 1f, .03f, .02f, .97f, .5f);
        }

        /// <summary>Plates round the foot of a windmill and its four entrances; x, z = corner of the tower's own tile.</summary>
        internal void Mill(int x, int z)
        {
            Flat("WindmillBase", x, x + 1, z - 1, z, .135f);
            Flat("WindmillBase", x, x + 1, z + 1, z + 2, .135f, 2);
            Flat("WindmillBase", x - 1, x, z, z + 1, .135f, 1);
            Flat("WindmillBase", x + 1, x + 2, z, z + 1, .135f, 3);
            var cell = _cells["MillEntrance"];
            const float a = .02f, b = .98f;
            Face(new Vector3(x, 0, z + 1), new Vector3(x + 1, 0, z + 1), new Vector3(x + 1, 1, z + 1), new Vector3(x, 1, z + 1), Vector3.forward, cell, 1f, a, a, b, b);
            Face(new Vector3(x + 1, 0, z), new Vector3(x, 0, z), new Vector3(x, 1, z), new Vector3(x + 1, 1, z), Vector3.back, cell, 1f, a, a, b, b);
            Face(new Vector3(x + 1, 0, z + 1), new Vector3(x + 1, 0, z), new Vector3(x + 1, 1, z), new Vector3(x + 1, 1, z + 1), Vector3.right, cell, 1f, a, a, b, b);
            Face(new Vector3(x, 0, z), new Vector3(x, 0, z + 1), new Vector3(x, 1, z + 1), new Vector3(x, 1, z), Vector3.left, cell, 1f, a, a, b, b);
        }

        /// <summary>Stone ring, water, bucket and posts under the capture's own roof (y 2 .. 2.5).</summary>
        internal void Well(Vector2 at)
        {
            const float rim = .52f, outer = .76f, inner = .5f, lip = .1f;
            var c = new Vector3(at.x, 0f, at.y);
            Tube(c, outer - .04f, 0f, rim - lip, "WellWall", 24, 3, 1f, 1f);
            Tube(c, outer, rim - lip, rim, "WellWall", 24, 3, .8f, 1f, .78f, .98f);
            Tube(c, inner, -.1f, rim, "WellWall", 24, 2, .3f, .75f, .1f, .98f, true);
            var ring = _cells["WellRim"];
            for (int i = 0; i < 24; i++)
            {
                Vector3 a = Around(i / 24f), b = Around((i + 1) / 24f);
                // The painted ring: outer edge at .49 of the picture, inner at .31.
                Quad(Ring(a, outer, .485f), Ring(b, outer, .485f), Ring(b, inner, .32f), Ring(a, inner, .32f));
            }
            int Ring(Vector3 d, float radius, float r) => Point(c + d * radius + Vector3.up * rim, Vector3.up, ring, .5f + d.x * r, .5f + d.z * r);
            var water = _cells["WellWater"];
            int middle = Point(c + Vector3.up * .06f, Vector3.up, water, .5f, .5f, .95f), first = _points.Count;
            for (int i = 0; i < 24; i++) { var d = Around(i / 24f); Point(c + d * inner + Vector3.up * .06f, Vector3.up, water, .5f + d.x * .47f, .5f + d.z * .47f, .55f); }
            for (int i = 0; i < 24; i++) { _faces.Add(middle); _faces.Add(first + i); _faces.Add(first + (i + 1) % 24); }

            foreach (float x in new[] { -.68f, .68f })
            {
                foreach (float z in new[] { -.68f, .68f }) Beam(c + new Vector3(x, 0f, z), c + new Vector3(x, 2.05f, z), .075f, "WellPost", true);
                Beam(c + new Vector3(x, 1.5f, -.68f), c + new Vector3(x, 1.5f, .68f), .055f, "WellPost", false);
            }
            // The roller with its rope across the picture; the bucket hangs from it.
            var axle = _cells["WellAxle"];
            for (int side = 0; side < 4; side++)
            {
                float a0 = (side + .5f) * Mathf.PI * .5f, a1 = a0 + Mathf.PI * .5f, r = .15f;
                Vector3 p0 = new(0f, Mathf.Sin(a0) * r, Mathf.Cos(a0) * r), p1 = new(0f, Mathf.Sin(a1) * r, Mathf.Cos(a1) * r);
                var from = c + new Vector3(-.74f, 1.56f, 0f); var to = c + new Vector3(.74f, 1.56f, 0f);
                Face(from + p0, to + p0, to + p1, from + p1, (p0 + p1).normalized, axle, 1f, 0f, .06f, 1f, .94f);
            }
            Beam(c + new Vector3(0f, 1.18f, 0f), c + new Vector3(0f, 1.5f, 0f), .018f, "WellAxle", false, .42f, .58f);
            var bucket = _cells["WellBucket"];
            const int sides = 12;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Around(i / (float)sides), b = Around((i + 1f) / sides);
                // Front and back show the same picture; its handle (the upper .4) becomes the card below.
                Quad(Staves(a, 0f), Staves(b, 0f), Staves(b, 1f), Staves(a, 1f));
            }
            int Staves(Vector3 d, float up) => Point(c + d * Mathf.Lerp(.125f, .165f, up) + Vector3.up * (.78f + .3f * up), d, bucket,
                .5f + d.x * Mathf.Lerp(.36f, .47f, up), Mathf.Lerp(.05f, .62f, up));
            Face(c + new Vector3(-.17f, 1.04f, 0f), c + new Vector3(.17f, 1.04f, 0f), c + new Vector3(.17f, 1.22f, 0f), c + new Vector3(-.17f, 1.22f, 0f),
                Vector3.forward, bucket, 1f, 0f, .6f, 1f, 1f);
        }

        /// <summary>A trunk with roots, and a crown of painted leaf clusters laid over a dome.</summary>
        internal void LeafyTree(Vector2 at)
        {
            var c = new Vector3(at.x, 0f, at.y);
            float seed = at.x * 1.7f;
            Vector3 Lean(float y) => c + new Vector3(Mathf.Sin(y * 1.1f + seed) * .09f, y, Mathf.Cos(y * .9f + seed) * .07f);
            Trunk(Lean, 2.7f, seed);
            for (int i = 0; i < 5; i++) // boughs into the crown
            {
                var d = Around(i / 5f + .07f);
                Bough(Lean(1.75f + .1f * (i % 3)), c + d * 1.15f + Vector3.up * (2.75f + .2f * (i % 2)), .13f, .05f);
            }
            var heart = c + Vector3.up * 2.75f;
            Clusters("TreeUnderstory", 9, 1.05f, 2.35f, -.25f, 1.5f, .62f, .45f);
            Clusters("TreeBranch", 11, 1.45f, 2.5f, .1f, 1.35f, .8f, 1f);
            Clusters("TreeCrown", 11, 1.32f, 2.72f, .55f, 1.5f, .88f, .8f);
            Clusters("TreeCrown", 8, .92f, 3.3f, .95f, 1.45f, .97f, .8f);
            Clusters("TreeCrown", 4, .4f, 3.7f, 1.6f, 1.35f, 1f, .8f);

            // Cards whose faces look outwards and up, so that from any side the dome shows its painted face.
            void Clusters(string name, int count, float radius, float y, float tilt, float size, float light, float sway)
            {
                var cell = _cells[name];
                float aspect = cell.width * 2f / cell.height;
                for (int i = 0; i < count; i++)
                {
                    float jitter = Mathf.Sin(seed + i * 12.9f + y * 7f), other = Mathf.Cos(seed * 2f + i * 7.7f + y * 3f);
                    var outwards = Around((i + .5f * (y * 2f % 1f) + .12f * jitter) / count);
                    var side = Vector3.Cross(Vector3.up, outwards);
                    var face = (outwards + Vector3.up * tilt).normalized;
                    var up = Vector3.Cross(face, side);
                    if (up.y < 0f) up = -up;
                    float half = size * .5f * (1f + .1f * other);
                    var middle = c + outwards * (radius + .08f * jitter) + Vector3.up * (y + .09f * other);
                    bool flip = (i & 1) == 1;
                    float shade = light * (1f + .06f * jitter);
                    int first = _points.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = k is 1 or 2 ? 1f : 0f, v = k > 1 ? 1f : 0f;
                        var p = middle + side * ((u - .5f) * 2f * half * aspect) + up * ((v - .5f) * 2f * half);
                        Point(p, (p - heart + Vector3.up * .5f).normalized, cell, flip ? 1f - u : u, v, shade * (v > 0f ? 1f : .86f), sway * (.55f + .25f * v));
                    }
                    Quad(first, first + 1, first + 2, first + 3);
                }
            }
        }

        private void Trunk(System.Func<float, Vector3> middle, float height, float seed)
        {
            var bark = _cells["Bark"];
            const int sides = 14, rows = 9;
            int first = _points.Count;
            for (int row = 0; row <= rows; row++)
            for (int i = 0; i <= sides; i++)
            {
                float t = row / (float)rows, angle = i / (float)sides;
                var d = Around(angle);
                float root = Mathf.Pow(1f - t, 7f) * (.3f + .22f * Mathf.Cos(angle * Mathf.PI * 2f * 5f + seed));
                float radius = Mathf.Lerp(.24f, .13f, t) + root + .012f * Mathf.Sin(angle * Mathf.PI * 2f * 7f + t * 9f);
                Point(middle(t * height) + d * radius, d + Vector3.up * root, bark, Mathf.PingPong(angle * 2f, 1f), Mathf.PingPong(t * 1.6f, 1f), Mathf.Lerp(1f, .62f, t));
            }
            for (int row = 0; row < rows; row++)
            for (int i = 0; i < sides; i++)
            {
                int a = first + row * (sides + 1) + i;
                Quad(a, a + 1, a + sides + 2, a + sides + 1);
            }
        }

        private void Bough(Vector3 from, Vector3 to, float thick, float thin)
        {
            var bark = _cells["Bark"];
            var along = (to - from).normalized;
            var side = Vector3.Cross(along, Vector3.up).normalized;
            var other = Vector3.Cross(side, along);
            int first = _points.Count;
            for (int row = 0; row < 2; row++)
            for (int i = 0; i <= 6; i++)
            {
                float angle = i / 6f * Mathf.PI * 2f;
                var d = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                Point((row == 0 ? from : to) + d * (row == 0 ? thick : thin), d, bark, Mathf.PingPong(i / 3f, 1f), row, .62f);
            }
            for (int i = 0; i < 6; i++) Quad(first + i, first + i + 1, first + i + 8, first + i + 7);
        }

        private static Vector3 Around(float turn) => new(Mathf.Cos(turn * Mathf.PI * 2f), 0f, Mathf.Sin(turn * Mathf.PI * 2f));

        // The picture repeats round the tube, mirrored every second time so that no seam shows.
        private void Tube(Vector3 c, float radius, float y0, float y1, string name, int sides, int repeats, float light0, float light1,
            float v0 = .02f, float v1 = .98f, bool inside = false)
        {
            var cell = _cells[name];
            int first = _points.Count;
            for (int i = 0; i <= sides; i++)
            {
                var d = Around(i / (float)sides);
                float u = Mathf.Lerp(.02f, .98f, Mathf.PingPong(i / (float)sides * repeats * 2f, 1f));
                Point(c + d * radius + Vector3.up * y0, inside ? -d : d, cell, u, v0, light0);
                Point(c + d * radius + Vector3.up * y1, inside ? -d : d, cell, u, v1, light1);
            }
            for (int i = 0; i < sides; i++) Quad(first + i * 2, first + i * 2 + 2, first + i * 2 + 3, first + i * 2 + 1);
        }

        private void Beam(Vector3 from, Vector3 to, float half, string name, bool headUp, float u0 = .12f, float u1 = .88f)
        {
            var cell = _cells[name];
            var along = (to - from).normalized;
            var side = Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.Cross(along, Vector3.up).normalized;
            var other = Vector3.Cross(along, side);
            float top = headUp ? .97f : .6f;
            for (int i = 0; i < 4; i++)
            {
                var n = i switch { 0 => side, 1 => other, 2 => -side, _ => -other };
                var s = i switch { 0 => other, 1 => -side, 2 => -other, _ => side };
                Face(from + (n - s) * half, from + (n + s) * half, to + (n + s) * half, to + (n - s) * half, n, cell, 1f, u0, .03f, u1, top);
            }
        }

        /// <summary>One small plant of the lawn: two crossed cards.</summary>
        internal void Plant(string name, Vector3 at, float height, float turn, float light)
        {
            var cell = _cells[name];
            float wide = height * .5f * cell.width / cell.height;
            for (int card = 0; card < 2; card++)
            {
                var side = Around(turn + card * .25f) * wide;
                int first = Point(at - side, Vector3.up, cell, 0f, 0f, light * .8f);
                Point(at + side, Vector3.up, cell, 1f, 0f, light * .8f);
                Point(at + side + Vector3.up * height, Vector3.up, cell, 1f, 1f, light, 1f);
                Point(at - side + Vector3.up * height, Vector3.up, cell, 0f, 1f, light, 1f);
                Quad(first, first + 1, first + 2, first + 3);
            }
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            if (_points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_faces, 0);
            return mesh;
        }
    }
}
