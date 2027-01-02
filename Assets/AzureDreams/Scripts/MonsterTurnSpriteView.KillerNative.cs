using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        private Sprite[] _killerNativeFrames;
        private Texture2D _killerNativeAtlas;
        private float _killerNativePivot;

        // extract_killer_shared_effect.py: five lift cels then five views × five
        // dynamic cels. Red bytes contain the original palette index, as RetailActions.
        private void PrepareKillerNativeFrames()
        {
            if (AssetMode.IsReimagined) return;
            const int cell = 128, originX = 63, originY = 90;
            var indexed = AssetMode.Load<Texture2D>("Monsters/NativeEffects/KillerSpecial");
            if (!indexed) return;
            var pack = ResidentAtlasPack.Load("Monsters/NativeEffects/KillerSpecial", indexed, cell, 6, 30);
            if (pack == null && (indexed.width % cell != 0 || indexed.height % cell != 0)) return;
            int columns = pack != null ? 6 : indexed.width / cell;
            if (pack == null && columns * (indexed.height / cell) < 30) return;
            var atlas = _gpuPalette ? indexed : MonsterPalettes.Recolor(indexed, 40, _paletteVariant, true);
            if (!atlas || _frames is not { Length: > 0 } || !_frames[0]) return;
            // RetailActions uses origin (48,84) within a 96px canvas, padded to
            // FrameSize. Match its actor anchor instead of grounding each special
            // cel separately, which would erase the native jump/spin motion.
            float bodyAnchor = FrameSize - (84f + (FrameSize - 96f) * .5f) - Rendering.SpriteCells.Pivot(_frames[0]).y;
            float pivot = (cell - originY - bodyAnchor) / cell;
            if (_killerNativeAtlas == atlas && _killerNativePivot == pivot && _killerNativeFrames != null) return;
            ReleaseKillerNativeFrames();
            _killerNativeAtlas = atlas;
            _killerNativePivot = pivot;
            MonsterPalettes.Retain(atlas);
            _killerNativeFrames = new Sprite[30];
            for (int i = 0; i < _killerNativeFrames.Length; i++)
                _killerNativeFrames[i] = ResidentAtlasPack.Cut(atlas, pack, i,
                    new Rect(i % columns * cell, atlas.height - (i / columns + 1) * cell, cell, cell),
                    new Vector2(originX / (float)cell, pivot), 64f);
        }

        private bool PresentKillerNativeFrame(float progress, int row, int octant)
        {
            // The HD atlas appends the same 30 poses after its original 8 x 10 cells.
            const int hdStart = 80;
            bool hd = AssetMode.IsReimagined;
            var frames = hd ? _hdFrames : _killerNativeFrames;
            int start = hd ? hdStart : 0;
            if (frames == null || frames.Length < start + 30 || !frames[start]) return false;
            float tick = progress * 48f;
            int frame = row;
            if (tick >= 4f && tick < 46f)
            {
                tick -= 4f;
                // Native animation55: [0,1,2,3,4,3,0], weights2/4/8/2/22/2/2.
                int cel = tick < 2f ? 0 : tick < 6f ? 1 : tick < 14f ? 2 :
                    tick < 16f ? 3 : tick < 38f ? 4 : tick < 40f ? 3 : 0;
                frame = 5 + row * 5 + cel;
            }
            _renderer.sprite = frames[start + frame];
            _renderer.flipX = octant is >= 1 and <= 3;
            return true;
        }

        private void ReleaseKillerNativeFrames()
        {
            if (_killerNativeFrames != null)
                for (int i = 0; i < _killerNativeFrames.Length; i++)
                {
                    var sprite = _killerNativeFrames[i];
                    if (!sprite) continue;
                    Rendering.SpriteCells.Remove(sprite);
                    if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite);
                }
            _killerNativeFrames = null;
            if (_killerNativeAtlas) MonsterPalettes.Release(_killerNativeAtlas);
            _killerNativeAtlas = null;
        }
    }
}
