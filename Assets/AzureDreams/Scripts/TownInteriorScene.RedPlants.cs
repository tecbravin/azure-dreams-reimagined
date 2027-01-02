using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        // Dedicated overlapping leaf and flower surfaces in the captured interior geometry.
        // Fortune House shares its page with walls, so only remove its two stacks of sloped leaves.
        private readonly List<(int surface, int[] original, int[] trimmed)> _indoorFaces = new();
        private readonly List<Object> _indoorAssets = new();
        private GameObject _indoorDetails;
        private Material _wallCabinetMaterial;
        private bool _indoorHd;
        private Geometry _indoorPlantData;

        private void RecordIndoorFace(Geometry data, int surface, int[] trimmed)
        {
            for (int i = 0; i < _indoorFaces.Count; i++)
            {
                if (_indoorFaces[i].surface != surface) continue;
                _indoorFaces[i] = (surface, _indoorFaces[i].original, trimmed);
                data.surfaces[surface].triangles = trimmed;
                return;
            }
            _indoorFaces.Add((surface, data.surfaces[surface].triangles, trimmed));
            data.surfaces[surface].triangles = trimmed;
        }

        private readonly List<Rect> _planterTiles = new();
        private int IndoorLeafSurface => interiorId switch
            {
                "Interior_10_hospital_2" => 37,
                "Interior_14_monster_shop" => 24,
                "Interior_17_fortune_house" => 4,
                "Interior_18_cherrl_house" => 37,
                // These seven scenes share Interior_19 geometry, including both pots.
                "Interior_19_generic_building" or "Interior_1a_generic_building" or
                "Interior_1b_generic_building" or "Interior_1c_generic_building" or
                "Interior_1d_generic_building" or "Interior_22_nico_house" or "Interior_23_generic_house" => 37,
                "Interior_20_bar" => 44,
                "Interior_21_rhodes_house" => 40,
                "Interior_01_koh_house_1" => 11,
                "Interior_02_koh_house_2" => 37,
                "Interior_03_koh_house_3" => 60,
                "Interior_07_library" => 29,
                "Interior_0c_alley" => 25,
                "Interior_0e_restaurant" => 21,
                "Interior_0f_hospital" => 26,
                "Interior_2a_arcade_2" => 30,
                _ => -1
            };

        // The lowest leaf quad sits 1/8 above the pot soil in the captured rooms.
        // Read it before mirroring or hiding cards for the HD garden.
        private void CachePlanterTiles(Geometry data)
        {
            int leaves = IndoorLeafSurface;
            if (leaves < 0 || leaves >= data.surfaces.Length || interiorId == "Interior_17_fortune_house") return;
            var cards = data.surfaces[leaves].triangles;
            for (int i = 0; cards != null && i + 5 < cards.Length; i += 6)
            {
                var bounds = new Bounds(data.vertices[cards[i]], Vector3.zero);
                for (int j = 1; j < 6; j++) bounds.Encapsulate(data.vertices[cards[i+j]]);
                var p = bounds.center;
                if (Mathf.Abs(p.y - .625f) < .002f)
                    _planterTiles.Add(new Rect(Mathf.Floor(p.x), Mathf.Floor(p.z), 1f, 1f));
            }
        }

        internal bool IsPlanterPiece(Rect piece)
        {
            foreach (var tile in _planterTiles)
                if (piece.xMin >= tile.xMin - .005f && piece.xMax <= tile.xMax + .005f &&
                    piece.yMin >= tile.yMin - .005f && piece.yMax <= tile.yMax + .005f) return true;
            return false;
        }

        internal IReadOnlyList<Rect> PlanterTiles => _planterTiles;

        private void PrepareIndoorPlants(Geometry data)
        {
            if (data?.surfaces == null) return;
            if (!AssetMode.IsReimagined) { _indoorPlantData = data; return; }
            PrepareWallCabinets(data);
            PrepareHedges(data);
            if (interiorId == "Interior_17_fortune_house") PrepareFortuneChandelier();
            int leaves = IndoorLeafSurface;
            if (leaves < 0 || leaves >= data.surfaces.Length) return;
            bool tall = interiorId == "Interior_17_fortune_house";
            bool flowers = !tall && interiorId != ClinicOneInteriorId && interiorId != KohHouseLevelOneId;
            float soil = tall ? 2.5f : .5f;
            var plants = new List<(Vector3, int, int)>();
            var cards = data.surfaces[leaves].triangles;
            var kept = new List<int>();
            for (int i=0; i+5<cards.Length; i+=6)
            {
                var bounds = new Bounds(data.vertices[cards[i]], Vector3.zero);
                var min = data.uv[cards[i]];
                for (int j=1; j<6; j++)
                {
                    bounds.Encapsulate(data.vertices[cards[i+j]]);
                    min = Vector2.Min(min, data.uv[cards[i+j]]);
                }
                var c = bounds.center;
                if (tall)
                {
                    bool lamp = c.y > 6.9f && c.y < 7.6f && (min*256f-new Vector2(64.5f,48.5f)).sqrMagnitude < 1f;
                    if (lamp) continue;
                    bool crown = Mathf.Abs(c.y-4f)<.01f && (min*256f-new Vector2(64.5f,95.5f)).sqrMagnitude < .01f;
                    bool tier = c.y > 2.6f && c.y < 3.9f && (min*256f-new Vector2(64.5f,64.5f)).sqrMagnitude < .01f;
                    if (!tier && !crown)
                    {
                        for (int j=0; j<6; j++) kept.Add(cards[i+j]);
                        continue;
                    }
                    if (c.y > 3f) continue;
                }
                else if (Mathf.Abs(c.y-.625f) > .002f) continue;
                plants.Add((new Vector3(c.x,soil,c.z),0,tall ? 4 : interiorId == ClinicOneInteriorId ? 5 : 3));
                // The smaller clinic only has leaf cards. Anchor one HD bloom above each crown.
                if (interiorId == ClinicOneInteriorId)
                    plants.Add((new Vector3(c.x,soil+.75f,c.z),TowerGameController.ClinicBloom,0));
            }
            if (plants.Count == 0) return;
            if (flowers)
            {
                var petals = data.surfaces[leaves-1].triangles;
                if (petals.Length != 12*plants.Count) return;
                for (int i=0; i<petals.Length; i+=6)
                {
                    var c = (data.vertices[petals[i+1]]+data.vertices[petals[i+2]])*.5f;
                    // Page 8 uses the pale flower rather than the red variety.
                    int kind = interiorId == "Interior_10_hospital_2" ? TowerGameController.ClinicBloom :
                        data.uv[petals[i]].y*256f is > 64f and < 80f ? 3 : 4;
                    plants.Add((c,kind,0));
                }
            }
            var shader = AssetMode.Load<Shader>("Shaders/TownNaturalSurface");
            if (!shader) return;
            var mat = new Material(shader);
            mat.SetFloat("_SurfaceKind",5);
            mat.SetFloat("_UseVertexColor",1);
            mat.SetFloat("_Cull",0);
            mat.SetColor("_Tint",Color.white);
            var garden = TowerGameController.GardenMesh(plants,soil,Matrix4x4.identity);
            AddIndoorDetail("Potted plants",garden,mat);
            RecordIndoorFace(data,leaves,kept.ToArray());
            if (flowers) RecordIndoorFace(data,leaves-1,System.Array.Empty<int>());
            if (interiorId == "Interior_10_hospital_2") PrepareClinicChair(data);
            if (interiorId == "Interior_0e_restaurant") PrepareRestaurantCarving(data);
        }

        // Restaurant surface 15 also contains the counter. Project each dining
        // table as one panel, including the small triangles at the corners.
        private void PrepareRestaurantCarving(Geometry data)
        {
            var wood = AssetMode.Load<Texture2D>("Town/Home/ClinicChairWood");
            var shader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!wood || !shader || !shader.isSupported) return;
            var src = data.surfaces[15].triangles;
            var kept = new List<int>();
            var points = new List<Vector3>();
            var coords = new List<Vector2>();
            var indices = new List<int>();
            for (int i = 0; i < src.Length; i += 3)
            {
                var center = (data.vertices[src[i]] + data.vertices[src[i+1]] + data.vertices[src[i+2]]) / 3f;
                float left = center.x < 18 ? 11 : 19;
                bool top = Mathf.Abs(center.y-.75f) < .001f && center.z >= 13 && center.z <= 15 &&
                           center.x >= left && center.x <= left + 5;
                for (int j = i; j < i+3; j++)
                {
                    if (!top) { kept.Add(src[j]); continue; }
                    var p = data.vertices[src[j]];
                    indices.Add(points.Count);
                    points.Add(p);
                    coords.Add(new Vector2((p.x-left)/5f,(p.z-13)/2f));
                }
            }
            if (points.Count == 0) return;
            var tables = new Mesh();
            tables.SetVertices(points);
            tables.SetUVs(0,coords);
            tables.SetTriangles(indices,0);
            tables.RecalculateNormals();
            var material = new Material(shader);
            material.SetTexture("_MainTex",wood);
            material.SetFloat("_ChairWood",2.5f);
            AddIndoorDetail("Carved dining tables",tables,material);
            RecordIndoorFace(data,15,kept.ToArray());
        }

        private void PrepareClinicChair(Geometry data)
        {
            var wood = AssetMode.Load<Texture2D>("Town/Home/ClinicChairWood");
            var shader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!wood || !shader) return;
            var points = new List<Vector3>();
            var coords = new List<Vector2>();
            var indices = new List<int>();
            // Chair at (19,11). Surface 28 is floor. The rest of 26 is the desk's feet.
            foreach (int s in new[]{26,27,29,30})
            {
                var src = data.surfaces[s].triangles;
                int count = s == 26 ? 18 : src.Length;
                var rest = new int[src.Length-count];
                System.Array.Copy(src,count,rest,0,rest.Length);
                RecordIndoorFace(data,s,rest);
            }
            // Keep the carved panel on an open oak frame, seat at the captured height.
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i=points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                coords.Add(Vector2.zero); coords.Add(Vector2.right); coords.Add(Vector2.one); coords.Add(Vector2.up);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            void Rail(float x,float y,float z,float w,float h,float depth)
            {
                var a=new Vector3(19+x,y,11+z);
                var b=a+Vector3.right*w; var c=b+Vector3.forward*depth; var d=a+Vector3.forward*depth;
                var u=Vector3.up*h;
                Panel(a,b,c,d); Panel(a+u,d+u,c+u,b+u);
                Panel(a,a+u,b+u,b); Panel(b,b+u,c+u,c);
                Panel(c,c+u,d+u,d); Panel(d,d+u,a+u,a);
            }
            Rail(0,.395f,.19f,1,.105f,.81f);
            Rail(.09f,.82f,.06f,.82f,.36f,.1f);
            Rail(0,1.16f,0,1,.09f,.22f);
            for (int side=0;side<2;side++)
            {
                float x=.035f+.81f*side;
                Rail(x,0,.035f,.12f,1.17f,.16f);
                Rail(x,0,.815f,.12f,.395f,.13f);
                Rail(x+.025f,.15f,.18f,.07f,.065f,.65f);
            }
            var chair = new Mesh();
            chair.SetVertices(points);
            chair.SetUVs(0,coords);
            chair.SetTriangles(indices,0);
            chair.RecalculateNormals();
            var material = new Material(shader);
            material.SetTexture("_MainTex",wood);
            material.SetFloat("_ChairWood",-4f/3f);
            AddIndoorDetail("Clinic oak chair",chair,material);
        }

        private void AddIndoorDetail(string label, Mesh mesh, Material material)
        {
            if (!_indoorDetails)
            {
                _indoorDetails = new GameObject("HD interior details") { hideFlags = GeneratedGeometryFlags };
                _indoorDetails.transform.SetParent(transform,false);
                _indoorDetails.SetActive(false);
            }
            mesh.name = label;
            mesh.hideFlags = material.hideFlags = GeneratedGeometryFlags;
            _indoorAssets.Add(mesh);
            _indoorAssets.Add(material);
            var child = new GameObject(label) { hideFlags = GeneratedGeometryFlags, layer = gameObject.layer };
            child.transform.SetParent(_indoorDetails.transform,false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void RefreshIndoorDetails()
        {
            if (!_indoorDetails && AssetMode.IsReimagined && _indoorPlantData != null)
            {
                PrepareIndoorPlants(_indoorPlantData);
                _indoorPlantData = null;
            }
            if (!_indoorDetails || _indoorHd == AssetMode.IsReimagined) return;
            _indoorHd = AssetMode.IsReimagined;
            foreach (var part in _indoorFaces)
                _mesh.SetTriangles(_indoorHd ? part.trimmed : part.original,part.surface,false);
            _indoorDetails.SetActive(_indoorHd);
            if (_lastHiddenGroups != null) HideCapturedVertices(_lastHiddenGroups);
        }

        private void ClearIndoorDetails()
        {
            if (_indoorDetails)
            {
                _indoorDetails.SetActive(false);
                _indoorAssets.Add(_indoorDetails);
            }
            foreach (var item in _indoorAssets)
                if (item) { if (Application.isPlaying) Destroy(item); else DestroyImmediate(item); }
            _indoorDetails = null;
            _wallCabinetMaterial = null;
            _indoorAssets.Clear();
            _indoorFaces.Clear();
            _indoorPlantData = null;
            _indoorHd = false;
        }

        private readonly struct LatheRing
        {
            public readonly float t, r, uvX, uvY;
            public readonly Color color;
            public LatheRing(float t, float r, Color color, float uvX = .2f, float uvY = 0f)
            { this.t = t; this.r = r; this.color = color; this.uvX = uvX; this.uvY = uvY; }
        }

        private static void AppendLatheSolid(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs,
            List<Color> colors, List<int> tris, Vector3 origin, Vector3 axis, LatheRing[] rings, int sides = 18)
        {
            axis = axis.normalized;
            Vector3 refUp = Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.forward;
            Vector3 uAxis = Vector3.Cross(refUp, axis).normalized;
            Vector3 vAxis = Vector3.Cross(axis, uAxis).normalized;
            int baseVert = verts.Count;
            int ringCount = rings.Length;
            int stride = sides + 1;

            var slopeRadial = new float[ringCount];
            var slopeAxial = new float[ringCount];
            for (int r = 0; r < ringCount; r++)
            {
                int r0 = Mathf.Max(0, r - 1), r1 = Mathf.Min(ringCount - 1, r + 1);
                float dt = rings[r1].t - rings[r0].t;
                float dr = rings[r1].r - rings[r0].r;
                float len = Mathf.Sqrt(dt * dt + dr * dr);
                if (len < 1e-5f) { slopeRadial[r] = 1f; slopeAxial[r] = 0f; }
                else { slopeRadial[r] = dt / len; slopeAxial[r] = -dr / len; }
            }

            for (int r = 0; r < ringCount; r++)
            {
                var ring = rings[r];
                for (int s = 0; s <= sides; s++)
                {
                    float ang = (s == sides ? 0 : s) * (Mathf.PI * 2f / sides);
                    float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    Vector3 rad = uAxis * ca + vAxis * sa;
                    verts.Add(origin + axis * ring.t + rad * ring.r);
                    Vector3 nrm = (rad * slopeRadial[r] + axis * slopeAxial[r]);
                    normals.Add(nrm.sqrMagnitude > 1e-6f ? nrm.normalized : rad);
                    uvs.Add(new Vector2(ring.uvX, ring.uvY));
                    colors.Add(ring.color);
                }
            }

            for (int r = 0; r + 1 < ringCount; r++)
            {
                int row0 = baseVert + r * stride;
                int row1 = row0 + stride;
                for (int s = 0; s < sides; s++)
                {
                    int a = row0 + s, b = row0 + s + 1, c = row1 + s, d = row1 + s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
        }

        private void PrepareFortuneChandelier()
        {
            var shader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!shader || !shader.isSupported) return;

            Color darkBronze = new(.27f, .21f, .14f, .78f);
            Color antiqueBrass = new(.58f, .48f, .31f, .96f);
            Color brightBrass = new(.76f, .64f, .41f, 1.00f);
            Color verdigris = new(.22f, .47f, .38f, .94f);
            Color verdigrisEdge = new(.16f, .35f, .28f, .82f);
            Color bulbGlass = new(1.00f, .96f, .84f, 1.00f);

            var verts = new List<Vector3>(1600);
            var normals = new List<Vector3>(1600);
            var uvs = new List<Vector2>(1600);
            var colors = new List<Color>(1600);
            var tris = new List<int>(9600);

            // Turned central hub (y = 6.85..7.51), suspension stem (y = 7.51..7.90) & ceiling rosette (y = 7.90..8.00).
            var hubRings = new[]
            {
                new LatheRing(6.85f, .000f, brightBrass, .2f, .15f),
                new LatheRing(6.89f, .052f, brightBrass, .2f, .15f),
                new LatheRing(6.93f, .068f, antiqueBrass, .2f, .15f),
                new LatheRing(6.98f, .038f, darkBronze, .2f, .12f),
                new LatheRing(7.04f, .148f, antiqueBrass, .2f, .18f),
                new LatheRing(7.10f, .178f, brightBrass, .2f, .22f),
                new LatheRing(7.13f, .164f, verdigrisEdge, .2f, .24f),
                new LatheRing(7.17f, .172f, verdigris, .2f, .26f),
                new LatheRing(7.33f, .172f, verdigris, .2f, .26f),
                new LatheRing(7.37f, .164f, verdigrisEdge, .2f, .24f),
                new LatheRing(7.40f, .178f, brightBrass, .2f, .22f),
                new LatheRing(7.46f, .142f, antiqueBrass, .2f, .16f),
                new LatheRing(7.51f, .060f, darkBronze, .2f, .08f),
                new LatheRing(7.54f, .046f, antiqueBrass, .2f, .06f),
                new LatheRing(7.67f, .046f, antiqueBrass, .2f, .05f),
                new LatheRing(7.70f, .078f, brightBrass, .2f, .06f),
                new LatheRing(7.73f, .046f, antiqueBrass, .2f, .05f),
                new LatheRing(7.88f, .046f, antiqueBrass, .2f, .04f),
                new LatheRing(7.91f, .095f, darkBronze, .2f, .04f),
                new LatheRing(7.96f, .195f, antiqueBrass, .2f, .04f),
                new LatheRing(8.00f, .245f, brightBrass, .2f, .04f),
            };
            AppendLatheSolid(verts, normals, uvs, colors, tris, new Vector3(16f, 0f, 14f), Vector3.up, hubRings, 20);

            Vector3 hubCenter = new(16f, 7.25f, 14f);
            Vector3[] tips =
            {
                new(15f, 7.25f, 13f),
                new(17f, 7.25f, 13f),
                new(15f, 7.25f, 14.75f),
                new(17f, 7.25f, 14.75f)
            };

            foreach (Vector3 tip in tips)
            {
                Vector3 delta = tip - hubCenter;
                float totalLen = delta.magnitude;
                Vector3 dir = delta / totalLen;
                float bulbAxial = .235f, bulbRad = .225f;
                float bulbCenterT = totalLen - bulbAxial;
                float socketStart = .10f;
                float socketEnd = bulbCenterT - .115f;
                float span = socketEnd - socketStart;

                var arm = new List<LatheRing>(24)
                {
                    new(socketStart + span * .00f, .118f, darkBronze, .2f, .08f),
                    new(socketStart + span * .10f, .148f, brightBrass, .2f, .12f),
                    new(socketStart + span * .16f, .122f, darkBronze, .2f, .16f),
                    new(socketStart + span * .32f, .168f, antiqueBrass, .2f, .28f),
                    new(socketStart + span * .48f, .170f, antiqueBrass, .2f, .40f),
                    new(socketStart + span * .54f, .184f, brightBrass, .2f, .48f),
                    new(socketStart + span * .58f, .165f, verdigrisEdge, .2f, .54f),
                    new(socketStart + span * .62f, .170f, verdigris, .2f, .60f),
                    new(socketStart + span * .74f, .170f, verdigris, .2f, .68f),
                    new(socketStart + span * .78f, .165f, verdigrisEdge, .2f, .74f),
                    new(socketStart + span * .82f, .184f, brightBrass, .2f, .80f),
                    new(socketStart + span * .88f, .130f, darkBronze, .2f, .88f),
                    new(socketStart + span * .96f, .188f, antiqueBrass, .2f, .96f),
                    new(socketStart + span * 1.00f, .198f, brightBrass, .2f, 1.00f),
                };
                AppendLatheSolid(verts, normals, uvs, colors, tris, hubCenter, dir, arm.ToArray(), 18);

                var bulb = new List<LatheRing>(11);
                const int bulbSteps = 10;
                float phi0 = -.24f * Mathf.PI, phi1 = .5f * Mathf.PI;
                for (int b = 0; b <= bulbSteps; b++)
                {
                    float frac = b / (float)bulbSteps;
                    float phi = Mathf.Lerp(phi0, phi1, frac);
                    float bt = bulbCenterT + Mathf.Sin(phi) * bulbAxial;
                    float br = b == bulbSteps ? 0f : Mathf.Cos(phi) * bulbRad;
                    bulb.Add(new LatheRing(bt, br, bulbGlass, .75f, frac));
                }
                AppendLatheSolid(verts, normals, uvs, colors, tris, hubCenter, dir, bulb.ToArray(), 18);
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var mat = new Material(shader);
            mat.SetFloat("_LampMode", 1f);
            AddIndoorDetail("Fortune 3D chandelier", mesh, mat);
        }

        private readonly struct CabinetBox
        {
            public readonly Rect xz;
            public readonly char facing;
            public CabinetBox(float x, float z, float w, float d, char facing)
            { xz = new Rect(x, z, w, d); this.facing = facing; }
        }

        private bool TryGetWallCabinetLayout(out int[] surfaces, out CabinetBox[] boxes)
        {
            switch (interiorId)
            {
                case KohHouseLevelOneId:
                    // Coordinates after KohHouseLevelOneMirrorAxisX (16f) mirror in OnEnable.
                    surfaces = new[] { 17, 18, 20 };
                    boxes = new[] { new CabinetBox(10f, 10f, .5f, 2f, '+') };
                    return true;
                case "Interior_02_koh_house_2":
                    surfaces = new[] { 13, 14 };
                    boxes = new[]
                    {
                        new CabinetBox(12f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(28f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 15f, .5f, 2f, '+'),
                        new CabinetBox(23f, 11f, .5f, 2f, '+'),
                        new CabinetBox(21.5f, 12f, .5f, 2f, '-'),
                        new CabinetBox(35.5f, 12f, .5f, 2f, '-')
                    };
                    return true;
                case "Interior_03_koh_house_3":
                    surfaces = new[] { 23, 24 };
                    boxes = new[]
                    {
                        new CabinetBox(26f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(21.5f, 10f, .5f, 2f, '-'),
                        new CabinetBox(35.5f, 10f, .5f, 2f, '-'),
                        new CabinetBox(69.5f, 10f, .5f, 2f, '-')
                    };
                    return true;
                case "Interior_0b_theater":
                    surfaces = new[] { 29, 30 };
                    boxes = new[]
                    {
                        new CabinetBox(15f, 15f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 21f, .5f, 2f, '+')
                    };
                    return true;
                case "Interior_0e_restaurant":
                    surfaces = new[] { 15 };
                    boxes = new[]
                    {
                        new CabinetBox(13f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(19f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(29f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 10f, .5f, 2f, '+')
                    };
                    return true;
                case ClinicOneInteriorId:
                    surfaces = new[] { 16, 17 };
                    boxes = new[] { new CabinetBox(14f, 9f, 2f, .5f, 'Z') };
                    return true;
                case "Interior_10_hospital_2":
                    surfaces = new[] { 15 };
                    boxes = new[]
                    {
                        new CabinetBox(11f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(26f, 9f, 2f, .5f, 'Z')
                    };
                    return true;
                case "Interior_13_carpenter":
                    surfaces = new[] { 16, 17 };
                    boxes = new[]
                    {
                        new CabinetBox(16f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 10f, .5f, 2f, '+')
                    };
                    return true;
                case "Interior_14_monster_shop":
                    surfaces = new[] { 10 };
                    boxes = new[]
                    {
                        new CabinetBox(11f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 15f, .5f, 2f, '+')
                    };
                    return true;
                case "Interior_16_general_store":
                    surfaces = new[] { 9 };
                    boxes = new[]
                    {
                        new CabinetBox(10f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 10f, .5f, 2f, '+')
                    };
                    return true;
                case "Interior_18_cherrl_house" or "Interior_19_generic_building" or
                     "Interior_1a_generic_building" or "Interior_1b_generic_building" or
                     "Interior_1c_generic_building" or "Interior_1d_generic_building" or
                     "Interior_22_nico_house" or "Interior_23_generic_house" or "Interior_2c_silver_house":
                    surfaces = new[] { 18, 19 };
                    boxes = new[]
                    {
                        new CabinetBox(14f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 11f, .5f, 2f, '+')
                    };
                    return true;
                case "Interior_20_bar":
                    surfaces = new[] { 12 };
                    boxes = new[]
                    {
                        new CabinetBox(12f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 11f, .5f, 2f, '+'),
                        new CabinetBox(25.5f, 11f, .5f, 2f, '-')
                    };
                    return true;
                case "Interior_21_rhodes_house":
                    surfaces = new[] { 15 };
                    boxes = new[]
                    {
                        new CabinetBox(12f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(19f, 9f, 2f, .5f, 'Z'),
                        new CabinetBox(9f, 10f, .5f, 2f, '+'),
                        new CabinetBox(25.5f, 12f, .5f, 2f, '-')
                    };
                    return true;
                default:
                    surfaces = null;
                    boxes = null;
                    return false;
            }
        }

        private void PrepareWallCabinets(Geometry data)
        {
            if (!TryGetWallCabinetLayout(out var surfaces, out var boxes)) return;
            var shader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!shader || !shader.isSupported) return;
            var wood = AssetMode.LoadForOwner<Texture2D>(KohFurnitureWoodPath, this);
            if (!wood) wood = AssetMode.Load<Texture2D>("Town/Home/ClinicChairWood");
            if (!wood) return;

            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var coords = new List<Vector2>();
            var indices = new List<int>();

            foreach (int s in surfaces)
            {
                if (s < 0 || s >= data.surfaces.Length || data.surfaces[s].triangles == null) continue;
                var src = data.surfaces[s].triangles;
                var kept = new List<int>(src.Length);
                bool trimmedAny = false;

                for (int i = 0; i + 2 < src.Length; i += 3)
                {
                    Vector3 a = data.vertices[src[i]];
                    Vector3 b = data.vertices[src[i + 1]];
                    Vector3 c = data.vertices[src[i + 2]];

                    int matchIdx = -1;
                    int faceKind = 0; // 1 = front, 2 = top/bottom, 3 = side
                    Vector3 faceNormal = Vector3.up;

                    if (a.y >= 1.98f && a.y <= 3.02f && b.y >= 1.98f && b.y <= 3.02f && c.y >= 1.98f && c.y <= 3.02f)
                    {
                        Vector3 rawN = Vector3.Cross(b - a, c - a);
                        if (rawN.sqrMagnitude > 1e-8f)
                        {
                            Vector3 n = rawN.normalized;
                            Vector3 center = (a + b + c) / 3f;
                            for (int bi = 0; bi < boxes.Length; bi++)
                            {
                                var box = boxes[bi];
                                Rect r = box.xz;
                                if (a.x < r.xMin - .03f || a.x > r.xMax + .03f || a.z < r.yMin - .03f || a.z > r.yMax + .03f ||
                                    b.x < r.xMin - .03f || b.x > r.xMax + .03f || b.z < r.yMin - .03f || b.z > r.yMax + .03f ||
                                    c.x < r.xMin - .03f || c.x > r.xMax + .03f || c.z < r.yMin - .03f || c.z > r.yMax + .03f)
                                    continue;

                                if (Mathf.Abs(n.y) > .7f)
                                {
                                    faceKind = 2;
                                    faceNormal = center.y > 2.5f ? Vector3.up : Vector3.down;
                                }
                                else if (box.facing == 'Z')
                                {
                                    if (Mathf.Abs(n.z) > .7f && Mathf.Abs(center.z - r.yMax) < .04f)
                                    { faceKind = 1; faceNormal = Vector3.forward; }
                                    else if (Mathf.Abs(n.x) > .7f && (Mathf.Abs(center.x - r.xMin) < .04f || Mathf.Abs(center.x - r.xMax) < .04f))
                                    { faceKind = 3; faceNormal = center.x < r.center.x ? Vector3.left : Vector3.right; }
                                }
                                else if (box.facing == '+')
                                {
                                    if (Mathf.Abs(n.x) > .7f && Mathf.Abs(center.x - r.xMax) < .04f)
                                    { faceKind = 1; faceNormal = Vector3.right; }
                                    else if (Mathf.Abs(n.z) > .7f && (Mathf.Abs(center.z - r.yMin) < .04f || Mathf.Abs(center.z - r.yMax) < .04f))
                                    { faceKind = 3; faceNormal = center.z < r.center.y ? Vector3.back : Vector3.forward; }
                                }
                                else
                                {
                                    if (Mathf.Abs(n.x) > .7f && Mathf.Abs(center.x - r.xMin) < .04f)
                                    { faceKind = 1; faceNormal = Vector3.left; }
                                    else if (Mathf.Abs(n.z) > .7f && (Mathf.Abs(center.z - r.yMin) < .04f || Mathf.Abs(center.z - r.yMax) < .04f))
                                    { faceKind = 3; faceNormal = center.z < r.center.y ? Vector3.back : Vector3.forward; }
                                }

                                if (faceKind != 0) { matchIdx = bi; break; }
                            }
                        }
                    }

                    if (matchIdx < 0)
                    {
                        kept.Add(src[i]); kept.Add(src[i + 1]); kept.Add(src[i + 2]);
                        continue;
                    }

                    trimmedAny = true;
                    var matched = boxes[matchIdx];
                    Rect mr = matched.xz;
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 p = data.vertices[src[i + j]];
                        float along2, depth01;
                        if (matched.facing == 'Z')
                        {
                            along2 = Mathf.Clamp(p.x - mr.xMin, 0f, 2f);
                            depth01 = Mathf.Clamp01((p.z - mr.yMin) / mr.height);
                        }
                        else if (matched.facing == '+')
                        {
                            along2 = Mathf.Clamp(mr.yMax - p.z, 0f, 2f);
                            depth01 = Mathf.Clamp01((p.x - mr.xMin) / mr.width);
                        }
                        else
                        {
                            along2 = Mathf.Clamp(p.z - mr.yMin, 0f, 2f);
                            depth01 = Mathf.Clamp01((mr.xMax - p.x) / mr.width);
                        }
                        float h01 = Mathf.Clamp01(p.y - 2f);
                        Vector2 uv = faceKind switch
                        {
                            1 => new Vector2(along2, h01),
                            2 => new Vector2(along2 * .5f, 2f + depth01),
                            _ => new Vector2(depth01, 4f + h01)
                        };
                        indices.Add(points.Count);
                        points.Add(p);
                        normals.Add(faceNormal);
                        coords.Add(uv);
                    }
                }

                if (trimmedAny) RecordIndoorFace(data, s, kept.ToArray());
            }

            if (points.Count == 0) return;
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, coords);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();

            var material = new Material(shader);
            material.SetTexture("_MainTex", wood);
            material.SetFloat("_CabinetWood", 1f);
            _wallCabinetMaterial = material;
            AddIndoorDetail("HD wall cabinets", mesh, material);
        }

        private Texture2D _redPlantAtlas;

        private void ApplyRedPlantSurface(Material material, string sheet)
        {
            if (material.HasProperty("_PlantKind")) material.SetFloat("_PlantKind", 0f);
            if (!AssetMode.IsReimagined) return;
            int kind; Vector4 rect;
            // Verified captured UV islands: red flowers and their three foliage cards,
            // plus the recessed planter cap. Other regions of these atlases stay intact.
            switch (sheet)
            {
                case "page_22_clut_29131": kind = 1; rect = new Vector4(.5f,128.5f,31f,31f); break;
                case "page_22_clut_29132": kind = 2; rect = new Vector4(32.5f,240.5f,15f,15f); break;
                case "page_22_clut_29005": kind = 3; rect = new Vector4(64.5f,224.5f,31f,31f); break;
                case "page_149_clut_28736" when interiorId == "Interior_17_fortune_house":
                    kind = 4; rect = new Vector4(64.5f,48.5f,31f,79f); break;
                case "page_150_clut_28992" when interiorId == "Interior_17_fortune_house":
                    kind = 4; rect = new Vector4(64.5f,209f,31f,46.5f); break;
                default: return;
            }
            if (!_redPlantAtlas) _redPlantAtlas = AssetMode.Load<Texture2D>("Town/Plants/RedFlowerAtlas");
            if (!_redPlantAtlas && kind < 3) return;
            if (!_interiorObjectHdShader) _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!_interiorObjectHdShader) return;
            material.shader = _interiorObjectHdShader;
            material.SetTexture("_PlantAtlas", _redPlantAtlas);
            material.SetFloat("_PlantKind", kind);
            material.SetVector("_PlantRect", rect);
        }
    }
}
