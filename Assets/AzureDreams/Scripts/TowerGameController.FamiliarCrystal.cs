using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        /// <summary>Genus of a familiar for its crystal colour (same rule as FamiliarPalette).</summary>
        private int CrystalElement(AzureDreams.Core.ActorRecord actor)
        {
            int element = actor == null ? 0 : actor.Flags14 & 7;
            return element is 1 or 2 or 4 ? element : actor == null ? 0 : UnitProfile(actor.Species)?.nativeElement ?? 0;
        }

        /// <summary>
        /// The crystal a familiar enters to orbit Koh (elevator and return magic), after
        /// create/update_orbiting_teleport_effect and draw_linked_mesh_chain: an octahedron (D_800DF630)
        /// grows around the familiar in 16 ticks of 30 Hz, shrinking it, then circles Koh one tile away,
        /// bobbing up to two tiles above his feet and spinning. It is drawn half transparent (PS1 blend 0),
        /// so the familiar stays visible inside, with the hue of its genus and saturation from vertex depth.
        /// </summary>
        private sealed class FamiliarCrystal
        {
            private const float Unit = 1f / 64f;          // 64 native units = 1 tile
            private const float GrowTicks = 16f;
            private const float RootHeight = 0.55f;       // actor root above its feet
            private const float InsideScale = 0.5f;       // retail familiar scale 0x800
            // Remake adjustment: tall sprite sheets shrink a little further so they stay inside.
            private const float InsideHeight = 0.9f, SmallestScale = 0.35f;
            private static readonly Vector3 Centre = new Vector3(0f, 16f, 0f) * Unit;

            private readonly Transform _familiar;
            private readonly Vector3 _startPosition, _startScale;
            private readonly Vector3? _landing;
            private readonly float _insideScale, _hue;
            private readonly GameObject _view;
            private readonly Mesh _mesh;
            private readonly Material _material;
            private readonly Vector3[] _vertices;
            private readonly Color[] _colors = new Color[6];
            private readonly Rendering.ActorGroundShadow _shadow;
            private readonly bool _shadowWasHidden;
            private Vector3 _position;
            private float _angle, _age, _clock, _yaw;

            internal FamiliarCrystal(GameObject familiar, int slot, int element, Vector3? landing = null)
            {
                _familiar = familiar.transform;
                _startPosition = _familiar.position;
                _landing = landing;
                _startScale = _familiar.localScale;
                _position = _startPosition + Vector3.down * RootHeight;
                _angle = slot * 0x800;
                _clock = Random.Range(0, 128);
                // actor_event_values: no genus yellow (0x100), fire red (0), water blue (0x400), wind green (0x200).
                _hue = (element == 1 ? 0 : element == 2 ? 0x400 : element == 4 ? 0x200 : 0x100) / (float)0x600;

                float height = 0f;
                int order = 0;
                foreach (var renderer in familiar.GetComponentsInChildren<Renderer>(false))
                {
                    if (!renderer.enabled) continue;
                    height = Mathf.Max(height, Rendering.SpriteCells.World(renderer).size.y);
                    order = Mathf.Max(order, renderer.sortingOrder);
                }
                _insideScale = height > 0f ? Mathf.Clamp(InsideHeight / height, SmallestScale, InsideScale) : InsideScale;
                // No floor shadow travels with the floating familiar (it would jump onto walls).
                if (familiar.TryGetComponent(out _shadow))
                {
                    _shadowWasHidden = _shadow.ContactOverride;
                    _shadow.ContactOverride = true;
                }

                // Ring of radius 24 at height 16, tips at 52 and -20 (native units).
                _vertices = new[]
                {
                    new Vector3(0f, 52f, 0f) * Unit, new Vector3(0f, -20f, 0f) * Unit,
                    new Vector3(-24f, 16f, 0f) * Unit, new Vector3(0f, 16f, 24f) * Unit,
                    new Vector3(24f, 16f, 0f) * Unit, new Vector3(0f, 16f, -24f) * Unit,
                };
                var triangles = new List<int>(24);
                for (int face = 0; face < 8; face++)
                {
                    int a = face < 4 ? 0 : 1, b = 2 + face % 4, c = 2 + (face + 1) % 4;
                    var normal = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
                    // Outward winding: only front faces are drawn, as with the retail NormalClip.
                    if (Vector3.Dot(normal, (_vertices[a] + _vertices[b] + _vertices[c]) / 3f - Centre) < 0f) (b, c) = (c, b);
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                }
                _mesh = new Mesh { name = "Familiar crystal" };
                _mesh.MarkDynamic();
                _mesh.vertices = _vertices;
                _mesh.uv = new Vector2[_vertices.Length];
                _mesh.colors = _colors;
                _mesh.SetTriangles(triangles, 0);

                var shader = Resources.Load<Shader>("Shaders/ReturnMagic");
                if (!shader) shader = Shader.Find("AzureDreams/ReturnMagic");
                _material = new Material(shader) { name = "Familiar crystal", mainTexture = Texture2D.whiteTexture };
                _material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                _material.renderQueue = 3100;                 // over the familiar inside it

                _view = new GameObject("Familiar crystal");
                _view.AddComponent<MeshFilter>().sharedMesh = _mesh;
                SpellGlow.Attach(_view, Color.HSVToRGB(_hue, .7f, 1f), .42f, 2.4f, .3f);
                var view = _view.AddComponent<MeshRenderer>();
                view.sharedMaterial = _material;
                view.sortingOrder = order;
                view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view.receiveShadows = false;
                _view.transform.localScale = Vector3.zero;
            }

            /// <summary>Moves the crystal by a (fractional) number of 30 Hz ticks and redraws it.</summary>
            internal void Advance(float ticks, Vector3 kohFeet, Camera camera)
            {
                _clock += ticks;
                _yaw -= 0x80 * ticks;
                // update_orbiting_teleport_effect, mode 3: 32 grow, 32 orbit, 16 land, 16 dissolve.
                float grow = _landing.HasValue ? 32f : GrowTicks;
                float previous = _age;
                _age += ticks;
                float orbitEnd = _landing.HasValue ? 64f : float.PositiveInfinity;
                float orbitTicks = Mathf.Min(_age, orbitEnd) - Mathf.Max(previous, grow);
                for (float left = orbitTicks; left > 0f; left -= 1f)
                {
                    float step = Mathf.Min(left, 1f);
                    float radians = _angle * Mathf.PI * 2f / 4096f;
                    float bob = (Mathf.Sin(_clock * 32f * Mathf.PI * 2f / 4096f) * 64f + 64f) * Unit;
                    var target = kohFeet + new Vector3(Mathf.Cos(radians), bob, Mathf.Sin(radians));
                    _position = Vector3.Lerp(_position, target, 1f - Mathf.Pow(0.75f, step));
                    _angle += (0x40 + Random.Range(0, 32)) * step;
                }

                float grown = Mathf.Clamp01(_age / grow);
                if (_landing.HasValue && _age > 64f)
                {
                    float remaining = 80f - Mathf.Max(previous, 64f);
                    if (remaining > 0f)
                        _position = Vector3.Lerp(_position, _landing.Value - Vector3.up * RootHeight,
                            (_age - Mathf.Max(previous, 64f)) / remaining);
                    grown = Mathf.Clamp01((96f - _age) / 16f);
                }
                if (_familiar)
                {
                    float scaleT = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, grown) : grown;
                    float scale = Mathf.Lerp(1f, _insideScale, scaleT);
                    _familiar.localScale = _startScale * scale;
                    _familiar.position = _position + Vector3.up * (RootHeight * scale);
                }
                if (!_view) return;
                var view = _view.transform;
                view.SetPositionAndRotation(_position, Quaternion.Euler(0f, _yaw * 360f / 4096f, 0f));
                // Starts as a tall sliver (height 0x2000) and settles at 1:1:1.
                view.localScale = new Vector3(grown, 2f - grown, grown);

                var forward = camera ? camera.transform.forward : Vector3.forward;
                var centre = view.TransformPoint(Centre);
                for (int i = 0; i < _vertices.Length; i++)
                {
                    // shade = 0x100 - flash - (centre depth - vertex depth) * 32, in depth units of 4.
                    float nearer = Vector3.Dot(centre - view.TransformPoint(_vertices[i]), forward);
                    float shade = Mathf.Clamp(256f - 1024f * (1f - grown) - nearer * 512f, 32f, 255f);
                    var color = Color.HSVToRGB(_hue, shade / 255f, 1f);
                    color.a = 0.5f;
                    _colors[i] = color;
                }
                _mesh.colors = _colors;
            }

            /// <summary>Removes the crystal and gives the familiar back its place and size.</summary>
            internal void Release()
            {
                if (_familiar)
                {
                    _familiar.position = _landing ?? _startPosition;
                    _familiar.localScale = _startScale;
                }
                if (_shadow) _shadow.ContactOverride = _shadowWasHidden;
                if (_view)
                {
                    _view.SetActive(false);
                    Object.Destroy(_view);
                }
                Object.Destroy(_mesh);
                Object.Destroy(_material);
            }
        }
    }
}
