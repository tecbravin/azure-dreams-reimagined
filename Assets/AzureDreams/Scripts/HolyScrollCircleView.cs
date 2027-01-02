using UnityEngine;

namespace AzureDreamsReimagined
{
    // dungeon/effect/dispatch.c create_central_and_child_effects, draw callback
    // 0x800D0774 -> transform_sprite_parts_to_quads. The tile root is rotated +90 X.
    [DisallowMultipleComponent]
    public sealed class HolyScrollCircleView : MonoBehaviour
    {
        private const int LightCount = 11;
        private const float Degrees = 360f / 4096f;
        private sealed class SpriteSet
        {
            internal Sprite Center, Light;
            internal Material Beam, DarkBeam, Floor;
            internal int Users;

            internal bool Acquire()
            {
                if (Users == 0)
                {
                    var center = AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/HolyScrollCenter");
                    var beam = AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/HolyScrollBeam");

                    var beamShader = AssetMode.Load<Shader>("Shaders/HolyBeam");
                    if (!center || !beam || !beamShader) return false;
                    // Center (-8,-14) minus origin (-1,-5). Child extends from x=-16 to +48.
                    Center = Sprite.Create(center, new Rect(0, 0, center.width, center.height), new Vector2(7f/16, 7f/16), center.width, 0, SpriteMeshType.FullRect);
                    Light = Sprite.Create(beam, new Rect(0, 0, beam.width, beam.height), new Vector2(.25f, 0), beam.width, 0, SpriteMeshType.FullRect);

                    Floor = new Material(beamShader) { hideFlags = HideFlags.HideAndDontSave };
                    Floor.SetFloat("_Disc", 1f);
                    Beam = new Material(beamShader) { hideFlags = HideFlags.HideAndDontSave };
                    // dispatch.c negative height sets TPAGE 0x40 (background minus foreground).
                    DarkBeam = new Material(Beam) { hideFlags = HideFlags.HideAndDontSave };
                    DarkBeam.SetFloat("_BlendOp", (float)UnityEngine.Rendering.BlendOp.ReverseSubtract);
                }
                Users++;
                return true;
            }

            internal void Release()
            {
                if (--Users != 0) return;
                Dispose(Center);
                Dispose(Light);

                Dispose(Beam);
                Dispose(DarkBeam);
                Dispose(Floor);
                Center = Light = null;
                Floor = Beam = DarkBeam = null;
            }

            private static void Dispose(Object value)
            {
                if (Application.isPlaying) Object.Destroy(value);
                else Object.DestroyImmediate(value);
            }
        }

        private static readonly SpriteSet ClassicSprites = new();
        private static readonly SpriteSet HdSprites = new();
        private SpriteSet _sprites;
        private bool _malicious;

        internal void SetMalicious()
        {
            _malicious = true;
            if (_sprites == null) return;
            foreach (var light in _lights) light.sharedMaterial = _sprites.DarkBeam;
        }
        private readonly SpriteRenderer[] _lights = new SpriteRenderer[LightCount];
        private readonly Transform[] _strips = new Transform[LightCount];
        private SpriteRenderer _center;
        private Transform _disc;
        private float _elapsed;
        private int _tick;

        private void Awake()
        {
            _center = new GameObject("Holy Scroll center").AddComponent<SpriteRenderer>();
            _disc = _center.transform;
            _disc.SetParent(transform, false);
            _disc.localScale = new Vector3(.75f, .75f, 1);
            _center.sortingOrder = -1;
            _center.color = new Color(.5f, .5f, .5f, 1);
            for (int i = 0; i < LightCount; i++)
            {
                var light = new GameObject("Holy Scroll light").AddComponent<SpriteRenderer>();
                _lights[i] = light;
                var strip = _strips[i] = light.transform;
                strip.SetParent(transform, false);
                float angle = (0xEA7 - i * 0x155) * Degrees * Mathf.Deg2Rad;
                int x = Mathf.RoundToInt(Mathf.Cos(angle) * 4096) >> 7;
                int y = Mathf.RoundToInt(Mathf.Sin(angle) * 4096) >> 7;
                strip.localPosition = new Vector3(x / 64f, y / 64f, 0);
                strip.localRotation = Quaternion.Euler(0, 0, -(-0xAA7 + i * 0x155) * Degrees)
                                    * Quaternion.Euler(-90, 0, 0);
                light.sortingOrder = -1;
            }
            OnArtStyleChanged();
            DrawTick(0);
        }

        private void OnEnable()
        {
            AssetMode.Changed += OnArtStyleChanged;
            OnArtStyleChanged();
        }

        private void OnDisable() => AssetMode.Changed -= OnArtStyleChanged;

        private void OnDestroy()
        {
            _sprites?.Release();
            _sprites = null;
        }

        private void OnArtStyleChanged()
        {
            var next = AssetMode.IsClassic ? ClassicSprites : HdSprites;
            if (_sprites == next || !next.Acquire()) return;
            _center.sprite = next.Center;
            _center.sharedMaterial = next.Floor;
            foreach (var light in _lights)
            {
                light.sprite = next.Light;
                light.sharedMaterial = _malicious ? next.DarkBeam : next.Beam;
            }
            _sprites?.Release();
            _sprites = next;
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            int tick = Mathf.FloorToInt(_elapsed * 30f);
            if (tick != _tick) DrawTick(tick);
        }

        // screen/menu.c update_timed_tile_effect and update_pulsing_color_fade.
        // Evaluate from the absolute tick so dropped frames do not slow the pulse.
        private void DrawTick(int tick)
        {
            _tick = tick;
            _disc.localRotation = Quaternion.Euler(0, 0, -(tick & 63) * 64 * Degrees);
            for (int i = 0; i < LightCount; i++)
            {
                int start = 55 - 5 * i;
                int phase = (start + tick) & 63;
                float value = (phase < 32 ? phase + 16 : 48 - (phase & 31)) / 128f;
                int row = start - 4 * tick;
                if (row < 0) row = 128 + (row & 63);
                _lights[i].color = new Color(value, value, value, (row + 1) / 255f);
                // First callback clamps the default scale to 0x4000 (amount < 0x4001).
                int sy = tick == 0 ? 0x1000 : 0x4000;
                _strips[i].localScale = new Vector3(2f * 0x410 / 4096, sy / (4096f * 2) * 64 / 208, 1);
            }
        }
    }
}
