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
        private int[] _classicPalette;

        /// <summary>Colours by palette index for the Classic sheet (a boss with its own palette).</summary>
        internal void SetClassicPalette(int[] colors)
        {
            _classicPalette = colors;
            ApplyPaletteProperties(_paletteRowOverride);
        }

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
            // RGB sheets (Troll equipment, authored Cyclone/Noise/Ghosh) need a CPU recolour that is never
            // shown while the Redesigned HD frames are up. Defer it until the Classic frames are needed
            // (style switch or missing HD art): ResolveDeferredClassicPalette.
            if (source && !indexed && _hdFrames != null && AssetMode.IsReimagined)
            {
                _deferredClassicSpecies = species;
                _deferredClassicVariant = variant;
                return source;
            }
            _deferredClassicSpecies = 0;
            return MonsterPalettes.Recolor(source, species, variant, indexed);
        }

        private int _deferredClassicSpecies;
        private MonsterPaletteVariant _deferredClassicVariant;

        /// <summary>Builds the Classic frames that PaletteAtlas skipped while the HD frames were shown.</summary>
        private void ResolveDeferredClassicPalette()
        {
            if (_deferredClassicSpecies == 0 || _hdFrames != null) return;
            int species = _deferredClassicSpecies;
            _deferredClassicSpecies = 0;
            if (!_atlas || _communityFrames.Count > 0) return;
            BuildFrames(MonsterPalettes.Recolor(_atlas, species, _deferredClassicVariant, false));
            ApplyPaletteProperties();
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
            var lut = !_gpuPalette || _hdFrames != null ? null : _classicPalette != null
                ? MonsterPalettes.CustomPaletteLut(_gpuPaletteSpecies, _classicPalette) : MonsterPalettes.PaletteLut(_gpuPaletteSpecies);
            _paletteProperties.SetFloat(MonsterPalettes.IndexedId, lut ? 1f : 0f);
            if (lut)
            {
                _paletteProperties.SetTexture(MonsterPalettes.PaletteLutId, lut);
                _paletteProperties.SetFloat(MonsterPalettes.PaletteRowId, MonsterPalettes.PaletteRow(_paletteRowOverride ?? _paletteVariant));
            }
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(target, _paletteProperties);
        }

        /// <summary>Lets a temporary copy of the body (dodge after-image) show the same colours.</summary>
        internal static void CopyPalette(SpriteRenderer source, SpriteRenderer copy, MaterialPropertyBlock scratch = null)
        {
            if (!source || !copy || !source.HasPropertyBlock()) return;
            var block = scratch ?? new MaterialPropertyBlock();
            source.GetPropertyBlock(block);
            if (block.GetFloat(MonsterPalettes.IndexedId) < .5f) return;
            copy.sharedMaterial = source.sharedMaterial;
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(copy, block);
        }
    }
}
