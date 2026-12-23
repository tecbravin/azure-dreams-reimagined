using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The thorny vines of the Mandara boss's SpineWall (remake art, both styles): a cluster of twisted stems that
    /// blocks a tile, or a low coil around the leg of the unit it holds. They sprout from the ground.
    /// </summary>
    public sealed class SpineVineView : MonoBehaviour
    {
        private const float GrowSeconds = 0.3f;
        private const float BreakSeconds = 0.28f;
        private const int Shapes = 4;

        // Shared by every vine: a SpineWall raises up to six at once and they pile up during the fight.
        private static readonly Mesh[] _meshes = new Mesh[Shapes + 1]; // the last one is the leg hold
        private static readonly Sprite[,] _artSprites = new Sprite[2, 2]; // style, trail/break
        private static Material _material;
        private static Texture2D _bark, _skin;
        private static Material _trunkMaterial;

        private float _delay, _age;
        private MeshRenderer _body;
        private SpriteRenderer _artRenderer, _trailRenderer;
        private bool _breaking;

        /// <param name="trunk">Gonphanto's Capture: the same coil as the vine's hold, as a lilac trunk.</param>
        internal void Initialize(bool hold, int seed, float delay, bool trunk = false)
        {
            _delay = delay;
            _body = GetComponent<MeshRenderer>();
            GetComponent<MeshFilter>().sharedMesh = Shape(hold ? Shapes : (seed & int.MaxValue) % Shapes);
            if (!_material && AssetMode.Load<Shader>("Shaders/TowerObstacleSurface") is { } shader)
            {
                if (!_bark) _bark = Bark();
                _material = new Material(shader) { name = "Spine vine", mainTexture = _bark, hideFlags = HideFlags.DontSave };
            }
            if (trunk && _material && !_trunkMaterial)
            {
                if (!_skin) _skin = Skin();
                _trunkMaterial = new Material(_material) { name = "Capture trunk", mainTexture = _skin, hideFlags = HideFlags.DontSave };
            }
            if (_material) _body.sharedMaterial = trunk ? _trunkMaterial : _material;
            _body.enabled = !Application.isPlaying || delay <= 0f;
            if (!hold && ArtSprite(false) is { } trail)
            {
                var ground = new GameObject("SpineWall ground trail");
                ground.transform.SetParent(transform, false);
                ground.transform.localPosition = Vector3.up * .015f;
                ground.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ground.transform.localScale = Vector3.one * .9f;
                _trailRenderer = ground.AddComponent<SpriteRenderer>();
                _trailRenderer.sprite = trail;
                _trailRenderer.sortingOrder = -1;
                _trailRenderer.enabled = false;
            }
            if (Application.isPlaying) transform.localScale = new Vector3(1f, 0.001f, 1f);
        }

        /// <summary>Starts a short break burst when the obstacle loses its last hit point.</summary>
        internal float BeginBreak()
        {
            if (_breaking) return BreakSeconds;
            _breaking = true;
            _delay = 0f;
            _age = 0f;
            if (ArtSprite(true) is { } burst)
            {
                _body.enabled = false;
                _artRenderer = new GameObject("Thorn burst").AddComponent<SpriteRenderer>();
                _artRenderer.transform.SetParent(transform, false);
                _artRenderer.sprite = burst;
                _artRenderer.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                _artRenderer.transform.localScale = Vector3.one * 1.12f;
            }
            if (_trailRenderer) _trailRenderer.enabled = false;
            enabled = true;
            return BreakSeconds;
        }

        private static Sprite ArtSprite(bool burst)
        {
            int kind = burst ? 1 : 0;
            int style = AssetMode.IsReimagined ? 0 : 1;
            if (_artSprites[style, kind]) return _artSprites[style, kind];
            string file = burst ? "SpineVineBreak" : "SpineVineTrail";
            string path = "Tower/Retail/Obstacles/" + file;
            var texture = AssetMode.Load<Texture2D>(path);
            if (!texture) return null;
            _artSprites[style, kind] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                Vector2.one * 0.5f,
                texture.width, 0, SpriteMeshType.FullRect);
            _artSprites[style, kind].name = file + (style == 0 ? " redesigned" : " classic");
            _artSprites[style, kind].hideFlags = HideFlags.DontSave;
            return _artSprites[style, kind];
        }

        /// <summary>Builds the shared shapes ahead of the first cast (floor setup).</summary>
        internal static void Prewarm()
        {
            ArtSprite(false);
            ArtSprite(true);
            for (int i = 0; i <= Shapes; i++) Shape(i);
        }

        private static Mesh Shape(int index)
        {
            if (!_meshes[index])
            {
                _meshes[index] = Build(index == Shapes, index * 7 + 3);
                _meshes[index].hideFlags = HideFlags.DontSave;
            }
            return _meshes[index];
        }

        private void Update()
        {
            if (_breaking)
            {
                _age += Time.deltaTime;
                float broken = Mathf.Clamp01(_age / BreakSeconds);
                if (_artRenderer)
                {
                    _artRenderer.color = new Color(1f, 1f, 1f, 1f - broken);
                    transform.localScale = Vector3.one * (1f + broken * 0.08f);
                }
                else transform.localScale = new Vector3(1f, Mathf.Max(0.001f, 1f - broken), 1f);
                if (broken >= 1f) enabled = false;
                return;
            }
            if ((_delay -= Time.deltaTime) > 0f) return;
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / GrowSeconds);
            transform.localScale = new Vector3(1f, Mathf.Max(0.001f, 1f - (1f - t) * (1f - t)), 1f);
            _body.enabled = true;
            if (_trailRenderer)
            {
                if (t < 0.82f)
                {
                    _trailRenderer.enabled = true;
                    float alpha = (1f - t / 0.82f) * 0.86f;
                    _trailRenderer.color = new Color(1f, 1f, 1f, alpha);
                }
                else _trailRenderer.enabled = false;
            }
            if (t >= 1f) enabled = false; // fully grown: nothing left to update
        }

        private static Texture2D Skin() => Pattern("Capture trunk skin", new[]
        {
            new Color32(0x74, 0x54, 0xCC, 255), new Color32(0x94, 0x78, 0xE8, 255), new Color32(0xB8, 0xA4, 0xF8, 255),
            new Color32(0x84, 0x66, 0xDA, 255), new Color32(0x94, 0x78, 0xE8, 255)
        });

        private static Texture2D Bark() => Pattern("Spine vine bark", new[]
            {
                new Color32(44, 74, 30, 255), new Color32(66, 106, 40, 255), new Color32(92, 138, 52, 255), new Color32(58, 92, 36, 255),
                new Color32(216, 198, 138, 255) // last row: thorns
            });

        private static Texture2D Pattern(string title, Color32[] colors)
        {
            var texture = new Texture2D(4, 8, TextureFormat.RGBA32, false)
            {
                name = title, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 4; x++)
                texture.SetPixel(x, y, y == 7 ? colors[4] : colors[(x * 2 + y * 3 + x * y) % 4]);
            texture.Apply();
            return texture;
        }

        private static Mesh Build(bool hold, int seed)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            if (hold)
            {
                // Two turns around the leg, rising from the ground.
                Stem(t => new Vector3(Mathf.Cos(t * 13f) * (.34f - t * .10f), .04f + t * .42f, Mathf.Sin(t * 13f) * (.34f - t * .10f)), .045f, 30);
                Stem(t => new Vector3(Mathf.Cos(t * 7f + 2.4f) * .36f, .03f + t * .20f, Mathf.Sin(t * 7f + 2.4f) * .36f), .035f, 16);
            }
            else
            {
                const int stems = 8;
                for (int i = 0; i < stems; i++)
                {
                    float angle = (i + Hash(seed + i) * .6f) * Mathf.PI * 2f / stems, height = i == 0 ? 1.25f : .75f + Hash(seed * 3 + i) * .45f;
                    float twist = 2.2f + Hash(seed * 5 + i) * 1.6f, reach = i == 0 ? .08f : .315f;
                    Stem(t =>
                    {
                        float around = angle + t * twist * ((i & 1) == 0 ? 1f : -1f), radius = reach * (1f - t * .35f) + .05f * Mathf.Sin(t * 9f + i);
                        return new Vector3(Mathf.Cos(around) * radius, t * height - .055f, Mathf.Sin(around) * radius);
                    }, i == 0 ? .125f : .092f, 16);
                }
                // Two low, interlocking brambles bind the upright stems to the tile.
                for (int ring = 0; ring < 2; ring++)
                {
                    Stem(t =>
                    {
                        float angle = t * 10f + ring * Mathf.PI;
                        float radius = .34f - .09f * t;
                        return new Vector3(Mathf.Cos(angle) * radius,
                            -.04f + t * .84f + .075f * Mathf.Sin(angle * 3f), Mathf.Sin(angle) * radius);
                    }, .075f, 32);
                }
            }
            var mesh = new Mesh { name = hold ? "Vine hold" : "Spine vines" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void Stem(System.Func<float, Vector3> path, float thickness, int segments)
            {
                const int sides = 5;
                int start = vertices.Count;
                Vector3 right = Vector3.zero;
                var thorns = new List<(Vector3 At, Vector3 Out, Vector3 Along, float Radius)>(); // added after the rings
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments;
                    var center = path(t);
                    var forward = (path(Mathf.Min(1f, t + .01f)) - path(Mathf.Max(0f, t - .01f))).normalized;
                    right = s > 0 ? Vector3.ProjectOnPlane(right, forward).normalized :
                        Vector3.Cross(Mathf.Abs(forward.y) > .95f ? Vector3.forward : Vector3.up, forward).normalized;
                    var up = Vector3.Cross(forward, right);
                    float radius = thickness * (1f - t * .82f);
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        vertices.Add(center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
                        uvs.Add(new Vector2((i + .5f) / sides, (s * 2 % 7 + .5f) / 8f));
                    }
                    if (s == segments)
                    {
                        int end = start + s * sides;
                        for (int k = 1; k < sides - 1; k++)
                            faces.AddRange(new[] { end, end + k, end + k + 1 });
                        break;
                    }
                    for (int i = 0; i < sides; i++)
                    {
                        int a = start + s * sides + i, b = start + s * sides + (i + 1) % sides;
                        faces.AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
                    }
                    if (s == 0 || s % 2 == 0) continue;
                    // A thorn on alternating sides.
                    float side = s * 2.4f;
                    var outward = right * Mathf.Cos(side) + up * Mathf.Sin(side);
                    thorns.Add((center + outward * radius * .6f, outward, forward, radius));
                }
                foreach (var thorn in thorns)
                    Thorn(thorn.At, thorn.Out, thorn.Along, Mathf.Max(.03f, thorn.Radius * .55f), thickness * 1.5f);
            }

            void Thorn(Vector3 at, Vector3 outward, Vector3 along, float width, float length)
            {
                var across = Vector3.Cross(outward, along);
                var corners = new[] { at + along * width, at - along * width * .5f + across * width * .8f, at - along * width * .5f - across * width * .8f };
                var tip = at + outward * length + along * length * .25f;
                for (int i = 0; i < 3; i++)
                {
                    int first = vertices.Count;
                    var a = corners[i];
                    var b = corners[(i + 1) % 3];
                    if (Vector3.Dot(Vector3.Cross(b - a, tip - a), (a + b + tip) / 3f - at) < 0f) (a, b) = (b, a);
                    vertices.Add(a); vertices.Add(b); vertices.Add(tip);
                    for (int k = 0; k < 3; k++) uvs.Add(new Vector2(.5f, 7.5f / 8f));
                    faces.AddRange(new[] { first, first + 1, first + 2 });
                }
            }
        }

        private static float Hash(int value) => Mathf.Repeat(Mathf.Sin(value * 12.9898f) * 43758.547f, 1f);
    }
}
