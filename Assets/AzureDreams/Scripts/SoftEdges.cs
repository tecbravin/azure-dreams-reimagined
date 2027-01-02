using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned only: walls, buildings and furniture of the capture are boxes with razor edges, and some stairs are only
    /// painted on a ramp. Every outer square edge becomes a small quarter round (two cuts on each side) and the ramps
    /// listed below become real steps. Only the drawn mesh changes: the same page, the same places, no collision.
    /// An edge is rounded only where that cannot open a gap: where anything else meets it, the round runs out to nothing.
    /// </summary>
    internal sealed class SoftEdges
    {
        internal readonly RoundedMesh Added = new();
        /// <summary>Surface and its new triangles, for the surfaces that changed.</summary>
        internal readonly List<(int surface, int[] triangles)> Surfaces = new();

        private struct Edge
        {
            internal int A, B, Faces;           // welded ends, triangles that share it
            internal Vector3 N0, N1, In0, In1;  // outward normals of the two faces, direction from the edge into each
            internal float H0, H1;              // how far each face reaches from the edge
            internal bool Round, OpenA, OpenB;
        }

        private struct Near
        {
            internal Vector3 From, Along, In, Other;
            internal float Length;
            internal bool OpenA, OpenB;
        }

        private struct Corner
        {
            internal Vector3 At;
            internal float V, W; // share of the triangle's second and third corner
        }

        private const float ShadedPage = 512f; // AZURE_STEP_FRONT in CapturedFaces.hlsl
        private const float TaperLength = .12f;
        private readonly float _radius;
        private readonly List<Vector3> _points;
        private readonly List<Vector2> _uv;
        private readonly int _first;
        private readonly float _side; // +1 when the winding's normal looks outwards
        private readonly Dictionary<(int, int, int), int> _welded = new();
        private readonly List<Vector3> _weldedAt = new();
        private readonly List<int> _weldOf = new();
        private readonly Dictionary<(int, int), int> _edgeOf = new();
        private readonly List<Edge> _edges = new();
        private readonly List<List<int>> _roundAt = new(); // rounded edges at each welded point, null = none
        private readonly List<Corner> _low = new(), _high = new();
        private readonly List<List<Corner>> _pieces = new(), _next = new();
        private readonly List<Near> _near = new();
        private readonly Dictionary<Vector3Int, List<int>> _pointsIn = new();
        private readonly Dictionary<(Vector3Int, Vector3Int, Vector2Int), int> _same = new();
        private readonly List<int> _face = new();
        private readonly Dictionary<Vector3Int, List<int>> _looseIn = new();
        private RoundedPart[] _roundParts; // these objects have their own curve
        internal int Rounded { get; private set; }
        /// <summary>For meshes with more data per point than a page position: where each added point lies in its triangle, no sharing.</summary>
        internal List<(int a, int b, int c, float v, float w)> Shares;
        /// <summary>The surfaces after these only tell what surrounds them (the next block of the tower's floor).</summary>
        internal int Drawn = int.MaxValue;
        /// <summary>One cut per side instead of two: half the triangles.</summary>
        internal bool Coarse;
        /// <summary>Squares (x, z) whose top belongs to another mesh: what ends at them stays sharp.</summary>
        internal HashSet<Vector2Int> Foreign;

        /// <param name="first">Index the first added point will have in the mesh.</param>
        internal SoftEdges(List<Vector3> points, List<Vector2> uv, int first, float side, float radius)
        {
            _points = points; _uv = uv; _first = first; _side = side; _radius = radius;
            _weldOf.Capacity = points.Count;
            foreach (var p in points)
            {
                var key = (Mathf.RoundToInt(p.x * 250f), Mathf.RoundToInt(p.y * 250f), Mathf.RoundToInt(p.z * 250f));
                if (!_welded.TryGetValue(key, out int id))
                {
                    _welded.Add(key, id = _weldedAt.Count);
                    _weldedAt.Add(p);
                }
                _weldOf.Add(id);
            }
        }

        /// <summary>Surfaces whose entry is null are left alone.</summary>
        internal void Run(IList<int[]> surfaces, (Vector3 low, Vector3 high, float rise)[] stairs, RoundedPart[] round = null)
        {
            _roundParts = round;
            foreach (var triangles in surfaces) if (triangles != null) Collect(triangles);
            Judge(surfaces);
            for (int s = 0; s < surfaces.Count && s < Drawn; s++)
            {
                var triangles = surfaces[s];
                if (triangles == null) continue;
                List<int> changed = null;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    bool done = stairs != null && Step(triangles[t], triangles[t + 1], triangles[t + 2], stairs, ref changed, triangles, t)
                        || Round(triangles[t], triangles[t + 1], triangles[t + 2], ref changed, triangles, t);
                    if (!done && changed != null) { changed.Add(triangles[t]); changed.Add(triangles[t + 1]); changed.Add(triangles[t + 2]); }
                }
                if (changed != null) Surfaces.Add((s, changed.ToArray()));
            }
        }

        private static List<int> Started(ref List<int> changed, int[] triangles, int count)
        {
            if (changed != null) return changed;
            changed = new List<int>(triangles.Length * 2);
            for (int i = 0; i < count; i++) changed.Add(triangles[i]);
            return changed;
        }

        private bool Normal(int ia, int ib, int ic, out Vector3 normal)
        {
            normal = Vector3.Cross(_points[ib] - _points[ia], _points[ic] - _points[ia]);
            float size = normal.magnitude;
            if (size < 1e-6f) return false;
            normal *= _side / size;
            if (_roundParts == null) return true;
            var middle = (_points[ia] + _points[ib] + _points[ic]) / 3f;
            foreach (var part in _roundParts)
            {
                Vector3 low = part.Min, high = part.Max;
                if (middle.x > low.x && middle.y > low.y && middle.z > low.z && middle.x < high.x && middle.y < high.y && middle.z < high.z) return false;
            }
            return true;
        }

        private void Collect(int[] triangles)
        {
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                if (!Normal(triangles[t], triangles[t + 1], triangles[t + 2], out var normal)) continue;
                for (int k = 0; k < 3; k++)
                {
                    int a = _weldOf[triangles[t + k]], b = _weldOf[triangles[t + (k + 1) % 3]];
                    if (a == b) continue;
                    Vector3 pa = _weldedAt[a], along = (_weldedAt[b] - pa).normalized, inwards = _points[triangles[t + (k + 2) % 3]] - pa;
                    inwards -= along * Vector3.Dot(inwards, along);
                    float reach = inwards.magnitude;
                    if (reach < 1e-5f) continue;
                    inwards /= reach;
                    var key = a < b ? (a, b) : (b, a);
                    if (!_edgeOf.TryGetValue(key, out int at))
                    {
                        _edgeOf.Add(key, _edges.Count);
                        _edges.Add(new Edge { A = key.Item1, B = key.Item2, Faces = 1, N0 = normal, In0 = inwards, H0 = reach });
                        continue;
                    }
                    var edge = _edges[at];
                    if (edge.Faces == 1) { edge.N1 = normal; edge.In1 = inwards; edge.H1 = reach; }
                    edge.Faces++;
                    _edges[at] = edge;
                }
            }
        }

        private void Judge(IList<int[]> surfaces)
        {
            for (int i = 0; i < _weldedAt.Count; i++) _roundAt.Add(null);
            float room = _radius * 2.4f;
            for (int e = 0; e < _edges.Count; e++)
            {
                var edge = _edges[e];
                // Square, and each face runs back behind the other one: an outer edge, not the corner of a room.
                edge.Round = edge.Faces == 2 && Mathf.Abs(Vector3.Dot(edge.N0, edge.N1)) < .05f && edge.H0 > room && edge.H1 > room &&
                    Vector3.Dot(edge.N0, edge.In1) < -.9f && Vector3.Dot(edge.N1, edge.In0) < -.9f &&
                    (_weldedAt[edge.A] - _weldedAt[edge.B]).sqrMagnitude > room * room;
                if (edge.Round && Foreign != null && Foreign.Count > 0 && AtForeign(_weldedAt[edge.A], _weldedAt[edge.B])) edge.Round = false;
                if (edge.Round && Met(_weldedAt[edge.A], _weldedAt[edge.B])) edge.Round = false;
                _edges[e] = edge;
                if (!edge.Round) Loose(e);
            }
            // A sharp edge lies along this one: both stay sharp, and the next one that touches them.
            for (bool again = true; again;)
            {
                again = false;
                for (int e = 0; e < _edges.Count; e++)
                {
                    var edge = _edges[e];
                    if (!edge.Round || !AlongLoose((_weldedAt[edge.A] + _weldedAt[edge.B]) * .5f)) continue;
                    edge.Round = false;
                    _edges[e] = edge;
                    Loose(e);
                    again = true;
                }
            }
            for (int e = 0; e < _edges.Count; e++)
            {
                var edge = _edges[e];
                if (!edge.Round) continue;
                Rounded++;
                (_roundAt[edge.A] ??= new List<int>(3)).Add(e);
                (_roundAt[edge.B] ??= new List<int>(3)).Add(e);
            }
            // The directions that the faces round a point look to, for the points that matter.
            var looks = new Dictionary<int, List<Vector3>>();
            foreach (var triangles in surfaces)
            {
                if (triangles == null) continue;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    bool any = false;
                    for (int k = 0; k < 3; k++) any |= _roundAt[_weldOf[triangles[t + k]]] != null;
                    if (!any || !Normal(triangles[t], triangles[t + 1], triangles[t + 2], out var normal)) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int id = _weldOf[triangles[t + k]];
                        if (_roundAt[id] == null) continue;
                        if (!looks.TryGetValue(id, out var list)) looks.Add(id, list = new List<Vector3>(3));
                        bool known = false;
                        foreach (var n in list) known |= Vector3.Dot(n, normal) > .995f;
                        if (!known) list.Add(normal);
                    }
                }
            }
            for (int e = 0; e < _edges.Count; e++)
            {
                var edge = _edges[e];
                if (!edge.Round) continue;
                edge.OpenA = !Closed(edge.A, looks); edge.OpenB = !Closed(edge.B, looks);
                _edges[e] = edge;
            }
        }

        private bool AtForeign(Vector3 a, Vector3 b)
        {
            var middle = (a + b) * .5f;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                    if (Foreign.Contains(new Vector2Int(Mathf.RoundToInt(middle.x + dx * .02f), Mathf.RoundToInt(middle.z + dz * .02f)))) return true;
            return false;
        }

        private void Loose(int e)
        {
            Vector3 p = _weldedAt[_edges[e].A], q = _weldedAt[_edges[e].B];
            int steps = Mathf.CeilToInt((q - p).magnitude * 2f);
            var last = new Vector3Int(int.MinValue, 0, 0);
            for (int k = 0; k <= steps; k++)
            {
                var cell = Vector3Int.RoundToInt(Vector3.Lerp(p, q, k / (float)steps));
                if (cell == last) continue;
                last = cell;
                if (!_looseIn.TryGetValue(cell, out var list)) _looseIn.Add(cell, list = new List<int>());
                list.Add(e);
            }
        }

        private bool AlongLoose(Vector3 middle)
        {
            var centre = Vector3Int.RoundToInt(middle);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        if (!_looseIn.TryGetValue(centre + new Vector3Int(x, y, z), out var list)) continue;
                        foreach (int i in list)
                        {
                            Vector3 p = _weldedAt[_edges[i].A], d = _weldedAt[_edges[i].B] - p;
                            float s = Mathf.Clamp01(Vector3.Dot(middle - p, d) / d.sqrMagnitude);
                            if ((middle - p - d * s).sqrMagnitude < 9e-6f) return true;
                        }
                    }
            return false;
        }

        // Something else of the scene ends against the middle of this edge: rounding it would open a gap there.
        private bool Met(Vector3 a, Vector3 b)
        {
            if (_pointsIn.Count == 0)
                for (int i = 0; i < _weldedAt.Count; i++)
                {
                    var cell = Vector3Int.FloorToInt(_weldedAt[i]);
                    if (!_pointsIn.TryGetValue(cell, out var list)) _pointsIn.Add(cell, list = new List<int>());
                    list.Add(i);
                }
            var along = b - a;
            float length = along.magnitude;
            along /= length;
            const float near = 3e-3f;
            Vector3Int low = Vector3Int.FloorToInt(Vector3.Min(a, b) - Vector3.one * near), high = Vector3Int.FloorToInt(Vector3.Max(a, b) + Vector3.one * near);
            for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                    for (int z = low.z; z <= high.z; z++)
                    {
                        if (!_pointsIn.TryGetValue(new Vector3Int(x, y, z), out var list)) continue;
                        foreach (int i in list)
                        {
                            var d = _weldedAt[i] - a;
                            float s = Vector3.Dot(d, along);
                            if (s > near * 2f && s < length - near * 2f && (d - along * s).sqrMagnitude < near * near) return true;
                        }
                    }
            return false;
        }

        /// <summary>All that meets here takes part: the middle of one long edge, or the corner of a box with its three edges.</summary>
        private bool Closed(int id, Dictionary<int, List<Vector3>> looks)
        {
            var list = looks[id];
            var round = _roundAt[id];
            if (list.Count == 2 && round.Count == 2)
            {
                Vector3 a = Direction(round[0], id), b = Direction(round[1], id);
                return Vector3.Dot(a, b) < -.99f;
            }
            return list.Count == 3 && round.Count == 3;
        }

        private Vector3 Direction(int e, int from)
        {
            var edge = _edges[e];
            return (_weldedAt[edge.A == from ? edge.B : edge.A] - _weldedAt[from]).normalized;
        }

        private bool Round(int ia, int ib, int ic, ref List<int> changed, int[] triangles, int t)
        {
            int wa = _weldOf[ia], wb = _weldOf[ib], wc = _weldOf[ic];
            if (_roundAt[wa] == null && _roundAt[wb] == null && _roundAt[wc] == null) return false;
            if (!Normal(ia, ib, ic, out var normal)) return false;
            _near.Clear();
            AddNear(wa, normal); AddNear(wb, normal); AddNear(wc, normal);
            if (_near.Count == 0) return false;

            StartPieces(ia, ib, ic);
            foreach (var near in _near)
            {
                Cut(near.From, near.In, _radius);
                if (!Coarse) Cut(near.From, near.In, _radius * .45f);
                if (near.OpenA) Cut(near.From, near.Along, TaperLength);
                if (near.OpenB) Cut(near.From, near.Along, near.Length - TaperLength);
            }
            Started(ref changed, triangles, t);
            foreach (var piece in _pieces) Emit(piece, ia, ib, ic, normal, changed);
            return true;
        }

        private void AddNear(int id, Vector3 normal)
        {
            var list = _roundAt[id];
            if (list == null) return;
            foreach (int e in list)
            {
                var edge = _edges[e];
                bool first = Vector3.Dot(edge.N0, normal) > .995f;
                if (!first && Vector3.Dot(edge.N1, normal) < .995f) continue;
                Vector3 from = _weldedAt[edge.A], along = _weldedAt[edge.B] - from;
                float length = along.magnitude;
                along /= length;
                bool known = false;
                foreach (var near in _near) known |= near.From == from && Vector3.Dot(near.Along, along) > .999f && Mathf.Abs(near.Length - length) < 1e-4f;
                if (known) continue;
                _near.Add(new Near
                {
                    From = from, Along = along, Length = length, OpenA = edge.OpenA, OpenB = edge.OpenB,
                    In = first ? edge.In0 : edge.In1, Other = first ? edge.N1 : edge.N0
                });
            }
        }

        private void StartPieces(int ia, int ib, int ic)
        {
            foreach (var old in _pieces) _spare.Push(old);
            _pieces.Clear();
            var whole = Piece();
            whole.Add(new() { At = _points[ia] }); whole.Add(new() { At = _points[ib], V = 1f }); whole.Add(new() { At = _points[ic], W = 1f });
            _pieces.Add(whole);
        }

        private readonly Stack<List<Corner>> _spare = new();

        private List<Corner> Piece(List<Corner> like = null)
        {
            var piece = _spare.Count > 0 ? _spare.Pop() : new List<Corner>(8);
            piece.Clear();
            if (like != null) foreach (var p in like) piece.Add(p);
            return piece;
        }

        /// <summary>Divides every piece along the line at this distance from the edge.</summary>
        private void Cut(Vector3 from, Vector3 across, float distance)
        {
            _next.Clear();
            foreach (var piece in _pieces)
            {
                _low.Clear(); _high.Clear();
                for (int i = 0; i < piece.Count; i++)
                {
                    Corner p = piece[i], q = piece[(i + 1) % piece.Count];
                    float dp = Vector3.Dot(p.At - from, across) - distance, dq = Vector3.Dot(q.At - from, across) - distance;
                    const float same = 1e-4f;
                    if (dp <= same) _low.Add(p);
                    if (dp >= -same) _high.Add(p);
                    if (dp < -same && dq > same || dp > same && dq < -same)
                    {
                        float k = dp / (dp - dq);
                        var m = new Corner { At = Vector3.Lerp(p.At, q.At, k), V = Mathf.Lerp(p.V, q.V, k), W = Mathf.Lerp(p.W, q.W, k) };
                        _low.Add(m); _high.Add(m);
                    }
                }
                bool low = _low.Count > 2 && Wide(_low, from, across, distance), high = _high.Count > 2 && Wide(_high, from, across, distance);
                if (low && high) { _next.Add(Piece(_low)); _next.Add(Piece(_high)); _spare.Push(piece); }
                else _next.Add(piece);
            }
            _pieces.Clear();
            _pieces.AddRange(_next);
        }

        private static bool Wide(List<Corner> piece, Vector3 from, Vector3 across, float distance)
        {
            foreach (var p in piece) if (Mathf.Abs(Vector3.Dot(p.At - from, across) - distance) > 2e-4f) return true;
            return false;
        }

        private void Emit(List<Corner> piece, int ia, int ib, int ic, Vector3 normal, List<int> into)
        {
            _face.Clear();
            foreach (var p in piece)
            {
                Vector3 at = p.At, look = normal;
                Bend(ref at, ref look);
                var uv = _uv[ia] * (1f - p.V - p.W) + _uv[ib] * p.V + _uv[ic] * p.W;
                if (Shares != null)
                {
                    _face.Add(_first + Added.Points.Count);
                    Add(at, look, p, ia, ib, ic);
                    continue;
                }
                // Neighbouring pieces share their points.
                var key = (Vector3Int.RoundToInt(at * 2000f), Vector3Int.RoundToInt(look * 100f), Vector2Int.RoundToInt(uv * 16384f));
                if (!_same.TryGetValue(key, out int index))
                {
                    _same[key] = index = _first + Added.Points.Count;
                    Add(at, look, p, ia, ib, ic);
                }
                _face.Add(index);
            }
            for (int i = 2; i < _face.Count; i++)
                if (_face[0] != _face[i - 1] && _face[i - 1] != _face[i] && _face[i] != _face[0]) { into.Add(_face[0]); into.Add(_face[i - 1]); into.Add(_face[i]); }
        }

        private void Add(Vector3 at, Vector3 look, Corner p, int ia, int ib, int ic)
        {
            float u = 1f - p.V - p.W;
            Shares?.Add((ia, ib, ic, p.V, p.W));
            Added.Points.Add(at);
            Added.Normals.Add(look * _side);
            Added.Uv.Add(_uv[ia] * u + _uv[ib] * p.V + _uv[ic] * p.W);
            Added.From.Add(u >= p.V && u >= p.W ? ia : p.V >= p.W ? ib : ic);
        }

        // Both faces of an edge, and the three of a corner, come to the same point from their own side.
        private void Bend(ref Vector3 at, ref Vector3 normal)
        {
            Vector3 centre = at - normal * _radius, look = normal, first = Vector3.zero;
            float amount = 0f, share = 1f;
            foreach (var near in _near)
            {
                float d = Vector3.Dot(at - near.From, near.In), s = Vector3.Dot(at - near.From, near.Along);
                if (d > _radius - 1e-4f || d < -1e-3f || s < -1e-3f || s > near.Length + 1e-3f) continue;
                if (Vector3.Dot(first, near.Other) > .9f) continue; // the next part of the same edge, at their common end
                float part = 1f;
                if (near.OpenA) part = Mathf.Min(part, s / TaperLength);
                if (near.OpenB) part = Mathf.Min(part, (near.Length - s) / TaperLength);
                share = Mathf.Min(share, Mathf.Clamp01(part));
                d = Mathf.Max(d, 0f);
                centre -= near.Other * (_radius - d);
                look += near.Other * Mathf.Tan(Mathf.PI * .25f * (1f - d / _radius));
                first = near.Other;
                amount = 1f;
            }
            if (amount == 0f) return;
            look.Normalize();
            at = Vector3.Lerp(at, centre + look * _radius, share);
            normal = Vector3.Lerp(normal, look, share).normalized;
        }

        /// <summary>A painted ramp becomes treads and risers; its ends stay where they were.</summary>
        private bool Step(int ia, int ib, int ic, (Vector3 low, Vector3 high, float rise)[] stairs, ref List<int> changed, int[] triangles, int t)
        {
            if (!Normal(ia, ib, ic, out var normal)) return false;
            if (Mathf.Abs(normal.y) < .3f || Mathf.Abs(normal.y) > .98f) return false;
            float rise = 0f, foot = 0f, head = 0f;
            foreach (var box in stairs)
                if (Within(_points[ia], box) && Within(_points[ib], box) && Within(_points[ic], box)) { rise = box.rise; foot = box.low.y + .02f; head = box.high.y - .02f; break; }
            if (rise == 0f) return false;
            if (normal.y < 0f) normal = -normal;
            float low = Mathf.Min(_points[ia].y, Mathf.Min(_points[ib].y, _points[ic].y)), high = Mathf.Max(_points[ia].y, Mathf.Max(_points[ib].y, _points[ic].y));
            StartPieces(ia, ib, ic);
            int k0 = Mathf.FloorToInt((low - foot) / rise + 1e-3f), k1 = Mathf.CeilToInt((high - foot) / rise - 1e-3f);
            var bottom = new Vector3(0f, foot, 0f);
            for (int k = k0 + 1; k < k1; k++) Cut(bottom, Vector3.up, k * rise);
            var into = Started(ref changed, triangles, t);
            var forward = new Vector3(normal.x, 0f, normal.z).normalized; // down the stairs
            foreach (var piece in _pieces)
            {
                float least = float.MaxValue;
                foreach (var p in piece) least = Mathf.Min(least, p.At.y);
                // The tread lies in the middle of its band: the ramp the characters walk on is never more than half a step off.
                float floor = foot + Mathf.Floor((least - foot) / rise + 1e-3f) * rise, tread = floor + rise * .5f;
                int start = _first + Added.Points.Count;
                foreach (var p in piece) Add(new Vector3(p.At.x, tread, p.At.z), Vector3.up, p, ia, ib, ic);
                for (int i = 2; i < piece.Count; i++) { changed.Add(start); changed.Add(start + i - 1); changed.Add(start + i); }
                Vector2 perHeight = PageUp(ia, ib, ic);
                for (int i = 0; i < piece.Count; i++)
                {
                    Corner p = piece[i], q = piece[(i + 1) % piece.Count];
                    if ((p.At - q.At).sqrMagnitude < 1e-6f || Mathf.Abs(p.At.y - q.At.y) > 2e-3f) continue;
                    // The front of this tread; for the last one also the front of the floor it leads to.
                    if (Mathf.Abs(p.At.y - floor) < 2e-3f) Front(p, q, Mathf.Max(foot, floor - rise * .5f), tread);
                    else if (Mathf.Abs(p.At.y - head) < 2e-3f) Front(p, q, tread, head);
                }

                // Where the stairs end at a side, the stretch between the ramp and the treads is closed.
                for (int i = 0; i < piece.Count; i++)
                {
                    Corner p = piece[i], q = piece[(i + 1) % piece.Count];
                    if (Mathf.Abs(p.At.y - q.At.y) < 2e-3f || !Outside(p, q, ia, ib, ic)) continue;
                    Corner half = new() { At = Vector3.Lerp(p.At, q.At, Mathf.InverseLerp(p.At.y, q.At.y, tread)) };
                    half.V = Mathf.Lerp(p.V, q.V, Mathf.InverseLerp(p.At.y, q.At.y, tread)); half.W = Mathf.Lerp(p.W, q.W, Mathf.InverseLerp(p.At.y, q.At.y, tread));
                    var side = Vector3.Cross(forward, Vector3.up);
                    if (Vector3.Dot(side, (_points[ia] + _points[ib] + _points[ic]) / 3f - p.At) > 0f) side = -side;
                    Cheek(p, half); Cheek(q, half);

                    void Cheek(Corner end, Corner mid)
                    {
                        int at = _first + Added.Points.Count;
                        Add(end.At, side, end, ia, ib, ic); Add(new Vector3(end.At.x, tread, end.At.z), side, end, ia, ib, ic); Add(mid.At, side, mid, ia, ib, ic);
                        into.Add(at); into.Add(at + 1); into.Add(at + 2);
                    }
                }

                void Front(Corner p, Corner q, float from, float to)
                {
                    int at = _first + Added.Points.Count;
                    Add(new Vector3(p.At.x, from, p.At.z), forward, p, ia, ib, ic); Add(new Vector3(q.At.x, from, q.At.z), forward, q, ia, ib, ic);
                    Add(new Vector3(q.At.x, to, q.At.z), forward, q, ia, ib, ic); Add(new Vector3(p.At.x, to, p.At.z), forward, p, ia, ib, ic);
                    int n = Added.Uv.Count; // the strip of the page next to the edge, folded down
                    float way = p.At.y > head - 2e-3f ? from - to : to - from;
                    Added.Uv[n - 4] += perHeight * (way * .9f); Added.Uv[n - 3] += perHeight * (way * .9f);
                    for (int k = n - 4; k < n; k++) Added.Uv[k] += Vector2.right * ShadedPage; // the front of a step is darker than its tread
                    into.Add(at); into.Add(at + 2); into.Add(at + 1);
                    into.Add(at); into.Add(at + 3); into.Add(at + 2);
                }
            }
            return true;

            static bool Within(Vector3 p, (Vector3 low, Vector3 high, float rise) box) =>
                p.x > box.low.x && p.y > box.low.y && p.z > box.low.z && p.x < box.high.x && p.y < box.high.y && p.z < box.high.z;
        }

        // On an edge of the triangle that no other part of the ramp continues.
        private bool Outside(Corner p, Corner q, int ia, int ib, int ic)
        {
            int a, b;
            if (p.W < 1e-4f && q.W < 1e-4f) { a = ia; b = ib; }
            else if (p.V < 1e-4f && q.V < 1e-4f) { a = ia; b = ic; }
            else if (p.V + p.W > .9999f && q.V + q.W > .9999f) { a = ib; b = ic; }
            else return false;
            a = _weldOf[a]; b = _weldOf[b];
            return !_edgeOf.TryGetValue(a < b ? (a, b) : (b, a), out int e) || _edges[e].Faces == 1 ||
                _edges[e].Faces == 2 && Vector3.Dot(_edges[e].N0, _edges[e].N1) < .99f;
        }

        // How far the page moves for one unit of height, straight up the ramp.
        private Vector2 PageUp(int ia, int ib, int ic)
        {
            Vector3 a = _points[ia], ab = _points[ib] - a, ac = _points[ic] - a, n = Vector3.Cross(ab, ac);
            var up = Vector3.up - n * (n.y / n.sqrMagnitude);
            float vb = Vector3.Dot(Vector3.Cross(up, ac), n) / n.sqrMagnitude, vc = Vector3.Dot(Vector3.Cross(ab, up), n) / n.sqrMagnitude;
            return ((_uv[ib] - _uv[ia]) * vb + (_uv[ic] - _uv[ia]) * vc) / Mathf.Max(up.y, 1e-4f);
        }
    }
}
