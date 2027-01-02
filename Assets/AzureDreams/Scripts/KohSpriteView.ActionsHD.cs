using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private const int KohActionHdScale = 3;
        private const float KohActionHdPixelsPerUnitScale = 3f;
        private Dictionary<string, Sprite[]> _hdActionFrames;
        [System.Serializable]
        private sealed class CarryHdGrounding
        {
            public int columns, rows, nativeCellSize;
            public float[] supportBottomPixels;
            public float solePaddingPixels;
        }
        private CarryHdGrounding _carryHdGrounding;
        private CarryHdGrounding _bagHdGrounding;

        private bool UsesReimaginedCarry => AssetMode.IsReimagined && _lifting &&
            _carryHdGrounding != null && _hdActionFrames != null &&
            _hdActionFrames.TryGetValue("lift", out var carryFrames) && carryFrames != null;

        private float ReimaginedCarryRate(bool running) => running ? 7.5f : 6f;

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
                var pack = ResidentAtlasPack.Load("Tower/KohActionsHD/" + bank, atlas, cell, columns, columns * rows);
                if (!atlas || pack == null && (atlas.width != columns * cell || atlas.height != rows * cell))
                {
                    _hdActionFrames.Add(bank, null);
                    return null;
                }

                if (bank == "lift" || bank == "bag")
                {
                    var grounding = AssetMode.Load<TextAsset>("Tower/KohActionsHD/" + bank + "-grounding");
                    var layout = grounding ? JsonUtility.FromJson<CarryHdGrounding>(grounding.text) : null;
                    if (layout != null && layout.columns == columns && layout.rows == rows &&
                        layout.nativeCellSize == nativeCellSize && layout.supportBottomPixels != null &&
                        layout.supportBottomPixels.Length == rows)
                    {
                        if (bank == "lift") _carryHdGrounding = layout;
                        else _bagHdGrounding = layout;
                    }
                }
                frames = new Sprite[columns * rows];
                Vector2 pivot = new(nativePivotPixels.x / nativeCellSize, nativePivotPixels.y / nativeCellSize);
                float ppu = nativePixelsPerUnit * KohActionHdPixelsPerUnitScale;
                // Match the town silhouette around the sole pivot, with one scale across all 85 poses.
                if (bank == "swimsuit") ppu /= 1.05f;
                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int frameIndex = row * columns + column;
                    var rect = new Rect(column * cell, (rows - row - 1) * cell, cell, cell);
                    bool groundedCarry = bank == "lift" && _carryHdGrounding != null && column >= 6 && column <= 14;
                    var frameGrounding = groundedCarry ? _carryHdGrounding : bank == "bag" ? _bagHdGrounding : null;
                    var framePivot = pivot;
                    // Rear seat sits just above the Aura Bike tail light.
                    if (bank == "rider" && frameIndex is 12 or 13) framePivot.y += 11f / cell;
                    // Warming/collapse HD use the same registered silhouette as their native cels.
                    // Transfer the measured support pivot without a camera-dependent world lift.
                    if ((bank == "warming" || bank == "sleep" || bank == "return") && groundingFrames != null && frameIndex < groundingFrames.Length && groundingFrames[frameIndex])
                        framePivot.y = groundingFrames[frameIndex].pivot.y / groundingFrames[frameIndex].rect.height;
                    if (frameGrounding != null)
                        framePivot.y = (nativeCellSize - frameGrounding.supportBottomPixels[row] -
                            frameGrounding.solePaddingPixels) / nativeCellSize;
                    var sprite = ResidentAtlasPack.Cut(atlas, pack, frameIndex, rect, framePivot, ppu);
                    sprite.name = "Koh " + bank + " HD " + frameIndex;
                    if (frameGrounding == null && groundingFrames != null && frameIndex < groundingFrames.Length &&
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
                    SpriteCells.Remove(frame);
                    if (Application.isPlaying) Destroy(frame);
                    else DestroyImmediate(frame);
                }
            }
            _hdActionFrames.Clear();
            _hdActionFrames = null;
            _carryHdGrounding = null;
            _bagHdGrounding = null;
        }
    }
}
