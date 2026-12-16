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

        private const int BlackHairCostume = 100;
        /// <summary>Fur's body with black hair: the bowling attendant (owner request).</summary>
        internal void SetBlackHair() => SetTheaterCostume(BlackHairCostume);

        internal void SetTheaterCostume(int index)
        {
            _theaterCostume = index;
            ApplyTheaterCostume();
        }

        private void ApplyTheaterCostume(bool force = false)
        {
            if (!_renderer || !_renderer.sprite || _theaterCostume < 0) return;
            var frame = _renderer.sprite;
            if (!force && _costumeFrame == frame && _costumeRenderer == _renderer && _appliedTheaterCostume == _theaterCostume) return;
            // The extracted constructors share CLUT+4. Individual costume colours
            // restore the requested scene distinction; this order is an adaptation,
            // not a decoded claim about the original per-dancer CLUT assignments.
            var palette = _theaterCostume switch
            {
                1 => new Vector4(1f, 0f, 0f, 0f),    // red
                2 => new Vector4(1f, .61f, 0f, 0f), // blue
                3 => new Vector4(1f, .34f, 0f, 0f), // green
                // Hair starts above this cell height (the Classic cel's red shoulders sit higher than the HD shirt).
                BlackHairCostume => new Vector4(2f, frame.texture.width > 1024 ? .585f : .645f, 0f, 0f),
                _ => Vector4.zero                 // original yellow/gold
            };
            _theaterCostumeProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_theaterCostumeProperties);
            _theaterCostumeProperties.SetVector(TheaterCostumeId, palette);
            _theaterCostumeProperties.SetVector(TheaterCostumeFrameId, new Vector4(
                frame.rect.x / frame.texture.width, frame.rect.y / frame.texture.height,
                frame.texture.width / frame.rect.width, frame.texture.height / frame.rect.height));
            Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _theaterCostumeProperties);
            _costumeFrame = frame; _costumeRenderer = _renderer; _appliedTheaterCostume = _theaterCostume;
        }
    }
}
