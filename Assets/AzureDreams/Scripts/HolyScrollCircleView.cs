using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Presentation for the Holy Scroll tile effect with shared soft glows.
    /// Native image crops remain research outputs until their draw geometry is recovered.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HolyScrollCircleView : MonoBehaviour
    {
        // Source: azure-dreams-decomp-master/src/dungeon/effect/dispatch.c,
        // create_central_and_child_effects (remaining = 0xB).
        private const int LightCount = 11;
        private const int TextureSize = 64;
        // Source centers at tile center + rcos/rsin(angle) >> 7; with a 64-unit
        // tile that is a half-tile radius. Unity visual extents are approximate.
        private const float RingRadius = 0.5f;
        // Original render size ratio is center 0x1800 : child 0x410 (about 6:1).
        private const float LightSize = 0.13f;
        private const float CenterSize = 0.78f;
        // The source uses a frame-based pulse callback; the pulse cadence is
        // approximate while preserving the existing presentation.
        private const float PulseSpeed = 4.1f;

        private sealed class SpriteSet
        {
            internal Sprite Center, Light;
            internal bool CenterTextureOwned, LightTextureOwned;
            internal int Users;
        }
        private static readonly SpriteSet ClassicSprites = new();
        private static readonly SpriteSet HdSprites = new();
        private SpriteSet _sprites;
        private bool _classic;

        private readonly SpriteRenderer[] _lightRenderers = new SpriteRenderer[LightCount];
        private readonly float[] _lightPhases = new float[LightCount];
        private SpriteRenderer _centerRenderer;
        private float _elapsed;
        private bool _registered;

        private void Awake()
        {
            _classic = AssetMode.IsClassic;
            _sprites = _classic ? ClassicSprites : HdSprites;
            EnsureSprites(_sprites, _classic);
            _sprites.Users++;
            _registered = true;

            _centerRenderer = CreateRenderer("Holy Scroll center", _sprites.Center, CenterSize);
            _centerRenderer.transform.localPosition = new Vector3(0f, 0f, -0.0015f);
            _centerRenderer.color = new Color(1f, 0.91f, 0.58f, 0.78f);

            // Source units are a 0x1000 revolution: preserve the exact original
            // start and step rather than rounding them to degrees.
            const int startAngle = 0xEA7;
            const int angleStep = 0x155;
            for (int i = 0; i < LightCount; i++)
            {
                int angleUnits = startAngle - i * angleStep;
                float angle = angleUnits * (Mathf.PI * 2f / 0x1000);
                float x = Mathf.Cos(angle) * RingRadius;
                float y = Mathf.Sin(angle) * RingRadius;
                var renderer = CreateRenderer("Holy Scroll light", _sprites.Light, LightSize);
                renderer.transform.localPosition = new Vector3(x, y, -0.002f);
                _lightRenderers[i] = renderer;

                // The original child frame advances by -5 per child. Staggering
                // their pulse phases preserves that traveling shimmer.
                _lightPhases[i] = (55f - i * 5f) * (Mathf.PI * 2f / 64f);
            }
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            float centerPulse = 0.70f + 0.16f * Mathf.Sin(_elapsed * PulseSpeed);
            _centerRenderer.color = PulseColor(centerPulse);

            for (int i = 0; i < LightCount; i++)
            {
                float pulse = 0.48f + 0.42f * Mathf.Sin(_elapsed * PulseSpeed + _lightPhases[i]);
                _lightRenderers[i].color = PulseColor(pulse);
            }
        }

        private Color PulseColor(float alpha)
        {
            if (_classic)
            {
                // dispatch.c:create_central_and_child_effects sets the native
                // render color to 0x404040 (RGB 64,64,64), not warm gold.
                const float sourceShade = 64f / 128f; // PS1 modulation128 is neutral.
                return new Color(sourceShade, sourceShade, sourceShade, alpha);
            }
            return new Color(1f, 0.9f, 0.57f, alpha);
        }

        private void OnDestroy()
        {
            if (!_registered) return;
            _registered = false;
            ReleaseSprites(_sprites);
            _sprites = null;
        }

        private void OnEnable() => AssetMode.Changed += OnArtStyleChanged;
        private void OnDisable() => AssetMode.Changed -= OnArtStyleChanged;

        private void OnArtStyleChanged()
        {
            if (!_registered || _classic == AssetMode.IsClassic) return;
            bool classic = AssetMode.IsClassic;
            var next = classic ? ClassicSprites : HdSprites;
            EnsureSprites(next, classic);
            next.Users++;
            var previous = _sprites;
            _sprites = next;
            _classic = classic;
            _centerRenderer.sprite = next.Center;
            for (int i = 0; i < LightCount; i++) _lightRenderers[i].sprite = next.Light;
            ReleaseSprites(previous);
        }

        private static void ReleaseSprites(SpriteSet sprites)
        {
            if (sprites == null || --sprites.Users > 0) return;
            sprites.Users = 0;
            DestroySpriteAndTexture(sprites.Center, true, sprites.CenterTextureOwned);
            DestroySpriteAndTexture(sprites.Light, true, sprites.LightTextureOwned);
            sprites.Center = null;
            sprites.Light = null;
            sprites.CenterTextureOwned = false;
            sprites.LightTextureOwned = false;
        }

        private static void DestroySpriteAndTexture(Sprite sprite, bool ownsSprite, bool ownsTexture)
        {
            if (!sprite || !ownsSprite) return;
            var texture = sprite.texture;
            if (Application.isPlaying)
            {
                Object.Destroy(sprite);
                if (ownsTexture && texture) Object.Destroy(texture);
            }
            else
            {
                Object.DestroyImmediate(sprite);
                if (ownsTexture && texture) Object.DestroyImmediate(texture);
            }
        }

        private SpriteRenderer CreateRenderer(string objectName, Sprite sprite, float size)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            child.transform.localScale = new Vector3(size, size, 1f);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = -1;
            return renderer;
        }

        private static void EnsureSprites(SpriteSet sprites, bool classic)
        {
            if (sprites.Center && sprites.Light) return;

            // The extracted native entries yield an icon and a wide strip when
            // rendered as ordinary quads (see Validation/SpecialEffects/HolyVram).
            // Their original draw transform/context is not reproduced yet; keep
            // stable glows here rather than publishing the unverified prototype.
            if (!sprites.Center)
            {
                sprites.Center = CreateRadialSprite("Holy Scroll center glow", 0.48f, 0.82f);

                sprites.CenterTextureOwned = true;
            }
            if (!sprites.Light)
            {
                sprites.Light = CreateRadialSprite("Holy Scroll point light", 0.5f, 1f);

                sprites.LightTextureOwned = true;
            }
        }

        private static Sprite CreateRadialSprite(string textureName, float coreRadius, float peakAlpha)
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, true)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[TextureSize * TextureSize];
            float half = (TextureSize - 1) * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            {
                float py = (y - half) / half;
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = (x - half) / half;
                    float distance = Mathf.Sqrt(px * px + py * py);
                    float halo = Mathf.Clamp01(1f - distance);
                    float core = Mathf.Clamp01(1f - distance / coreRadius);
                    float alpha = Mathf.Max(halo * halo * 0.52f, core * core * peakAlpha);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * TextureSize + x] = new Color32(255, 246, 206, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f), TextureSize, 0, SpriteMeshType.FullRect);
            sprite.name = textureName;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
