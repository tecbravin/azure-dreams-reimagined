using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Redesigned only: rounded walls and real steps in the town and its lots (see SoftEdges).</summary>
    public sealed partial class TowerGameController
    {
        private const float SoftTownRadius = .06f;
        internal const float StepRise = .125f; // the characters walk on the original ramp: at most half a step from a tread

        // Stone ramps up to the terraces, where the original puts their lots (Validation/Art70/ramps.py).
        private static readonly (Vector3 low, Vector3 high, float rise)[] s_lotStairs =
        {
            (new(62.98f, -.02f, 63.98f), new(65.02f, 1.02f, 65.02f), StepRise), // fountain terrace
            (new(62.98f, -.02f, 78.98f), new(65.02f, 1.02f, 80.02f), StepRise),
            (new(55.98f, -.02f, 70.98f), new(57.02f, 1.02f, 73.02f), StepRise),
            (new(70.98f, -.02f, 70.98f), new(72.02f, 1.02f, 73.02f), StepRise),
            (new(72.98f, -.02f, 31.98f), new(75.02f, 1.02f, 33.02f), StepRise), // temple yard
            (new(72.98f, -.02f, 38.98f), new(75.02f, 1.02f, 40.02f), StepRise)
        };

        // The same town gives the same result: kept between visits, it is by far the slowest part of this.
        private readonly Dictionary<ulong, (RoundedMesh added, List<(int surface, int[] triangles)> surfaces)> _softTown = new();
        private readonly List<ulong> _softUsed = new();

        // Art67/surfaces.txt 1687: each half-tile plank has two coincident faces.
        // Keep the captured rails, the wood UV repair and the original collision grid.
        private static void BuildSlats(SoftEdges soft, int sub, int[] indices, List<Vector3> world, List<Vector2> uv, float winding)
        {
            if (indices == null || indices.Length == 0 || indices.Length % 12 != 0) return;
            for (int i = 0; i < indices.Length; i += 12)
            {
                var bounds = new Bounds(world[indices[i]], Vector3.zero);
                for (int j = 1; j < 12; j++) bounds.Encapsulate(world[indices[i+j]]);
                var c = bounds.center;
                if (!(c.x >= 79 && c.x <= 89 && c.z >= 63 && c.z <= 70 ||
                      c.x >= 93 && c.x <= 103 && c.z >= 81 && c.z <= 82) ||
                    Mathf.Abs(bounds.size.y - 1.25f) > .01f ||
                    Mathf.Abs(bounds.size.x + bounds.size.z - .5f) > .01f) return;
            }
            var add = soft.Added;
            var triangles = new List<int>();
            for (int i = 0; i < indices.Length; i += 12)
            {
                int source = indices[i];
                var span = new Bounds(world[source], Vector3.zero);
                for (int j = 1; j < 12; j++) span.Encapsulate(world[indices[i+j]]);
                var across = span.size.x > span.size.z ? Vector3.right : Vector3.forward;
                var depth = Vector3.Cross(across, Vector3.up);
                var origin = span.center;
                Vector2 lo = uv[source], hi = uv[source];
                for (int j=1;j<6;j++)
                {
                    lo = Vector2.Min(lo, uv[indices[i+j]]);
                    hi = Vector2.Max(hi, uv[indices[i+j]]);
                }
                // Chamfered edges catch the light even at grazing angles.
                for (int side=-1; side<=1; side+=2)
                {
                    var center = origin + across*(side*.132f);
                    int top = world.Count + add.Points.Count;
                    for (int k=0;k<8;k++)
                    {
                        Vector3 Edge(int j) => center + across*(j is 0 or 3 ? .087f : j is 1 or 2 ? .108f :
                            j is 4 or 7 ? -.087f : -.108f) + depth*(j is 0 or 7 ? -.072f : j is 1 or 6 ? -.051f : j is 2 or 5 ? .051f : .072f);
                        var p = Edge(k);
                        var q = Edge((k+1)%8);
                        var n = Vector3.Cross(Vector3.up,q-p).normalized;
                        int start = world.Count+add.Points.Count;
                        for (int v=0;v<4;v++)
                        {
                            add.Points.Add(((v&1)==0?p:q)+Vector3.up*(v<2?-.625f:.62f));
                            add.From.Add(source);
                            add.Normals.Add(n);
                            add.Uv.Add(new Vector2((v&1)==0?lo.x:hi.x,v<2?lo.y:hi.y));
                        }
                        triangles.Add(start); triangles.Add(start+(winding>0?2:1)); triangles.Add(start+(winding>0?1:2));
                        triangles.Add(start+3); triangles.Add(start+(winding>0?1:2)); triangles.Add(start+(winding>0?2:1));
                    }
                    for (int k=1;k<7;k++)
                    {
                        triangles.Add(top+2);
                        triangles.Add(top+2+4*(winding>0?k+1:k));
                        triangles.Add(top+2+4*(winding>0?k:k+1));
                    }
                }
            }
            soft.Surfaces.Add((sub,triangles.ToArray()));
        }

        private void SoftenTown(GameObject town)
        {
            // A phone draws the whole town with a small graphics chip: there only the rooms have round edges.
            if (!town || !AssetMode.IsReimagined || MobileProfile.Active) { _softTown.Clear(); return; }
            _softUsed.Clear();
            town.TryGetComponent<TownBridgeUv>(out var bridges);
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh && filter.sharedMesh.subMeshCount >= 16) SoftenTownMesh(filter, bridges, Vector3.zero, RoundedPart.Town, null);
            if (_retailTownObjectRoot)
                foreach (Transform lot in _retailTownObjectRoot)
                    if (lot.TryGetComponent<MeshFilter>(out var filter)) SoftenTownMesh(filter, null, lot.localPosition, RoundedPart.Lots, s_lotStairs);
            List<ulong> gone = null;
            foreach (ulong key in _softTown.Keys) if (!_softUsed.Contains(key)) (gone ??= new List<ulong>()).Add(key);
            if (gone != null) foreach (ulong key in gone) _softTown.Remove(key);
        }

        private void SoftenTownMesh(MeshFilter filter, TownBridgeUv bridges, Vector3 moved, RoundedPart[] round, (Vector3, Vector3, float)[] stairs)
        {
            var mesh = filter.sharedMesh;
            if (!mesh || !mesh.isReadable || !filter.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            var toWorld = Matrix4x4.Translate(-moved) * filter.transform.localToWorldMatrix;
            var points = TownMeshScratch.Vertices(mesh);
            var normals = TownMeshScratch.Normals(mesh);
            var uv = TownMeshScratch.Uv(mesh);
            if (points.Count == 0 || normals.Count != points.Count || uv.Count != points.Count) return;

            ulong key = MeshKey(MeshKey(MeshKeyStart, 73), points.Count);
            foreach (var p in points) key = MeshKey(key, p.GetHashCode());
            var surfaces = new int[mesh.subMeshCount][];
            for (int sub = 0; sub < surfaces.Length && sub < materials.Length; sub++)
            {
                if (!materials[sub] || materials[sub].shader.name == "AzureDreams/TownWater") continue;
                surfaces[sub] = TownMeshScratch.Triangles(mesh, sub).ToArray();
                key = MeshKey(key, sub);
                foreach (int index in surfaces[sub]) key = MeshKey(key, index);
            }
            _softUsed.Add(key);
            if (!_softTown.TryGetValue(key, out var result))
            {
                var world = new List<Vector3>(points.Count);
                foreach (var p in points) world.Add(toWorld.MultiplyPoint3x4(p));
                // Which side the winding looks to (the floors are only seen from above), and the mesh's own normals.
                int up = 0, same = 0;
                foreach (var triangles in surfaces)
                    for (int t = 0; triangles != null && t + 2 < triangles.Length; t += 3)
                    {
                        Vector3 a = world[triangles[t]], face = Vector3.Cross(world[triangles[t + 1]] - a, world[triangles[t + 2]] - a).normalized;
                        up += face.y > .95f ? 1 : face.y < -.95f ? -1 : 0;
                        same += Vector3.Dot(toWorld.MultiplyVector(normals[triangles[t]]), face) > 0f ? 1 : -1;
                    }
                var soft = new SoftEdges(world, uv, points.Count, up >= 0 ? 1f : -1f, SoftTownRadius);
                soft.Run(surfaces, stairs, round);
                for (int s=0; s<surfaces.Length && s<materials.Length; s++)
                    if (materials[s] && materials[s].name.StartsWith("page_8_clut_29771", System.StringComparison.Ordinal))
                        BuildSlats(soft, s, surfaces[s], world, uv, up >= 0 ? 1f : -1f);
                if (same < 0) for (int i = 0; i < soft.Added.Normals.Count; i++) soft.Added.Normals[i] = -soft.Added.Normals[i];
                _softTown.Add(key, result = (soft.Added, soft.Surfaces));
            }
            if (result.surfaces.Count == 0) return;
            bool bridged = bridges && bridges.Owns(mesh);
            if (!bridged && !IsTownMeshCopy(mesh))
            {
                filter.sharedMesh = mesh = Instantiate(mesh);
                _constructionGeometry.Add(mesh);
            }
            AppendRounded(mesh, result.added, toWorld.inverse, points, normals, uv);
            foreach (var (surface, triangles) in result.surfaces)
            {
                mesh.SetTriangles(triangles, surface, false);
                if (bridged) bridges.Soften(mesh, surface, triangles);
            }
            mesh.RecalculateBounds();
        }
    }

    public sealed partial class TownInteriorScene
    {
        private const float SoftRoomRadius = .045f;
        private Mesh _softMesh;
        internal Mesh CapturedMesh => _mesh;
        private bool _softHeld;
        /// <summary>Changes when furniture comes or goes (the shadows of the lamps, TowerGameController.RoomLight.cs).</summary>
        internal int ShapeVersion { get; private set; }

        private (Vector3 low, Vector3 high, float rise)[] RoomStairs() => interiorId switch
        {
            "Interior_06_casino_2" => new[] { (new Vector3(14.98f, -.02f, 8.98f), new Vector3(18.02f, 3.02f, 10.02f), TowerGameController.StepRise) },
            "Interior_0b_theater" => new[] { (new Vector3(17.98f, -.02f, 15.98f), new Vector3(19.02f, 1.02f, 18.02f), TowerGameController.StepRise),
                // Four audience aisles, measured on Art67 surfaces 55 and 61.
                (new Vector3(18.98f, -.02f, 21.98f), new Vector3(31.02f, 2.02f, 26.02f), TowerGameController.StepRise) },
            _ => null
        };

        /// <summary>
        /// What the Redesigned room shows: a copy of the room's mesh with its edges rounded, made again whenever the room
        /// changes (furniture hidden by a purchase, new art). The room's own mesh stays as the capture has it.
        /// </summary>
        private void SoftenRoom()
        {
            if (_softHeld || !_mesh || !TryGetComponent<MeshFilter>(out var filter)) return;
            ShapeVersion++;
            if (!AssetMode.IsReimagined)
            {
                if (_softMesh) { filter.sharedMesh = _mesh; ReleaseSoftRoom(); }
                return;
            }
            var points = TownMeshScratch.Vertices(_mesh);
            var normals = TownMeshScratch.Normals(_mesh);
            var uv = TownMeshScratch.Uv(_mesh);
            if (points.Count == 0 || normals.Count != points.Count || uv.Count != points.Count) return;
            // Art67 course banks. Bend shared seams together and preserve both flat crowns.
            // Mobile skips edge extraction, retaining the existing index buffers.
            if (interiorId == "Interior_37_racetrack_course")
            {
                for (int i=0; i<points.Count; i++)
                {
                    var p = points[i];
                    if (p.x < 23.99f || p.x > 54.01f || p.z < 20.99f || p.z > 33.01f || p.y < 0f || p.y > 2.51f) continue;
                    float crest = Mathf.Abs(p.y-.75f)<.01f || Mathf.Abs(p.y-1.375f)<.01f || Mathf.Abs(p.y-2f)<.01f ? 2f : 2.5f;
                    float t = Mathf.Clamp01(p.y/crest);
                    var n = normals[i];
                    if (Mathf.Abs(n.y) > .6f && Mathf.Abs(n.y) < .95f)
                    {
                        n.y /= 1f + .16f*(1f-2f*t);
                        normals[i] = n.normalized;
                    }
                    points[i] = p + Vector3.up*(.16f*crest*t*(1f-t));
                }
                if (MobileProfile.Active)
                {
                    if (!_softMesh)
                    {
                        _softMesh = Instantiate(_mesh);
                        _softMesh.hideFlags = GeneratedGeometryFlags;
                    }
                    _softMesh.SetVertices(points);
                    _softMesh.SetNormals(normals);
                    filter.sharedMesh = _softMesh;
                    return;
                }
            }
            var surfaces = new int[_mesh.subMeshCount][];
            int up = 0, same = 0;
            for (int s = 0; s < surfaces.Length; s++)
            {
                if (s == IndoorLeafSurface || s == _fortuneGlowSurface || IsPoolWaterSurface(s)) continue;
                var triangles = surfaces[s] = _mesh.GetTriangles(s);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var a = points[triangles[t]];
                    var face = Vector3.Cross(points[triangles[t + 1]] - a, points[triangles[t + 2]] - a).normalized;
                    up += face.y > .95f ? 1 : face.y < -.95f ? -1 : 0;
                    same += Vector3.Dot(normals[triangles[t]], face) > 0f ? 1 : -1;
                }
            }
            // Keep thin posts and stretchers out of the automatic bevel pass.
            bool chairs = FurnitureVisualDetails.HasChairs(interiorId, surfaces);
            var seat = chairs ? surfaces[34] : null;
            if (chairs)
                for (int s = 33; s <= 36; s++) surfaces[s] = System.Array.Empty<int>();
            else FurnitureVisualDetails.Apply(interiorId, surfaces, points, normals, uv, up >= 0, same >= 0);
            var soft = new SoftEdges(points, uv, points.Count, up >= 0 ? 1f : -1f, SoftRoomRadius);
            soft.Run(surfaces, RoomStairs(), RoundedPart.Room(interiorId));
            if (!_softMesh) _softMesh = new Mesh { name = displayName + " rounded", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = GeneratedGeometryFlags };
            _softMesh.Clear();
            points.AddRange(soft.Added.Points);
            foreach (var n in soft.Added.Normals) normals.Add(same < 0 ? -n : n);
            uv.AddRange(soft.Added.Uv);
            foreach (var (surface, triangles) in soft.Surfaces) surfaces[surface] = triangles;
            PoolEdgeDetails.Apply(interiorId, _mesh, surfaces, points, normals, uv, up >= 0, same >= 0);
            FurnitureVisualDetails.PanelRelief(interiorId, surfaces, points, normals, uv, up >= 0, same >= 0);
            if (chairs)
            {
                surfaces[34] = seat;
                FurnitureVisualDetails.Apply(interiorId, surfaces, points, normals, uv, up >= 0, same >= 0);
            }
            _softMesh.SetVertices(points);
            _softMesh.SetNormals(normals);
            _softMesh.SetUVs(0, uv);
            _softMesh.subMeshCount = surfaces.Length;
            for (int s = 0; s < surfaces.Length; s++) _softMesh.SetTriangles(surfaces[s] ?? _mesh.GetTriangles(s), s, false);

            _softMesh.RecalculateBounds();
            filter.sharedMesh = _softMesh;
        }

        private void ReleaseSoftRoom()
        {
            if (!_softMesh) return;
            if (Application.isPlaying) Destroy(_softMesh); else DestroyImmediate(_softMesh);
            _softMesh = null;
        }
    }
}
