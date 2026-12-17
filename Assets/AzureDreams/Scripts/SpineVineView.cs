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
        private static readonly Sprite[,] _artSprites = new Sprite[2, 5]; // style, wall/hold/trail/sprout/break
        private static Material _material;
        private static Texture2D _bark;

        private float _delay, _age;
        private Sprite _wallArt;
        private SpriteRenderer _artRenderer, _trailRenderer;
        private bool _breaking;

        internal void Initialize(bool hold, int seed, float delay)
        {
            _delay = delay;
            _wallArt = ArtSprite(hold ? 1 : 0);
            var meshFilter = GetComponent<MeshFilter>();
            meshFilter.sharedMesh = _wallArt ? null : Shape(hold ? Shapes : (seed & int.MaxValue) % Shapes);
            if (!_wallArt && !_material && AssetMode.Load<Shader>("Shaders/TowerObstacleSurface") is { } shader)
            {
                if (!_bark) _bark = Bark();
                _material = new Material(shader) { name = "Spine vine", mainTexture = _bark, hideFlags = HideFlags.DontSave };
            }
            var meshRenderer = GetComponent<MeshRenderer>();
            if (_wallArt)
            {
                // Generated cutouts replace the blockout mesh while retaining the native cell-by-cell growth timing.
                meshRenderer.enabled = false;
                var artObject = new GameObject("Spine vine art");
                artObject.transform.SetParent(transform, false);
                artObject.transform.localPosition = new Vector3(0f, 0.006f, 0f);
                artObject.transform.localScale = hold
                    ? new Vector3(0.78f, 0.34f, 1f)
                    : new Vector3(1.08f, 1f, 1f);
                _artRenderer = artObject.AddComponent<SpriteRenderer>();
                _artRenderer.sprite = hold ? _wallArt : ArtSprite(3) ?? _wallArt;
                _artRenderer.sortingOrder = 0;
                if (!hold)
                {
                    _artRenderer.flipX = (seed & 1) != 0;
                    artObject.transform.localScale = new Vector3(1.08f, 0.96f + Hash(seed * 17 + 7) * 0.08f, 1f);
                }
                if (!hold && ArtSprite(2) is { } trail)
                {
                    var ground = new GameObject("SpineWall ground trail");
                    ground.transform.SetParent(transform, false);
                    ground.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                    ground.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    ground.transform.localScale = Vector3.one * 0.9f;
                    _trailRenderer = ground.AddComponent<SpriteRenderer>();
                    _trailRenderer.sprite = trail;
                    _trailRenderer.sortingOrder = -1;
                    _trailRenderer.enabled = false;
                }
            }
            else if (_material) meshRenderer.sharedMaterial = _material;
            if (Application.isPlaying) transform.localScale = new Vector3(1f, 0.001f, 1f);
        }

        /// <summary>Starts a short break burst when the obstacle loses its last hit point.</summary>
        internal float BeginBreak()
        {
            if (_breaking) return BreakSeconds;
            _breaking = true;
            _delay = 0f;
            _age = 0f;
            if (_artRenderer)
            {
                if (ArtSprite(4) is { } burst) _artRenderer.sprite = burst;
                _artRenderer.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                _artRenderer.transform.localScale = Vector3.one * 1.12f;
            }
            if (_trailRenderer) _trailRenderer.enabled = false;
            enabled = true;
            return BreakSeconds;
        }

        private static Sprite ArtSprite(int kind)
        {
            int style = AssetMode.IsReimagined ? 0 : 1;
            if (_artSprites[style, kind]) return _artSprites[style, kind];
            string file = kind switch
            {
                0 => "SpineVine", 1 => "VineHold", 2 => "SpineVineTrail",
                3 => "SpineVineSprout", _ => "SpineVineBreak"
            };
            string path = "Tower/Retail/Obstacles/" + file;
            var texture = AssetMode.Load<Texture2D>(path);
            if (!texture) return null;
            _artSprites[style, kind] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                kind == 2 || kind == 4 ? Vector2.one * 0.5f : new Vector2(0.5f, 0f),
                texture.width, 0, SpriteMeshType.FullRect);
            _artSprites[style, kind].name = file + (style == 0 ? " redesigned" : " classic");
            _artSprites[style, kind].hideFlags = HideFlags.DontSave;
            return _artSprites[style, kind];
        }

        /// <summary>Builds the shared shapes ahead of the first cast (floor setup).</summary>
        internal static void Prewarm()
        {
            if (ArtSprite(0) && ArtSprite(1) && ArtSprite(2) && ArtSprite(3) && ArtSprite(4)) return;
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
            if (_artRenderer && t >= 0.65f && _wallArt) _artRenderer.sprite = _wallArt;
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

        private static Texture2D Bark()
        {
            var colors = new[]
            {
                new Color32(44, 74, 30, 255), new Color32(66, 106, 40, 255), new Color32(92, 138, 52, 255), new Color32(58, 92, 36, 255),
                new Color32(216, 198, 138, 255) // last row: thorns
            };
            var texture = new Texture2D(4, 8, TextureFormat.RGBA32, false)
            {
                name = "Spine vine bark", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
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
                const int stems = 6;
                for (int i = 0; i < stems; i++)
                {
                    float angle = (i + Hash(seed + i) * .6f) * Mathf.PI * 2f / stems, height = i == 0 ? 1.25f : .75f + Hash(seed * 3 + i) * .45f;
                    float twist = 2.2f + Hash(seed * 5 + i) * 1.6f, reach = i == 0 ? .05f : .30f;
                    Stem(t =>
                    {
                        float around = angle + t * twist, radius = reach * (1f - t * .55f) + .07f * Mathf.Sin(t * 9f + i);
                        return new Vector3(Mathf.Cos(around) * radius, t * height - .02f, Mathf.Sin(around) * radius);
                    }, i == 0 ? .085f : .062f, 12);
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
                var thorns = new List<(Vector3 At, Vector3 Out, Vector3 Along, float Radius)>(); // added after the rings
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments;
                    var center = path(t);
                    var forward = (path(Mathf.Min(1f, t + .01f)) - path(Mathf.Max(0f, t - .01f))).normalized;
                    var right = Vector3.Cross(Mathf.Abs(forward.y) > .95f ? Vector3.forward : Vector3.up, forward).normalized;
                    var up = Vector3.Cross(forward, right);
                    float radius = thickness * (1f - t * .82f);
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        vertices.Add(center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
                        uvs.Add(new Vector2((i + .5f) / sides, (s * 2 % 7 + .5f) / 8f));
                    }
                    if (s == segments) break;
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
