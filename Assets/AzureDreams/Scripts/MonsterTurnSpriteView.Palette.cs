using AzureDreamsReimagined.Rendering;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Genus palettes for the Classic indexed sheets (red = palette index). On actors drawn by the
    /// upright-depth shader the original sheet is used as is and the shader looks the colour up in a
    /// 64x4 LUT (AzureMonsterPalette.hlsl), so one sheet serves every genus and no 6.5 MB recoloured
    /// copy is made. Renderers outside that shader keep the CPU recolour (MonsterPalettes.Recolor).
    /// </summary>
    public sealed partial class MonsterTurnSpriteView
    {
        private bool _gpuPalette;
        private int _gpuPaletteSpecies;
        private MaterialPropertyBlock _paletteProperties;
        private MonsterPaletteVariant? _paletteRowOverride;

        private bool CanUseGpuPalette(int species) =>
            species != 0 && MonsterPalettes.HasPalette(species) && GetComponentInParent<ActorSpriteDepth>(true);

        /// <summary>The texture to build frames from: the source sheet (shader palette) or its CPU recolour.</summary>
        private Texture2D PaletteAtlas(Texture2D source, int species, MonsterPaletteVariant variant, bool indexed)
        {
            if (source && indexed && CanUseGpuPalette(species))
            {
                _gpuPalette = true;
                _gpuPaletteSpecies = species;
                return source;
            }
            _gpuPalette = false;
            return MonsterPalettes.Recolor(source, species, variant, indexed);
        }

        /// <summary>Writes (or clears) the palette properties on the body and on any renderer sharing its frames.</summary>
        private void ApplyPaletteProperties(MonsterPaletteVariant? row = null)
        {
            _paletteRowOverride = row;
            if (!_gpuPalette && _paletteProperties == null) return;
            _paletteProperties ??= new MaterialPropertyBlock();
            if (_renderer) WritePaletteBlock(_renderer);
            if (_whirls != null)
                foreach (var whirl in _whirls)
                    if (whirl) WritePaletteBlock(whirl);
        }

        private void WritePaletteBlock(Renderer target)
        {
            target.GetPropertyBlock(_paletteProperties);
            // HD frames are painted RGB: never palette-map them (also in the additive defeat fade).
            var lut = _gpuPalette && _hdFrames == null ? MonsterPalettes.PaletteLut(_gpuPaletteSpecies) : null;
            _paletteProperties.SetFloat(MonsterPalettes.IndexedId, lut ? 1f : 0f);
            if (lut)
            {
                _paletteProperties.SetTexture(MonsterPalettes.PaletteLutId, lut);
                _paletteProperties.SetFloat(MonsterPalettes.PaletteRowId, MonsterPalettes.PaletteRow(_paletteRowOverride ?? _paletteVariant));
            }
            target.SetPropertyBlock(_paletteProperties);
        }

        /// <summary>Lets a temporary copy of the body (dodge after-image) show the same colours.</summary>
        internal static void CopyPalette(SpriteRenderer source, SpriteRenderer copy)
        {
            if (!source || !copy || !source.HasPropertyBlock()) return;
            var block = new MaterialPropertyBlock();
            source.GetPropertyBlock(block);
            if (block.GetFloat(MonsterPalettes.IndexedId) < .5f) return;
            copy.sharedMaterial = source.sharedMaterial;
            copy.SetPropertyBlock(block);
        }
    }
}
