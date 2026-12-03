using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private const int KohActionHdScale = 3;
        private const float KohActionHdPixelsPerUnitScale = 3f;
        private Dictionary<string, Sprite[]> _hdActionFrames;

        /// <summary>
        /// Returns one Reimagined action cel when its compact 3x bank is installed.
        /// Classic keeps using the original frame arrays. Future banks (bath, swimsuit,
        /// swimming, bag and rider) use the same path/layout contract.
        /// </summary>
        internal Sprite HdPoseFrame(string bank, int index, int columns, int rows, int nativeCellSize,
            float nativePixelsPerUnit, Vector2 nativePivotPixels, Sprite[] groundingFrames = null)
        {
            if (!AssetMode.IsReimagined || string.IsNullOrEmpty(bank) || columns <= 0 || rows <= 0 ||
                nativeCellSize <= 0 || nativePixelsPerUnit <= 0f || index < 0 || index >= columns * rows)
                return null;

            _hdActionFrames ??= new Dictionary<string, Sprite[]>(6);
            if (!_hdActionFrames.TryGetValue(bank, out var frames))
            {
                var atlas = AssetMode.Load<Texture2D>("Tower/KohActionsHD/" + bank);
                int cell = nativeCellSize * KohActionHdScale;
                if (!atlas || atlas.width != columns * cell || atlas.height != rows * cell)
                {
                    _hdActionFrames.Add(bank, null);
                    return null;
                }

                frames = new Sprite[columns * rows];
                Vector2 pivot = new(nativePivotPixels.x / nativeCellSize, nativePivotPixels.y / nativeCellSize);
                float ppu = nativePixelsPerUnit * KohActionHdPixelsPerUnitScale;
                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int frameIndex = row * columns + column;
                    var rect = new Rect(column * cell, (rows - row - 1) * cell, cell, cell);
                    var sprite = Sprite.Create(atlas, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                    sprite.name = "Koh " + bank + " HD " + frameIndex;
                    if (groundingFrames != null && frameIndex < groundingFrames.Length &&
                        groundingFrames[frameIndex] && _soleClearances.TryGetValue(groundingFrames[frameIndex], out float clearance))
                        _soleClearances[sprite] = clearance;
                    frames[frameIndex] = sprite;
                }
                _hdActionFrames.Add(bank, frames);
            }

            return frames != null && index < frames.Length ? frames[index] : null;
        }

        private void ReleaseHdActionFrames()
        {
            if (_hdActionFrames == null) return;
            foreach (var pair in _hdActionFrames)
            {
                if (pair.Value == null) continue;
                foreach (var frame in pair.Value)
                {
                    if (!frame) continue;
                    if (Application.isPlaying) Destroy(frame);
                    else DestroyImmediate(frame);
                }
            }
            _hdActionFrames.Clear();
            _hdActionFrames = null;
        }
    }
}
