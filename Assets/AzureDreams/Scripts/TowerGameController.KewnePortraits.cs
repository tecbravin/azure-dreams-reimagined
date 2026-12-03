using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string KewnePortraitPrefix = "Dialogue/Kewne_variant";
        private const string KewneNeutralPortrait = KewnePortraitPrefix + "0_frame0";
        private static readonly string[,] KewneWingPortraitPaths = BuildKewneWingPortraitPaths();
        private int _kewneWingLastVariant = -1;
        private Texture2D _kewneWingLastPortrait;

        private static string[,] BuildKewneWingPortraitPaths()
        {
            var paths = new string[13, 3];
            for (int variant = 0; variant < 13; variant++)
                for (int frame = 0; frame < 3; frame++)
                    paths[variant, frame] = KewnePortraitPrefix + variant + "_frame" + frame;
            return paths;
        }

        private static bool TryKewnePortraitVariant(string path, out int variant)
        {
            variant = -1;
            if (string.IsNullOrEmpty(path) || !path.StartsWith(KewnePortraitPrefix, StringComparison.Ordinal) ||
                !path.EndsWith("_frame0", StringComparison.Ordinal)) return false;
            int length = path.Length - KewnePortraitPrefix.Length - "_frame0".Length;
            return length > 0 && int.TryParse(path.AsSpan(KewnePortraitPrefix.Length, length), out variant) &&
                   variant >= 0 && variant < 13;
        }

        // Authored HD wing cycle, not native event timing: up, middle, down, middle. The HD set has three cels per
        // expression (frame0 = wings up, frame1 = middle, frame2 = down; frame0 is also the still).
        private static int KewneWingFrame(float elapsed)
        {
            int phase = Mathf.FloorToInt(Mathf.Max(0f, elapsed) / 0.14f) % 4;
            return phase == 3 ? 1 : phase;
        }

        private Texture2D KewneDialoguePortrait(string path, float started)
        {
            if (!AssetMode.IsReimagined || !TryKewnePortraitVariant(path, out int variant))
                return StreamPortrait(path);

            if (_kewneWingLastVariant != variant)
            {
                _kewneWingLastVariant = variant;
                _kewneWingLastPortrait = null;
            }
            int frame = KewneWingFrame(Time.unscaledTime - started);
            var portrait = StreamPortrait(KewneWingPortraitPaths[variant, frame]);
            if (portrait) _kewneWingLastPortrait = portrait;
            // Warm the small cycle through the existing capped request queue/cache.
            for (int other = 0; other < 3; other++)
                if (other != frame) StreamPortrait(KewneWingPortraitPaths[variant, other]);
            // Slow downloads hold the last ready cel rather than flashing the still.
            return _kewneWingLastPortrait ? _kewneWingLastPortrait : StreamPortrait(path);
        }
    }
}
