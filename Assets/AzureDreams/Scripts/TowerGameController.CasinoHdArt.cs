using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Material _slotArtMaterial;
        private Texture2D _slotNativeTexture;
        private string _slotHdResourcePath;
        private int _slotArtScale = 1;

        /// <summary>Captures the original casino atlas into a writable reel surface, preserving the rest of the page.</summary>
        private void InitializeSlotReelArt(Material material, Texture2D native)
        {
            if (!material || !native) return;
            _slotArtMaterial = material;
            _slotNativeTexture = native;
            _slotHdResourcePath = _interior
                ? $"Town/InteriorObjects/{_interior.interiorId}/{native.name}"
                : null;
            if (_interior)
            {
                _interior.InteriorObjectStyleRefreshed -= OnSlotInteriorStyleRefreshed;
                _interior.InteriorObjectStyleRefreshed += OnSlotInteriorStyleRefreshed;
            }
            RebuildSlotReelArt();
        }

        private void OnSlotInteriorStyleRefreshed() => RefreshSlotReelArt();

        private void RefreshSlotReelArt()
        {
            if (AtCasinoSlots && _slotNativeTexture && _slotArtMaterial) RebuildSlotReelArt();
        }

        private void ReleaseSlotReelArt()
        {
            if (_interior) _interior.InteriorObjectStyleRefreshed -= OnSlotInteriorStyleRefreshed;
            if (_slotArtMaterial && _slotNativeTexture) _slotArtMaterial.mainTexture = _slotNativeTexture;
            ReleaseSlotTexture();
            _slotArtMaterial = null;
            _slotNativeTexture = null;
            _slotHdResourcePath = null;
            _slotSource = null;
            _slotPixels = null;
            _slotArtScale = 1;
        }

        private void ReleaseSlotTexture()
        {
            if (!_slotTexture) return;
            if (Application.isPlaying) Destroy(_slotTexture);
            else DestroyImmediate(_slotTexture);
            _slotTexture = null;
        }

        private void RebuildSlotReelArt()
        {
            if (!_slotArtMaterial || !_slotNativeTexture) return;
            Texture2D source = AssetMode.IsReimagined && !string.IsNullOrEmpty(_slotHdResourcePath)
                ? AssetMode.Load<Texture2D>(_slotHdResourcePath) ?? _slotNativeTexture
                : _slotNativeTexture;
            int scale = SlotReelScaleForCanvas(source.width, source.height);
            if (scale == 0) source = _slotNativeTexture;
            scale = SlotReelScaleForCanvas(source.width, source.height);
            if (scale == 0)
            {
                Debug.LogWarning($"Unsupported casino slot atlas size {source.width}x{source.height}; leaving the captured surface unchanged.", this);
                return;
            }

            Color32[] pixels;
            try { pixels = ReadTexturePixels(source); }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not prepare casino reel atlas '{source.name}': {exception.Message}", this);
                if (source == _slotNativeTexture) return;
                source = _slotNativeTexture;
                scale = SlotReelScaleForCanvas(source.width, source.height);
                try { pixels = ReadTexturePixels(source); }
                catch (Exception fallbackException)
                {
                    Debug.LogWarning($"Could not read the native casino reel atlas '{source.name}': {fallbackException.Message}", this);
                    return;
                }
            }

            ReleaseSlotTexture();
            _slotArtScale = scale;
            _slotSource = pixels;
            _slotPixels = (Color32[])pixels.Clone();
            _slotTexture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false)
            {
                filterMode = source.filterMode,
                wrapMode = TextureWrapMode.Clamp,
                name = scale == 4 ? "Casino reels HD (runtime)" : "Casino reels (runtime)"
            };
            _slotTexture.SetPixels32(_slotPixels);
            _slotTexture.Apply(false, false);
            _slotArtMaterial.mainTexture = _slotTexture;
            _slotDirty = false;

            // The symbols/scroll position stay in their native 32-pixel units; redraw them at the new pixel density.
            for (int column = 0; column < _slotReels.Length; column++) DrawSlotReel(column);
            ApplySlotTexture();
        }

        private static Color32[] ReadTexturePixels(Texture2D source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default);
            Texture2D staging = null;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                staging = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
                staging.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                staging.Apply(false, false);
                return staging.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (staging) DestroyImmediate(staging);
            }
        }

        /// <summary>Returns the per-pixel scale for the 256 px retail atlas or its 4x 1024 px HD replacement.</summary>
        internal static int SlotReelScaleForCanvas(int width, int height) =>
            width == 256 && height == 256 ? 1 : width == 1024 && height == 1024 ? 4 : 0;

        /// <summary>Draws reel symbols into the 32-unit retail window, scaled only in pixel space.</summary>
        internal static void DrawSlotReelPixels(Color32[] source, Color32[] target, int width, int height,
            int scale, int column, int offset, int scroll)
        {
            if (source == null || target == null || source.Length != width * height || target.Length != width * height ||
                (scale != 1 && scale != 4) || column < 0 || column >= 3) return;
            int tilePixels = 32 * scale;
            int logicalScroll = Mathf.Clamp(scroll, 0, 31);
            for (int row = -1; row < 3; row++)
            {
                if (row < 0 && logicalScroll == 0) continue;
                int tile = SlotStrips[column * 12 + ((offset + 12 + row) % 12 + 12) % 12];
                int rowY = ((2 - row) << 5) - logicalScroll;
                int srcX = (tile & 3) * 32;
                int srcY = (tile >> 2) * 32;
                int h = 32;
                int destY = rowY + 128;
                if (rowY < 0) { srcY -= rowY; h = rowY + 32; destY = 128; }
                if (destY + h > 224) h = 224 - destY;
                if (h <= 0) continue;
                int sourceX = srcX * scale;
                int destX = column * tilePixels;
                int copyWidth = tilePixels;
                for (int y = 0; y < h * scale; y++)
                {
                    int sy = height - 1 - (srcY * scale + y);
                    int dy = height - 1 - (destY * scale + y);
                    if (sy < 0 || sy >= height || dy < 0 || dy >= height || sourceX < 0 ||
                        sourceX + copyWidth > width || destX + copyWidth > width) continue;
                    Array.Copy(source, sy * width + sourceX, target, dy * width + destX, copyWidth);
                }
            }
        }

        private void DrawSlotReelScaled(int column)
        {
            if (_slotPixels == null || _slotTexture == null) return;
            DrawSlotReelPixels(_slotSource, _slotPixels, _slotTexture.width, _slotTexture.height,
                _slotArtScale, column, _slotReels[column].Offset, _slotReels[column].Scroll);
            _slotDirty = true;
        }
    }
}
