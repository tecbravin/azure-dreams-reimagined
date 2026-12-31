using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// One retail bath room of Koh's house, drawn with the original rules (town/map/shaded_tile_rendering_g00594.c):
    /// the same tile face chains and culling walk, per-face area 12 lighting, ordering-table painter's order with the
    /// characters inserted at their original depth, semi-transparent water and the scrolling empty-cell backdrop.
    /// Data: Tools/build_home_bath_rooms.py. Positions are native units (64 = 1 cell; x east, y south, z down).
    /// </summary>
    internal sealed class HomeBathRoom : IDisposable
    {
        private const float Pitch = -640f / 4096f * 2f * Mathf.PI; // native camera rotation 0xFD80
        private const float CameraElevation = 33.75f;              // 90 degrees - 640/4096 turn
        private const float ViewDistance = 1024f, ProjectionDistance = 512f, HalfWidth = 160f, HalfHeight = 120f;
        private const float UnitsPerWorld = 64f;
        private const float SpritePixelsPerUnit = 32f;             // one sprite pixel covers two native units
        private const int SortingBase = 20000;
        // Above the room and its characters, below the screen borders.
        internal const int OverlaySortingOrder = SortingBase + 60;

        [Serializable] private sealed class RoomData
        {
            public int width, height, originX, originY, faceStride, atlasWidth, atlasHeight;
            public int backgroundX, backgroundY, blackX, blackY, backgroundLight;
            public int[] cells, tileFirst, tileCount, faces;
        }

        [Serializable] private sealed class Sequence
        {
            public int[] frames;
            public int[] ticks;
            public bool loop;
        }

        [Serializable] private sealed class Clip
        {
            public string key;
            public Sequence[] directions;
        }

        [Serializable] private sealed class Bank
        {
            public int cellSize, columns, frameCount;
            public float pivotX, pivotY, pixelsPerUnitScale;
            public float[] frameScales;
            public Vector2[] framePivots;
            public Clip[] clips;
        }

        private struct Face
        {
            public int Bucket, Order;
            public Vector3 A, B, C, D;
            public Vector2 Ua, Ub, Uc, Ud;
            public Color32 Colour;
        }

        /// <summary>A billboard inserted in the room's painter's order.</summary>
        internal sealed class Actor
        {
            internal Vector3 Position;   // native units
            internal bool Visible = true;
            internal Texture2D Texture;
            internal Vector2 Pivot;      // normalized in the frame, from the bottom left
            internal RectInt Frame;      // pixels, from the top left
            internal float PixelScale = 1f;
            internal float VerticalOffset;
            internal bool Flip;
            internal GameObject View;
            internal Mesh Mesh;
            internal MeshRenderer Renderer;
            internal Material Material;
            internal int Bucket;

            // Walking (resident banks only).
            private Bank _bank;
            private ResidentAtlasPack _pack;
            private string _clip = "idle";
            private int _clipTicks;
            private Vector2 _from, _to;
            private int _moveFrames, _moveFrame;
            private Vector2 _facing = new(0f, 1f);

            internal bool Moving => _moveFrame < _moveFrames;

            internal bool UseBank(Texture2D atlas, TextAsset data, string path)
            {
                _bank = atlas && data ? JsonUtility.FromJson<Bank>(data.text) : null;
                if (_bank?.clips == null || _bank.cellSize <= 0 || _bank.columns <= 0) return false;
                Texture = atlas;
                _pack = ResidentAtlasPack.Load(path, atlas, _bank.cellSize, _bank.columns, _bank.frameCount);
                Animate(0);
                return true;
            }

            /// <summary>Native person motion 14 (GOTGT): half a frame per unit, scaled by the script speed.</summary>
            internal void WalkTo(float x, float y, int speed)
            {
                _from = new Vector2(Position.x, Position.y);
                _to = new Vector2(x, y);
                int frames = Mathf.FloorToInt(Vector2.Distance(_from, _to) * .5f);
                if (speed > 0) frames = frames * 16 / (speed + 16);
                else if (speed < 0) frames = frames * (-speed + 16) / 16;
                _moveFrames = Mathf.Max(1, frames);
                _moveFrame = 0;
                _facing = _to - _from;
                SetClip("walk");
            }

            /// <summary>Native person motion 16 (TGTWAY).</summary>
            internal void FaceTowards(Vector3 target)
            {
                _facing = new Vector2(target.x - Position.x, target.y - Position.y);
                if (!Moving) SetClip("idle");
            }

            private void SetClip(string key)
            {
                if (_clip == key) return;
                _clip = key;
                _clipTicks = 0;
            }

            /// <summary>One 30 Hz scene frame; the banks' tick durations are 60 Hz.</summary>
            internal void Step()
            {
                if (_bank == null) return;
                if (Moving)
                {
                    _moveFrame++;
                    var at = Vector2.Lerp(_from, _to, _moveFrame / (float)_moveFrames);
                    Position = new Vector3(at.x, at.y, Position.z);
                    if (!Moving) SetClip("idle");
                }
                Animate(2);
            }

            private void Animate(int ticks)
            {
                Clip clip = null;
                foreach (var candidate in _bank.clips)
                    if (candidate.key == _clip) clip = candidate;
                clip ??= _bank.clips[0];
                // Same four-sector choice as the town residents: left, front, right (mirrored), back.
                float side = _facing.x, depth = -_facing.y;
                int direction = Mathf.Abs(side) > Mathf.Abs(depth) ? (side >= 0f ? 2 : 0) : (depth > 0f ? 3 : 1);
                direction = Mathf.Min(direction, clip.directions.Length - 1);
                var sequence = clip.directions[direction];
                _clipTicks += ticks;
                int total = 0;
                foreach (int duration in sequence.ticks) total += duration;
                int time = sequence.loop ? _clipTicks % total : Mathf.Min(_clipTicks, total - 1);
                int entry = 0;
                while (entry + 1 < sequence.frames.Length && time >= sequence.ticks[entry])
                    time -= sequence.ticks[entry++];
                int index = sequence.frames[entry];
                Frame = new RectInt(index % _bank.columns * _bank.cellSize, index / _bank.columns * _bank.cellSize,
                    _bank.cellSize, _bank.cellSize);
                Pivot = _bank.framePivots != null && index < _bank.framePivots.Length
                    ? _bank.framePivots[index] : new Vector2(_bank.pivotX, _bank.pivotY);
                if (_pack != null)
                {
                    var rect = _pack.Frames[index];
                    Frame = new RectInt((int)rect.x, Texture.height - (int)rect.yMax, (int)rect.width, (int)rect.height);
                    Pivot = (Pivot * _bank.cellSize - _pack.Offsets[index]) / rect.size;
                }
                float scale = _bank.frameScales != null && index < _bank.frameScales.Length && _bank.frameScales[index] > 0f
                    ? _bank.frameScales[index] : 1f;
                PixelScale = (_bank.pixelsPerUnitScale > 0f ? _bank.pixelsPerUnitScale : 1f) / scale;
                Flip = direction == 2;
            }
        }

        private readonly RoomData _data;
        private readonly Vector3 _origin, _focus;
        private readonly GameObject _root;
        private readonly List<UnityEngine.Object> _assets = new();
        private readonly List<Face> _faces = new();
        private readonly List<Actor> _actors = new();
        private readonly List<Mesh> _segments = new();
        private readonly List<MeshRenderer> _segmentRenderers = new();
        private readonly List<Vector2> _backgroundUv = new();
        private readonly List<int> _segmentSplits = new(), _wantedSplits = new();
        private Texture2D _atlas;
        private Material _roomMaterial;
        private Shader _shader;
        private Mesh _background, _bars;
        private Transform _barsView;
        private int _backgroundScroll = -1;
        private float _barsExtent;

        private HomeBathRoom(RoomData data, Vector3 centre, Vector3 focus, Transform parent)
        {
            _data = data;
            _focus = focus;
            _origin = centre - Axes(focus);
            _root = new GameObject("Koh retail bath room");
            _root.transform.SetParent(parent, false);
        }

        internal GameObject Root => _root;

        /// <param name="centre">World position given to the native focus point (Koh).</param>
        internal static HomeBathRoom Create(int level, Vector3 centre, Vector3 focus, Transform parent)
        {
            var json = AssetMode.Load<TextAsset>("Town/Retail/Bath/bath_room_" + level);
            var image = AssetMode.Load<TextAsset>("Town/Retail/Bath/bath_atlas_" + level);
            var shader = Resources.Load<Shader>("Shaders/HomeBath");
            if (!json || !image || !shader) return null;
            var data = JsonUtility.FromJson<RoomData>(json.text);
            if (data?.cells == null || data.faces == null || data.faceStride != 25) return null;
            var room = new HomeBathRoom(data, centre, focus, parent) { _shader = shader };
            room._atlas = room.LoadPng(image.bytes);
            if (room._atlas && room._atlas.width > data.atlasWidth) room._atlas.filterMode = FilterMode.Bilinear;
            if (!room._atlas)
            {
                room.Dispose();
                return null;
            }
            room._roomMaterial = room.NewMaterial(room._atlas, false);
            room.BuildBackground();
            room.CollectFaces();
            return room;
        }

        internal Texture2D LoadPng(byte[] bytes)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _assets.Add(texture);
            return texture.LoadImage(bytes, true) ? texture : null;
        }

        private Material NewMaterial(Texture2D texture, bool straightAlpha)
        {
            var material = new Material(_shader) { mainTexture = texture };
            material.SetFloat("_StraightAlpha", straightAlpha ? 1f : 0f);
            _assets.Add(material);
            return material;
        }

        private static Vector3 Axes(Vector3 native) => new Vector3(native.x, -native.z, -native.y) / UnitsPerWorld;
        private Vector3 World(Vector3 native) => _origin + Axes(native);
        internal Vector3 WorldPoint(Vector3 native) => World(native);

        /// <summary>Native screen coordinates (320x240) and view depth.</summary>
        private Vector3 Project(Vector3 native)
        {
            Vector3 q = native - _focus;
            float y = Mathf.Cos(Pitch) * q.y - Mathf.Sin(Pitch) * q.z;
            float z = Mathf.Sin(Pitch) * q.y + Mathf.Cos(Pitch) * q.z + ViewDistance;
            float w = ProjectionDistance / Mathf.Max(1f, z);
            return new Vector3(HalfWidth + q.x * w, HalfHeight + y * w, z);
        }

        private Vector2 AtlasUv(float x, float y) => new(x / _data.atlasWidth, 1f - y / _data.atlasHeight);

        private static Color32 Light(int fixedLight)
        {
            byte value = (byte)Mathf.Clamp(Mathf.RoundToInt(fixedLight * 255f / 4096f), 0, 255);
            return new Color32(value, value, value, 255);
        }

        /// <summary>The native culling walk of every occupied cell, sorted back to front.</summary>
        private void CollectFaces()
        {
            var f = _data.faces;
            var corners = new Vector3[4];
            var screen = new Vector3[4];
            for (int row = 0; row < _data.height; row++)
            for (int column = 0; column < _data.width; column++)
            {
                int slot = _data.cells[row * _data.width + column];
                if (slot < 0) continue;
                var cell = new Vector3((column - _data.originX) * 64, (row - _data.originY) * 64, 0);
                int index = 0, count = _data.tileCount[slot];
                while (index < count)
                {
                    int at = (_data.tileFirst[slot] + index) * _data.faceStride;
                    int normalZ = f[at + 20], light = f[at + 21], control = f[at + 23], flags = f[at + 24];
                    bool textured = f[at + 22] != 0, negative = flags >= 128;
                    if (!textured)
                    {
                        if (control != 1 || !negative) { index++; continue; }
                        break;
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        corners[i] = cell + new Vector3(f[at + i * 3], f[at + i * 3 + 1], f[at + i * 3 + 2]);
                        screen[i] = Project(corners[i]);
                    }
                    float area = (screen[1].x - screen[0].x) * (screen[2].y - screen[0].y) -
                        (screen[2].x - screen[0].x) * (screen[1].y - screen[0].y);
                    if (area >= 0f)
                    {
                        int average = (int)(screen[0].z + screen[1].z + screen[2].z) / 12;
                        int last = (int)screen[3].z >> 2;
                        _faces.Add(new Face
                        {
                            Bucket = Mathf.Min((3 * average + last + 3) >> 2, 511), Order = _faces.Count,
                            A = World(corners[0]), B = World(corners[1]), C = World(corners[2]), D = World(corners[3]),
                            Ua = AtlasUv(f[at + 12], f[at + 13]), Ub = AtlasUv(f[at + 14], f[at + 15]),
                            Uc = AtlasUv(f[at + 16], f[at + 17]), Ud = AtlasUv(f[at + 18], f[at + 19]),
                            Colour = Light(light)
                        });
                        if ((control & 15) == 1)
                        {
                            if (!negative) { index += (control >> 4) + 1; continue; }
                            break;
                        }
                        index++;
                        continue;
                    }
                    if (normalZ < 0)
                    {
                        if (control != 1 || !negative) { index++; continue; }
                        break;
                    }
                    if (((control & 0xF0) != 0 || !negative) && (control & 15) != 0)
                    {
                        index += control & 15;
                        continue;
                    }
                    break;
                }
            }
            // Larger ordering-table buckets first; within a bucket the primitive added last is drawn first.
            _faces.Sort((a, b) => a.Bucket != b.Bucket ? b.Bucket.CompareTo(a.Bucket) : b.Order.CompareTo(a.Order));
        }

        /// <summary>draw_empty_map_cell_quads: additive 64x64 texture window at half brightness, behind the room.</summary>
        private void BuildBackground()
        {
            var vertices = new List<Vector3>();
            var colours = new List<Color32>();
            var triangles = new List<int>();
            // Opaque black first: nothing behind the room may show through the additive quads.
            Vector2 black = AtlasUv(_data.blackX, _data.blackY);
            Quad(vertices, triangles, World(new Vector3(-4096, -4096, 8)), World(new Vector3(4096, -4096, 8)),
                World(new Vector3(-4096, 4096, 8)), World(new Vector3(4096, 4096, 8)));
            for (int i = 0; i < 4; i++) { colours.Add(new Color32(255, 255, 255, 255)); _backgroundUv.Add(black); }
            var light = Light(_data.backgroundLight);
            for (int row = -8; row < _data.height + 8; row++)
            for (int column = -8; column < _data.width + 8; column++)
            {
                if (row >= 0 && row < _data.height && column >= 0 && column < _data.width &&
                    _data.cells[row * _data.width + column] >= 0) continue;
                var at = new Vector3((column - _data.originX) * 64, (row - _data.originY) * 64, 0);
                var east = at + new Vector3(64, 0, 0);
                var south = at + new Vector3(0, 64, 0);
                var both = at + new Vector3(64, 64, 0);
                if (Mathf.Min(Project(at).z, Project(east).z, Project(south).z, Project(both).z) < 64f) continue;
                Quad(vertices, triangles, World(at), World(east), World(south), World(both));
                for (int i = 0; i < 4; i++) { colours.Add(light); _backgroundUv.Add(black); }
            }
            _background = NewMesh("Bath backdrop", _roomMaterial, SortingBase, out _);
            _background.indexFormat = IndexFormat.UInt32;
            _background.SetVertices(vertices);
            _background.SetColors(colours);
            _background.SetUVs(0, _backgroundUv);
            _background.SetTriangles(triangles, 0);
            _background.RecalculateBounds();
        }

        private void ScrollBackground(int frame)
        {
            int scroll = (frame >> 1) & 63;
            if (scroll == _backgroundScroll) return;
            _backgroundScroll = scroll;
            float x = _data.backgroundX, y = _data.backgroundY;
            Vector2 a = AtlasUv(x + scroll, y + 64 - scroll), b = AtlasUv(x + scroll + 63, y + 64 - scroll),
                c = AtlasUv(x + scroll, y + 127 - scroll), d = AtlasUv(x + scroll + 63, y + 127 - scroll);
            for (int i = 4; i + 3 < _backgroundUv.Count; i += 4)
            {
                _backgroundUv[i] = a; _backgroundUv[i + 1] = b; _backgroundUv[i + 2] = c; _backgroundUv[i + 3] = d;
            }
            _background.SetUVs(0, _backgroundUv);
        }

        private static void Quad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            triangles.Add(n + 1); triangles.Add(n + 3); triangles.Add(n + 2);
        }

        private Mesh NewMesh(string name, Material material, int order, out MeshRenderer renderer)
        {
            var view = new GameObject(name);
            view.transform.SetParent(_root.transform, false);
            // Vertices are written in world space.
            view.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var mesh = new Mesh { name = name };
            _assets.Add(mesh);
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        internal Actor AddActor(Vector3 position, Texture2D texture = null)
        {
            var actor = new Actor { Position = position, Texture = texture };
            _actors.Add(actor);
            return actor;
        }

        /// <summary>Places the camera and redraws the room for one native frame.</summary>
        internal void Present(Camera camera, int frame)
        {
            ScrollBackground(frame);
            PresentCamera(camera);
            var rotation = Quaternion.Euler(CameraElevation, 0f, 0f);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up;
            var order = new List<Actor>();
            foreach (var actor in _actors)
            {
                if (actor.View) actor.View.SetActive(actor.Visible && actor.Texture);
                if (!actor.Visible || !actor.Texture) continue;
                actor.Bucket = ((int)Project(actor.Position).z >> 2) - 10; // native sprite ordering bias
                order.Add(actor);
            }
            order.Sort((a, b) => b.Bucket.CompareTo(a.Bucket));

            _wantedSplits.Clear();
            int face = 0;
            foreach (var actor in order)
            {
                while (face < _faces.Count && _faces[face].Bucket >= actor.Bucket) face++;
                _wantedSplits.Add(face);
            }
            _wantedSplits.Add(_faces.Count);
            RebuildSegments();

            for (int i = 0; i < order.Count; i++) PresentActor(order[i], right, up, SortingBase + 2 + i * 2);
        }

        private void RebuildSegments()
        {
            bool same = _wantedSplits.Count == _segmentSplits.Count;
            for (int i = 0; same && i < _wantedSplits.Count; i++) same = _wantedSplits[i] == _segmentSplits[i];
            if (same) return;
            _segmentSplits.Clear();
            _segmentSplits.AddRange(_wantedSplits);
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colours = new List<Color32>();
            var triangles = new List<int>();
            int first = 0;
            for (int s = 0; s < _segmentSplits.Count; s++)
            {
                if (s == _segments.Count)
                {
                    _segments.Add(NewMesh("Bath faces " + s, _roomMaterial, SortingBase + 1 + s * 2, out var added));
                    _segmentRenderers.Add(added);
                }
                vertices.Clear(); uv.Clear(); colours.Clear(); triangles.Clear();
                for (int i = first; i < _segmentSplits[s]; i++)
                {
                    var f = _faces[i];
                    Quad(vertices, triangles, f.A, f.B, f.C, f.D);
                    uv.Add(f.Ua); uv.Add(f.Ub); uv.Add(f.Uc); uv.Add(f.Ud);
                    for (int k = 0; k < 4; k++) colours.Add(f.Colour);
                }
                first = _segmentSplits[s];
                var mesh = _segments[s];
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                _segmentRenderers[s].enabled = vertices.Count > 0;
            }
            for (int s = _segmentSplits.Count; s < _segments.Count; s++) _segmentRenderers[s].enabled = false;
        }

        private void PresentActor(Actor actor, Vector3 right, Vector3 up, int sortingOrder)
        {
            if (!actor.View)
            {
                actor.Material = NewMaterial(actor.Texture, true);
                actor.Mesh = NewMesh("Bath actor", actor.Material, sortingOrder, out actor.Renderer);
                actor.View = actor.Renderer.gameObject;
            }
            actor.Renderer.sortingOrder = sortingOrder;
            var frame = actor.Frame;
            float unit = 1f / (SpritePixelsPerUnit * actor.PixelScale);
            float left = -actor.Pivot.x * frame.width * unit, bottom = -actor.Pivot.y * frame.height * unit;
            float across = frame.width * unit, tall = frame.height * unit;
            if (actor.Flip) left = -(1f - actor.Pivot.x) * frame.width * unit;
            Vector3 anchor = World(actor.Position) + Vector3.up * actor.VerticalOffset;
            Vector3 a = anchor + right * left + up * (bottom + tall);
            Vector3 c = anchor + right * left + up * bottom;
            actor.Mesh.Clear();
            actor.Mesh.vertices = new[] { a, a + right * across, c, c + right * across };
            float w = actor.Texture.width, h = actor.Texture.height;
            float u0 = frame.x / w, u1 = (frame.x + frame.width) / w;
            if (actor.Flip) (u0, u1) = (u1, u0);
            float top = 1f - frame.y / h, low = 1f - (frame.y + frame.height) / h;
            actor.Mesh.uv = new[] { new Vector2(u0, top), new Vector2(u1, top), new Vector2(u0, low), new Vector2(u1, low) };
            var white = new Color32(255, 255, 255, 255);
            actor.Mesh.colors32 = new[] { white, white, white, white };
            actor.Mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };
            actor.Mesh.RecalculateBounds();
        }

        /// <summary>Native projection (focal length 512 on 320x240); other aspect ratios get black borders.</summary>
        private void PresentCamera(Camera camera)
        {
            if (!camera) return;
            var rotation = Quaternion.Euler(CameraElevation, 0f, 0f);
            float aspect = Mathf.Max(.1f, camera.aspect);
            float halfY = HalfHeight / ProjectionDistance, halfX = HalfWidth / ProjectionDistance;
            float tangent = halfY * Mathf.Max(1f, halfX / halfY / aspect);
            camera.orthographic = false;
            camera.fieldOfView = 2f * Mathf.Atan(tangent) * Mathf.Rad2Deg;
            camera.transform.SetPositionAndRotation(
                World(_focus) - rotation * Vector3.forward * (ViewDistance / UnitsPerWorld), rotation);

            float distance = Mathf.Max(1f, camera.nearClipPlane * 2f);
            float extent = tangent * Mathf.Max(1f, aspect) * 1.5f;
            if (!_barsView)
            {
                _bars = NewMesh("Bath screen borders", _roomMaterial, SortingBase + 100, out var renderer);
                _barsView = renderer.transform;
            }
            _barsView.SetPositionAndRotation(camera.transform.position, rotation);
            if (Mathf.Approximately(extent, _barsExtent)) return;
            _barsExtent = extent;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Border(float x0, float y0, float x1, float y1) => Quad(vertices, triangles,
                new Vector3(x0, y1, 1f) * distance, new Vector3(x1, y1, 1f) * distance,
                new Vector3(x0, y0, 1f) * distance, new Vector3(x1, y0, 1f) * distance);
            Border(-extent, -extent, -halfX, extent);
            Border(halfX, -extent, extent, extent);
            Border(-halfX, halfY, halfX, extent);
            Border(-halfX, -extent, halfX, -halfY);
            var uv = new Vector2[vertices.Count];
            var colours = new Color32[vertices.Count];
            Vector2 black = AtlasUv(_data.blackX, _data.blackY);
            for (int i = 0; i < uv.Length; i++) { uv[i] = black; colours[i] = new Color32(255, 255, 255, 255); }
            _bars.Clear();
            _bars.SetVertices(vertices);
            _bars.uv = uv;
            _bars.colors32 = colours;
            _bars.SetTriangles(triangles, 0);
            _bars.RecalculateBounds();
        }

        public void Dispose()
        {
            if (_root) Release(_root);
            foreach (var asset in _assets)
                if (asset) Release(asset);
            _assets.Clear();
        }

        private static void Release(UnityEngine.Object value)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
