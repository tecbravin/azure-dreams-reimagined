using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class RetailTownResidentSpriteView
    {
        private static readonly int TheaterCostumeId = Shader.PropertyToID("_ResidentCostume");
        private MaterialPropertyBlock _theaterCostumeProperties;
        private int _theaterCostume = -1;
        private int _appliedTheaterCostume = -2;
        private Sprite _costumeFrame;
        private SpriteRenderer _costumeRenderer;
        private static readonly int TheaterCostumeFrameId = Shader.PropertyToID("_ResidentCostumeFrame");
        private const int SpectralCostumeCacheKey = 101;
        private static readonly Color OpaqueWhite = Color.white;
        [SerializeField] private bool _spectralPaletteEnabled;
        [SerializeField, Range(.05f, 1f)] private float _spectralOpacity = .62f;
        private SpriteRenderer _spectralRenderer;
        private Color _spectralOriginalColor;
        private bool _hasSpectralOriginalColor;

        private const int BlackHairCostume = 100;
        /// <summary>Fur's body with black hair: the bowling attendant (owner request).</summary>
        internal void SetBlackHair() => SetTheaterCostume(BlackHairCostume);

        /// <summary>Applies the shared blue ghost palette to this resident, including Guy, without changing its atlas.</summary>
        internal void SetSpectralPalette(bool enabled, float opacity = .62f)
        {
            _spectralPaletteEnabled = enabled;
            _spectralOpacity = Mathf.Clamp01(opacity);
            ApplySpectralOpacity();
            ApplyTheaterCostume(true);
        }

        internal void SetTheaterCostume(int index)
        {
            _theaterCostume = index;
            ApplyTheaterCostume();
        }

        private void ApplyTheaterCostume(bool force = false)
        {
            if (!_renderer || !_renderer.sprite || (!_spectralPaletteEnabled && _theaterCostume < 0)) return;
            var frame = _renderer.sprite;
            int cacheKey = _spectralPaletteEnabled ? SpectralCostumeCacheKey : _theaterCostume;
            if (!force && _costumeFrame == frame && _costumeRenderer == _renderer && _appliedTheaterCostume == cacheKey) return;
            // The extracted constructors share CLUT+4. Individual costume colours
            // restore the requested scene distinction; this order is an adaptation,
            // not a decoded claim about the original per-dancer CLUT assignments.
            var palette = _spectralPaletteEnabled ? new Vector4(3f, 0f, 0f, 0f) : _theaterCostume switch
            {
                1 => new Vector4(1f, 0f, 0f, 0f),    // red
                2 => new Vector4(1f, .61f, 0f, 0f), // blue
                3 => new Vector4(1f, .34f, 0f, 0f), // green
                // Hair starts above this cell height (the Classic cel's red shoulders sit higher than the HD shirt).
                BlackHairCostume => new Vector4(2f, _bank.cellSize > 128 ? .585f : .645f, 0f, 0f),
                _ => Vector4.zero                 // original yellow/gold
            };
            _theaterCostumeProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_theaterCostumeProperties);
            _theaterCostumeProperties.SetVector(TheaterCostumeId, palette);
            // The shader measures heights inside the whole cell (head, hair), also when the sheet is packed.
            var cell = Rendering.SpriteCells.Texels(frame);
            _theaterCostumeProperties.SetVector(TheaterCostumeFrameId, new Vector4(
                cell.x / frame.texture.width, cell.y / frame.texture.height,
                frame.texture.width / cell.width, frame.texture.height / cell.height));
            Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _theaterCostumeProperties);
            _costumeFrame = frame; _costumeRenderer = _renderer; _appliedTheaterCostume = cacheKey;
            ApplySpectralOpacity();
        }

        private void ApplySpectralOpacity()
        {
            if (_spectralPaletteEnabled)
            {
                if (_spectralRenderer != _renderer)
                {
                    RestoreSpectralOpacity();
                    _spectralRenderer = _renderer;
                    _hasSpectralOriginalColor = _spectralRenderer;
                    if (_hasSpectralOriginalColor) _spectralOriginalColor = _spectralRenderer.color;
                }
                if (_spectralRenderer)
                {
                    var tint = _hasSpectralOriginalColor ? _spectralOriginalColor : OpaqueWhite;
                    tint.a *= _spectralOpacity;
                    _spectralRenderer.color = tint;
                }
                return;
            }

            RestoreSpectralOpacity();
        }

        private void RestoreSpectralOpacity()
        {
            if (_spectralRenderer && _hasSpectralOriginalColor)
                _spectralRenderer.color = _spectralOriginalColor;
            _spectralRenderer = null;
            _hasSpectralOriginalColor = false;
        }
    }
}
