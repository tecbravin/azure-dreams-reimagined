using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Replace the horizontal cards after construction has removed occupied lots.
        private void BuildTownFlowerStems(GameObject town) => BuildGarden(town, false);

        private void BuildGarden(GameObject town, bool kohExpansion)
        {
            if (!town || (kohExpansion && !AssetMode.IsReimagined)) return;
            bool fountain = town == _fountainCollisionRoot;
            var pots = fountain ? null : BuildTownPlanterSoil(town);
            if (!kohExpansion && pots != null)
                foreach (var tile in pots) _townPlanters.Add(new Rect(tile.x, tile.y, 1f, 1f));
            if (!AssetMode.IsReimagined) return;
            // The raised beds in Construction/fountain.bytes have soil at Y=1.
            float ground = fountain ? 1f : kohExpansion ? .5f : .01f;
            var material = NewTownSurface("HD garden", 5, Color.white, true);
            if (!material) return;
            material.SetFloat("_Cull", 0f);
            var plants = new Dictionary<Vector3Int, (Vector3 point, int flower, int leaf)>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var materials = renderer.sharedMaterials;
                var uv = TownMeshScratch.Uv(source);
                var vertices = TownMeshScratch.Vertices(source);
                Mesh copy = null;
                for (int sub = 0; sub < Mathf.Min(source.subMeshCount, materials.Length); sub++)
                {
                    var mat = materials[sub];
                    if (!mat) continue;
                    string name = !fountain && !kohExpansion && mat.mainTexture ? mat.mainTexture.name : mat.name.Replace(" (Instance)", "");
                    int flower = TownFlowerVariant(name), leaf = TownPlantVariant(name);
                    bool whitePlanter = name == "page_8_clut_29578";
                    if (whitePlanter) flower = fountain ? 3 : HomeBloom;
                    if (flower == 0 && leaf == 0) continue;
                    var indices = TownMeshScratch.Triangles(source, sub);
                    List<int> kept = null;
                    for (int t = 0; t + 2 < indices.Count; t += 3)
                    {
                        int ia = indices[t], ib = indices[t+1], ic = indices[t+2];
                        Vector3 a = filter.transform.TransformPoint(vertices[ia]);
                        Vector3 b = filter.transform.TransformPoint(vertices[ib]);
                        Vector3 c = filter.transform.TransformPoint(vertices[ic]);
                        Vector3 min = Vector3.Min(a, Vector3.Min(b, c));
                        Vector3 max = Vector3.Max(a, Vector3.Max(b, c));
                        Vector3 size = max - min;
                        float width = flower == 0 ? 1f : .5f;
                        if (size.y < .002f && Mathf.Abs(size.x-width) < .002f && Mathf.Abs(size.z-width) < .002f &&
                            Matches(ia) && Matches(ib) && Matches(ic))
                        {
                            var center = (min + max) * .5f;
                            var tile = new Vector2Int(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.z));
                            bool potted = pots != null && pots.Contains(tile);
                            if (whitePlanter && !fountain && !potted)
                            {
                                if (kept != null) { kept.Add(ia); kept.Add(ib); kept.Add(ic); }
                                continue;
                            }
                            kept ??= TownMeshScratch.Kept(indices, t);
                            // Both leaf cards belong to one plant rooted in the soil at Y=.5.
                            if (potted && leaf != 0)
                                center = new Vector3(tile.x + .5f, .5f, tile.y + .5f);
                            plants[Vector3Int.RoundToInt(center * 1000f)] =
                                (center, flower, potted ? OutdoorPot : leaf);
                        }
                        else if (kept != null) { kept.Add(ia); kept.Add(ib); kept.Add(ic); }
                    }
                    if (kept != null)
                    {
                        if (!copy)
                        {
                            copy = IsTownMeshCopy(source) ? source : Instantiate(source);
                            if (copy != source) { filter.sharedMesh = copy; _constructionGeometry.Add(copy); }
                        }
                        copy.SetTriangles(kept, sub, false);
                    }

                    bool Matches(int index)
                    {
                        if (index >= uv.Count) return false;
                        if (flower != 0) return IsTownFlowerPetalUv(name, uv[index]);
                        var p = uv[index] * 256f;
                        return p.x >= 160.4f && p.x <= 191.6f && p.y >= 96.4f && p.y <= 127.6f;
                    }
                }
            }
            if (plants.Count == 0) return;
            var root = new GameObject("Redesigned - garden");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            // By 16-unit block: as one mesh, all 59,000 vertices of the town's flowers were drawn from anywhere in it.
            const float blockSize = 16f;
            var blocks = new Dictionary<Vector2Int, List<(Vector3 point, int flower, int leaf)>>();
            foreach (var plant in plants.Values)
            {
                var key = new Vector2Int(Mathf.FloorToInt(plant.point.x / blockSize), Mathf.FloorToInt(plant.point.z / blockSize));
                if (!blocks.TryGetValue(key, out var members)) blocks[key] = members = new();
                members.Add(plant);
            }
            var local = transform.worldToLocalMatrix;
            foreach (var members in blocks.Values)
            {
                ulong key = MeshKey(MeshKeyStart, ground.GetHashCode());
                for (int i = 0; i < 16; i++) key = MeshKey(key, local[i].GetHashCode());
                foreach (var (point, flower, leaf) in members)
                    key = MeshKey(MeshKey(MeshKey(MeshKey(key, point.x.GetHashCode()), point.y.GetHashCode()), point.z.GetHashCode()), flower * 31 + leaf);
                if (!KeptTownMesh(key, out var mesh))
                {
                    mesh = GardenMesh(members, ground, local);
                    KeepTownMesh(key, mesh);
                }
                var block = new GameObject("Garden block");
                block.transform.SetParent(root.transform, false);
                block.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = block.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                ConfigureStaticMeshRenderer(renderer);
            }

        }

        private const int OutdoorPot = 6;
        private const int HomeBloom = 6;
        internal const int ClinicBloom = 5;

        internal static Mesh GardenMesh(ICollection<(Vector3 point, int flower, int leaf)> plants,
            float ground, Matrix4x4 local)
        {
            var mesh = new Mesh { name = "HD town garden" };
            var points = new List<Vector3>(plants.Count * 150);
            var colors = new List<Color>(points.Capacity);
            var coords = new List<Vector2>(points.Capacity);
            var faces = new List<int>(plants.Count * 600);
            var up = Vector3.up;
            foreach (var (center, flower, leaf) in plants)
            {
                float phase = center.x * 4.13f + center.z * 7.37f + center.y * 5.23f;
                if (leaf >= 3 && flower == 0)
                {
                    // A recessed earth patch inside the rim, including pots whose original cap was black.
                    float half = leaf == 4 ? .407f : .304f;
                    if (leaf != OutdoorPot)
                    {
                        for (int z=0; z<=6; z++)
                        for (int x=0; x<=6; x++)
                        {
                            float shade = .68f+.1f*Mathf.Sin(phase+17*x+39*z);
                            if (x==0 || z==0 || x==6 || z==6) shade *= .64f;
                            Vertex(center+new Vector3((x-3)*half/3,.006f,(z-3)*half/3),
                                new Color(.43f,.225f,.095f)*shade,0,0);
                            if (x==0 || z==0) continue;
                            int n = points.Count-1;
                            Triangle(n-8,n-1,n);
                            Triangle(n-8,n,n-7);
                        }
                    }
                    // Potted foliage grows from one central stalk, shorter at the crown.
                    int layers = leaf == 4 ? 5 : leaf == 5 ? 2 : 3;
                    float height = leaf == OutdoorPot ? .53f : leaf == 4 ? 1.32f : leaf == 5 ? .25f : .47f;
                    var dark = new Color(.105f,.31f,.055f);
                    var light = new Color(.43f,.72f,.14f);
                    AddTownFlowerStem(points, coords, colors, faces, center + up*height, center, local, light, dark);
                    for (int k=0; k<layers; k++)
                    {
                        float t = k/(layers-1f);
                        var joint = center + up*Mathf.Lerp(.09f,height,t);
                        for (int j=0; j<7; j++)
                        {
                            float angle = phase + j*.898f + k*1.52f;
                            float length = (leaf == 4 ? .56f : .435f) * (1f-.31f*t+.1f*Mathf.Sin(angle*3));
                            Blade(joint, angle, length, length*.34f, -.065f+.25f*t+.045f*Mathf.Cos(angle),
                                Color.Lerp(dark,light,.28f+.52f*t+.14f*Mathf.Sin(angle*2)),false);
                        }
                    }
                    continue;
                }
                if (leaf != 0 && flower == 0)
                {
                    var green = leaf == 1 ? new Color(.43f,.65f,.15f) : new Color(.24f,.47f,.115f);
                    Vector3 basePoint = center - up * .21f;
                    for (int j = 0; j < 10; j++)
                    {
                        float length = (j < 6 ? .49f : .31f) + .035f * Mathf.Sin(phase + j);
                        Blade(basePoint, phase + j * 2.4f, length, length*.36f,
                            (j < 6 ? .105f : .30f) + .05f*Mathf.Cos(phase+j), green, false);
                    }
                    AddTownFlowerStem(points, coords, colors, faces, basePoint + up*.02f,
                        new Vector3(center.x,ground,center.z), local, green, green*.5f);
                    continue;
                }

                var top = center + up * (.035f * Mathf.Sin(phase));
                // Soil on the home planter is at y=.5 in both the town capture and home_1.bytes.
                bool home = flower == HomeBloom;
                var bottom = new Vector3(Mathf.Floor(top.x)+.5f,home || leaf == OutdoorPot ? .5f : ground,Mathf.Floor(top.z)+.5f);
                AddTownFlowerStem(points, coords, colors, faces, top, bottom,
                    local, new Color(.34f,.62f,.22f), new Color(.19f,.42f,.14f));
                for (int j = 0; j < 2; j++)
                {
                    float along = .5f + j*.24f;
                    var joint = Vector3.Lerp(bottom,top,along) + Vector3.right * (.036f*(1f-along));
                    Blade(joint,phase+j*2.8f,.21f,.065f,.085f,new Color(.38f,.61f,.11f),false);
                }
                Color petal = flower == 1 ? new Color(1f,.69f,.055f) :
                    flower == 4 ? new Color(.99f,.045f,.035f) :
                    flower == 2 ? new Color(1f,.37f,.46f) : new Color(.97f,.955f,.93f);
                bool roundedPetals = flower == ClinicBloom || home || leaf == OutdoorPot;
                int count = roundedPetals ? 12 : flower == 3 ? 10 : 8;
                for (int j = 0; j < count; j++)
                {
                    float angle = phase + j * (2f*Mathf.PI/count);
                    float tilt = home ? .065f*Mathf.Cos(angle-phase*.6f) : 0f;
                    Blade(top, angle, roundedPetals ? .245f : .236f, roundedPetals ? .069f : flower == 3 ? .054f : .081f,
                        .045f + tilt + .027f*Mathf.Sin(angle*3f), petal, true, roundedPetals);
                    Blade(top, angle + Mathf.PI/count, .158f, .053f,
                        .105f + tilt*.65f + .018f*Mathf.Cos(angle), petal, true, roundedPetals);
                }
                int hub = points.Count;
                Vertex(top + up*.096f, new Color(1f,.89f,.25f), .5f, .5f);
                for (int j = 0; j < 10; j++)
                {
                    float angle = phase + j * Mathf.PI*.2f;
                    Vertex(top + new Vector3(Mathf.Cos(angle)*.064f,.036f,Mathf.Sin(angle)*.064f),
                        new Color(.88f,.32f,.035f), 0, 0);
                    Triangle(hub,hub+1+(j+1)%10,hub+1+j);
                }
            }
            if (points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, coords);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            return mesh;

            void Vertex(Vector3 p, Color color, float u, float v)
            {
                points.Add(local.MultiplyPoint3x4(p));
                colors.Add(color);
                coords.Add(new Vector2(u,v));
            }

            void Triangle(int a,int b,int c)
            {
                faces.Add(a); faces.Add(b); faces.Add(c);
            }

            // Fold along the midrib. Petals curl up at the edges, leaves arch down at the tip.
            void Blade(Vector3 start, float angle, float length, float width, float rise, Color tint, bool bloom, bool rounded = false)
            {
                var dir = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var side = Vector3.Cross(up,dir);
                int first = points.Count;
                Vertex(start,tint*.46f,.5f,0);
                for (int row=0; row<3; row++)
                {
                    float v = .25f + row*.3f;
                    float spread = row == 1 ? 1f : row == 0 ? .62f : bloom ? .84f : .46f;
                    if (rounded && row == 2) spread = .72f;
                    float arch = 4f*v*(1f-v);
                    Vector3 mid = start + dir*(length*v) + up*(rise*v + arch*(bloom ? -.009f : .108f));
                    Vector3 edge = mid + up*((bloom ? .026f : -.045f)*spread);
                    Color shade = tint * (.54f + v*.52f);
                    Vertex(edge-side*(spread*width),shade,0,v);
                    Vertex(mid,Color.Lerp(shade,Color.white,bloom ? v*(tint.g < .1f ? .16f : .46f) : .13f),.5f,v);
                    Vertex(edge+side*(spread*width),shade*.88f,1,v);
                }
                Triangle(first,first+1,first+2);
                Triangle(first,first+2,first+3);
                for (int row=0; row<2; row++)
                for (int col=0; col<2; col++)
                {
                    int a = first+1+3*row+col;
                    Triangle(a,a+3,a+1);
                    Triangle(a+1,a+3,a+4);
                }
                if (rounded)
                {
                    int edge = points.Count;
                    var tip = start+dir*length+up*rise;
                    Color pearl = Color.Lerp(tint,Color.white,.36f);
                    Vertex(tip-dir*(length*.04f)-side*(width*.42f)+up*.012f,pearl,0,.96f);
                    Vertex(tip,pearl,.5f,1);
                    Vertex(tip-dir*(length*.04f)+side*(width*.42f)+up*.012f,pearl,1,.96f);
                    Triangle(edge-3,edge,edge-2);
                    Triangle(edge-2,edge,edge+1);
                    Triangle(edge-2,edge+1,edge-1);
                    Triangle(edge-1,edge+1,edge+2);
                    return;
                }
                Vertex(start+dir*length+up*rise,Color.Lerp(tint,Color.white,bloom ? (tint.g < .1f ? .13f : .34f) : .08f),.5f,1);
                Triangle(first+7,first+10,first+8);
                Triangle(first+8,first+10,first+9);
            }
        }

        private static bool IsTownFlowerPetalUv(string materialName, Vector2 uv)
        {
            Vector2 origin = materialName switch
            {
                "page_8_clut_29708" => new Vector2(128.5f, 48.5f),
                "page_8_clut_29709" => new Vector2(128.5f, 32.5f),
                "page_8_clut_29578" => new Vector2(128.5f, 64.5f),
                _ => new Vector2(144.5f, 32.5f)
            };
            Vector2 pixel = uv * 256f;
            return pixel.x >= origin.x - .1f && pixel.x <= origin.x + 15.1f &&
                   pixel.y >= origin.y - .1f && pixel.y <= origin.y + 15.1f;
        }

        private static void AddTownFlowerStem(List<Vector3> vertices, List<Vector2> uv, List<Color> colors,
            List<int> triangles, Vector3 worldTop, Vector3 worldBottom, Matrix4x4 localSpace, Color topColor, Color bottomColor)
        {
            const int sides = 5;
            const int segments = 2;
            const float radius = .014f;
            int start = vertices.Count;
            for (int row = 0; row <= segments; row++)
            {
                float along = row / (float)segments;
                Vector3 center = Vector3.Lerp(worldBottom, worldTop, along);
                center.x += Mathf.Sin(along * Mathf.PI) * .018f;
                float ringRadius = radius * Mathf.Lerp(.72f, 1f, along);
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * (Mathf.PI * 2f / sides);
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 world = center + radial * ringRadius;
                    vertices.Add(localSpace.MultiplyPoint3x4(world));
                    uv.Add(new Vector2(side / (float)sides, along));
                    colors.Add(Color.Lerp(bottomColor, topColor, along) * (side % 2 == 0 ? 1f : .88f));
                }
            }
            for (int row = 0; row < segments; row++)
            for (int side = 0; side < sides; side++)
            {
                int a = start + row * sides + side;
                int b = start + row * sides + (side + 1) % sides;
                int c = start + (row + 1) * sides + side;
                int d = start + (row + 1) * sides + (side + 1) % sides;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
    }
}
