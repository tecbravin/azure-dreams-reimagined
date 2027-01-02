using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>
    /// Reimagined: a soft additive glow behind an object (rare items, eggs, quest items, tower braziers).
    /// A camera-facing quad drawn with Shaders/DustMote (radial falloff from the UVs), kept at a fixed
    /// world size whatever the parent's scale, pulsing slowly. Not part of the original game.
    /// The bright halos (rare items) are drawn by AzurePostProcessFeature at screen resolution instead
    /// (Shaders/RareGlow), because inside the 480p/240p grid they looked blocky; their sprites are the
    /// fallback for when that pass does not run.
    /// </summary>
    public sealed class GlowHalo : MonoBehaviour
    {
        private static Sprite _sprite;
        private static Material _material, _hdrMaterial, _coreMaterial;
        private SpriteRenderer _renderer;
        private Color _color;
        private Vector3 _screenColor;
        private float _size, _phase, _pulse, _flicker = 1f;

        /// <summary>Glows the screen-resolution pass can draw in one frame (array size in RareGlow.shader).</summary>
        public const int MaxScreenGlows = 16;
        private const float ScreenRadiusScale = .73f;
        private static readonly List<GlowHalo> ScreenHalos = new();
        private Renderer _parentRenderer;
        private GlowHalo _core;
        private bool _screen;
        private int _screenFrame = -10;

        /// <param name="bright">Rare-item glow with a twinkle, smooth at screen resolution (HDR sprite glow plus hot core as fallback).</param>
        public static GlowHalo Attach(Transform parent, Color color, float worldSize, float pulse = 0.18f, Vector3 offset = default,
            bool bright = false)
        {
            if (!parent || !Material()) return null;
            var halo = Create(parent, "Glow halo", bright ? _hdrMaterial : _material, color, worldSize, pulse, offset, 2.1f);
            if (bright && halo && !parent.Find("Glow halo core"))
            {
                var core = Create(parent, "Glow halo core", _coreMaterial, new Color(1f, .95f, .8f, .9f), worldSize * .5f, .35f, offset, 3.7f);
                if (core)
                {
                    core._twinkle = core._screen = true;
                    halo._core = core;
                }
            }
            if (bright && halo && !ScreenHalos.Contains(halo))
            {
                halo._screen = true;
                halo._parentRenderer = parent.GetComponent<Renderer>();
                ScreenHalos.Add(halo);
            }
            return halo;
        }

        private float _pickupPulse;
        internal void SetPickupLight(float intensity, float pulse)
        {
            _flicker = intensity;
            _pickupPulse = pulse;
            if (_core) _core._flicker = intensity;
        }

        private bool _twinkle;
        private float _speed = 2.1f;

        private static GlowHalo Create(Transform parent, string name, Material material, Color color, float worldSize, float pulse,
            Vector3 offset, float speed)
        {
            var existing = parent.Find(name);
            if (existing && existing.TryGetComponent<GlowHalo>(out var old)) return old;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = parent.position + offset;
            var halo = go.AddComponent<GlowHalo>();
            halo._renderer = go.AddComponent<SpriteRenderer>();
            halo._renderer.sprite = Sprite();
            halo._renderer.sharedMaterial = material;
            halo._renderer.sortingOrder = -2; // behind the item it surrounds (items draw at -1, actors at 0)
            halo._speed = speed;
            halo._color = color;
            halo._screenColor = new Vector3(Mathf.Pow(color.r, 1.25f), Mathf.Pow(color.g, 1.25f), Mathf.Pow(color.b, 1.25f));
            halo._size = worldSize;
            halo._pulse = pulse;
            halo._phase = (parent.position.x * 1.7f + parent.position.z * 2.3f) % 6.283f;
            go.AddComponent<CameraFacingSprite>();
            halo.LateUpdate();
            return halo;
        }

        /// <summary>
        /// The bright halos this camera sees, for the screen-resolution pass: shape = viewport position,
        /// radius (fraction of the screen height), eye depth; colour = rgb x strength, sparkle. The sprites
        /// of the halos returned here stay hidden while the pass keeps asking for them.
        /// </summary>
        public static int CollectScreenGlows(Camera camera, Vector4[] shapes, Vector4[] colors) =>
            CollectScreenGlows(camera, shapes, colors, out _);

        public static int CollectScreenGlows(Camera camera, Vector4[] shapes, Vector4[] colors, out Vector4 bounds)
        {
            bounds = new Vector4(1f, 1f, 0f, 0f);
            if (!camera || camera.orthographic) return 0;
            int count = 0, limit = Mathf.Min(MaxScreenGlows, Mathf.Min(shapes.Length, colors.Length));
            float tangent = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float time = Time.time;
            float minX = 1f, minY = 1f, maxX = 0f, maxY = 0f;
            for (int i = ScreenHalos.Count - 1; i >= 0; i--)
            {
                var halo = ScreenHalos[i];
                if (!halo) { ScreenHalos.RemoveAt(i); continue; }
                if (count >= limit || !halo.isActiveAndEnabled || !halo._renderer || !halo._renderer.enabled) continue;
                if (halo._parentRenderer && !halo._parentRenderer.enabled) continue;
                if ((camera.cullingMask & (1 << halo.gameObject.layer)) == 0) continue;
                var view = camera.WorldToViewportPoint(halo.transform.position);
                if (view.z <= .5f) continue;
                float wave = Mathf.Sin(time * halo._speed + halo._phase);
                float radius = halo._size * ScreenRadiusScale * (1f + .08f * wave) / (2f * view.z * tangent);
                float radiusX = radius / Mathf.Max(.01f, camera.aspect);
                if (view.x < -radiusX || view.x > 1f + radiusX || view.y < -radius || view.y > 1f + radius) continue;
                if (view.x - radiusX < minX) minX = view.x - radiusX;
                if (view.y - radius < minY) minY = view.y - radius;
                if (view.x + radiusX > maxX) maxX = view.x + radiusX;
                if (view.y + radius > maxY) maxY = view.y + radius;
                float strength = halo._color.a / .6f * (.88f + .12f * wave) * halo._flicker;
                float cycle = Mathf.Repeat(time * .45f + halo._phase, 1f);
                float sparkle = .25f + .5f * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(cycle - .5f) * 7f);
                shapes[count] = new Vector4(view.x, view.y, radius, view.z);
                // A slightly deeper colour than the sprite's: screen blending washes it out a little.
                colors[count] = new Vector4(halo._screenColor.x * strength,
                    halo._screenColor.y * strength, halo._screenColor.z * strength, Mathf.Max(sparkle, halo._pickupPulse) * Mathf.Min(1f, halo._flicker));
                halo._screenFrame = Time.frameCount;
                if (halo._core) halo._core._screenFrame = Time.frameCount;
                count++;
            }
            if (count > 0)
                bounds = new Vector4(Mathf.Clamp01(minX), Mathf.Clamp01(minY), Mathf.Clamp01(maxX), Mathf.Clamp01(maxY));
            return count;
        }

        /// <summary>Extra brightness factor (e.g. a brazier's light flicker).</summary>
        public void SetFlicker(float flicker) => _flicker = flicker;

        private static Material Material()
        {
            if (_material) return _material;
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return null;
            _material = new Material(shader) { name = "Glow halo (runtime)", hideFlags = HideFlags.DontSave };
            _hdrMaterial = new Material(shader) { name = "Glow halo HDR (runtime)", hideFlags = HideFlags.DontSave };
            _material.SetFloat("_Ring", -1f);
            _hdrMaterial.SetFloat("_Ring", -1f);
            _hdrMaterial.SetFloat("_Boost", 2.2f);
            _coreMaterial = new Material(shader) { name = "Glow halo core (runtime)", hideFlags = HideFlags.DontSave };
            _coreMaterial.SetFloat("_Boost", 3.5f);
            _coreMaterial.SetFloat("_Core", 1f);
            return _material;
        }

        private static Sprite Sprite()
        {
            if (_sprite) return _sprite;
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Glow halo", hideFlags = HideFlags.DontSave };
            var white = new Color32[16];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(white);
            texture.Apply(false);
            _sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4f);
            _sprite.hideFlags = HideFlags.DontSave;
            return _sprite;
        }

        private void LateUpdate()
        {
            if (!_renderer) return;
            if (_screen)
            {
                bool hiddenByScreenPass = Time.frameCount - _screenFrame <= 2;
                _renderer.forceRenderingOff = hiddenByScreenPass;
                if (hiddenByScreenPass) return;
            }
            var parentScale = transform.parent ? transform.parent.lossyScale : Vector3.one;
            float wave = 1f + Mathf.Sin(Time.time * _speed + _phase) * _pulse;
            float size = _size * wave;
            transform.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(parentScale.x)),
                size / Mathf.Max(.0001f, Mathf.Abs(parentScale.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(parentScale.z)));
            var c = _color;
            c.a *= Mathf.Clamp01((0.75f + 0.25f * wave) * _flicker);
            if (_twinkle)
            {
                // Short sparkle every few seconds, on top of the slow pulse.
                float cycle = Mathf.Repeat(Time.time * .45f + _phase, 1f);
                float sparkle = Mathf.Clamp01(1f - Mathf.Abs(cycle - .5f) * 14f);
                c.a = Mathf.Clamp01(c.a * (.55f + .45f * sparkle * 2f));
            }
            _renderer.color = c;
        }
    }
}
