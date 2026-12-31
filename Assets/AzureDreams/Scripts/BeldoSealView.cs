using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The centre of floor 40 before and during the seal breaking, timed in retail 30 Hz frames:
    /// the magic circle lying flat over 3 x 3 tiles (additive, +0x40 of 4096 per frame, brightness 128 +/- 96 with
    /// a 32 frame period), the ultimate egg floating 32 height units above it (+/- 8, 80 frame period) and Guy's
    /// sword planted on the next tile, which blinks and sounds while the spell is breaking. Once released the circle
    /// fades over 32 frames and the egg falls 2 units a frame after one last short bob.
    /// </summary>
    internal sealed class BeldoSealView : MonoBehaviour
    {
        private const float FramesPerSecond = 30f, HeightUnitsPerTile = 64f;
        private const float EggHover = 32f, EggBob = 8f, EggBobPeriod = 80f, EggFallDelay = 11f, EggFallSpeed = 2f;
        private const float SymbolHalfSize = 1.5f, SymbolTurnPerFrame = 360f / 64f, SymbolPulsePeriod = 32f;
        private const float SymbolFadeFrames = 32f;
        private const int BlinkSoundInterval = 4, BlinkInterval = 8;

        private Transform _symbol, _egg;
        private Vector3 _eggRest;
        private Mesh _mesh;
        private Material _material, _glowMaterial;
        private GameObject _sword;
        private SpriteRenderer _swordGlow;
        private Action _blinkSound;
        private readonly Color[] _colors = new Color[4];
        private float _frame, _released = -1f, _charged = -1f;
        private int _blinkSounds;

        /// <param name="egg">Egg view placed where it comes to rest on the floor.</param>
        internal void Configure(Texture2D symbol, Shader additive, Vector3 symbolCentre, Transform egg, GameObject sword,
            SpriteRenderer swordGlow, Action blinkSound)
        {
            _egg = egg;
            if (egg) _eggRest = egg.position;
            _sword = sword;
            _swordGlow = swordGlow;
            if (_swordGlow)
            {
                _swordGlow.enabled = false;
                if (additive)
                {
                    _glowMaterial = new Material(additive) { hideFlags = HideFlags.HideAndDontSave };
                    _swordGlow.sharedMaterial = _glowMaterial;
                }
                else _swordGlow = null;
            }
            _blinkSound = blinkSound;
            if (symbol && additive) BuildSymbol(symbol, additive, symbolCentre);
            Present();
        }

        /// <summary>The spell starts breaking: the sword blinks and sounds until the seal is released.</summary>
        internal void Charge()
        {
            if (_charged >= 0f) return;
            _charged = _frame;
            _blinkSounds = 0;
        }

        /// <summary>Summon frame 26: the circle fades out and the egg comes down.</summary>
        internal void Release()
        {
            if (_released >= 0f) return;
            _released = _frame;
            if (_swordGlow) _swordGlow.enabled = false;
        }

        /// <summary>Beldo takes the sword from the floor.</summary>
        internal void TakeSword()
        {
            if (_sword) _sword.SetActive(false);
        }

        private void BuildSymbol(Texture2D symbol, Shader additive, Vector3 centre)
        {
            symbol.filterMode = FilterMode.Point;
            symbol.wrapMode = TextureWrapMode.Clamp;
            var holder = new GameObject("Seal circle");
            holder.transform.SetParent(transform, false);
            holder.transform.position = centre;
            _symbol = holder.transform;
            // The picture's top edge lies towards retail -y (this map's -z), as the retail world quad does.
            _mesh = new Mesh { name = "Beldo seal circle", hideFlags = HideFlags.HideAndDontSave };
            _mesh.vertices = new[]
            {
                new Vector3(-SymbolHalfSize, 0f, -SymbolHalfSize), new Vector3(SymbolHalfSize, 0f, -SymbolHalfSize),
                new Vector3(SymbolHalfSize, 0f, SymbolHalfSize), new Vector3(-SymbolHalfSize, 0f, SymbolHalfSize)
            };
            _mesh.uv = new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
            _mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            for (int i = 0; i < _colors.Length; i++) _colors[i] = Color.white;
            _mesh.colors = _colors;
            _material = new Material(additive) { mainTexture = symbol, hideFlags = HideFlags.HideAndDontSave };
            // Before the sprites, so the circle never brightens an actor standing in front of it.
            _material.renderQueue = 2950;
            holder.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            _frame += Time.unscaledDeltaTime * FramesPerSecond;
            Present();
        }

        private void Present()
        {
            PresentSymbol();
            PresentEgg();
            PresentSword();
        }

        private float _lastSymbolWhole = float.NaN;

        private void PresentSymbol()
        {
            if (!_symbol) return;
            float fade = _released < 0f ? 1f : 1f - (_frame - _released) / SymbolFadeFrames;
            if (fade <= 0f)
            {
                _symbol.gameObject.SetActive(false);
                return;
            }
            float whole = Mathf.Floor(_frame);
            if (_released < 0f && whole == _lastSymbolWhole) return;
            _lastSymbolWhole = whole;
            // Unity's yaw turns +z towards +x; retail turns +x towards +y (+z here).
            _symbol.localRotation = Quaternion.Euler(0f, -whole * SymbolTurnPerFrame, 0f);
            float pulse = 64f * Mathf.Sin(whole / SymbolPulsePeriod * Mathf.PI * 2f);
            // PlayStation colour modulation: 128 keeps the texel, up to 224 brightens it.
            float light = (128f + pulse * 1.5f) / 128f * fade;
            var color = new Color(light, light, light, 1f);
            for (int i = 0; i < _colors.Length; i++) _colors[i] = color;
            _mesh.colors = _colors;
        }

        private void PresentEgg()
        {
            if (!_egg) return;
            float height;
            if (_released < 0f) height = Hover(_frame);
            else
            {
                float since = _frame - _released;
                height = since < EggFallDelay ? Hover(since)
                    : Mathf.Max(0f, Hover(EggFallDelay) - (since - EggFallDelay) * EggFallSpeed);
            }
            _egg.position = _eggRest + Vector3.up * (height / HeightUnitsPerTile);
        }

        private static float Hover(float frame) =>
            EggHover + EggBob * Mathf.Sin(frame / EggBobPeriod * Mathf.PI * 2f);

        private void PresentSword()
        {
            if (_charged < 0f || _released >= 0f) return;
            int since = Mathf.FloorToInt(_frame - _charged);
            if (_swordGlow) _swordGlow.enabled = (since / BlinkInterval & 1) == 1;
            if (since / BlinkSoundInterval < _blinkSounds) return;
            _blinkSounds = since / BlinkSoundInterval + 1;
            _blinkSound?.Invoke();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_material) Destroy(_material);
            if (_glowMaterial) Destroy(_glowMaterial);
        }
    }
}
