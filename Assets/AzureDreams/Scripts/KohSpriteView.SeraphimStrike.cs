using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        // Koh's complete native sword attack (DUNGEON.BIN frame tables 0x800DD068..0x800DD090), used by the
        // finishing blow against Beldo, where the raised-sword cel (3) is held while the energy gathers.
        // Tower/KohStrikePose.png: five views x nine cels (1..9), see Tools/extract_koh_strike_pose.py.
        internal const int StrikeCels = 9, StrikeRaisedCel = 3;
        private const int StrikeLiftColumn = 6; // the HD "lift" cel with one arm raised
        private Sprite[] _strikeFrames;
        private int _strikeCel;
        private SpriteRenderer _strikeSword;
        private Sprite _strikeSwordSprite, _strikeSwordSource;

        // Grip of the sword hand and tip direction per view (front, front diagonal, side, back diagonal, back),
        // in 64px cell pixels from the feet (x right, y up) and degrees. Classic: glove and the weapon anchor
        // part (flag 0x20) of each native cel. Redesigned: glove of the raised-arm cel, which has no native twin.
        private static readonly Vector3[] RaisedGrip =
            { new(-10f, 32f, 124f), new(5f, 37f, 76f), new(7f, 36f, 25f), new(12f, 34f, 12f), new(12f, 31f, 12f) };
        private static readonly Vector3[] SwingGrip =
            { new(-6f, 31f, 122f), new(-6f, 30f, 118f), new(-4f, 32f, 96f), new(2f, 35f, 72f), new(11f, 36f, 70f) };
        private static readonly Vector3[] LowGrip =
            { new(-2f, 13f, 260f), new(-8f, 10f, 190f), new(-8f, 16f, 178f), new(-6f, 18f, 166f), new(2f, 20f, 80f) };
        private static readonly Vector3[] HdGrip =
            { new(6.7f, 34f, 78f), new(8f, 32f, 80f), new(5.7f, 31f, 84f), new(-2.3f, 31f, 96f), new(-6f, 31f, 100f) };

        /// <summary>Shows one cel (1..9) of the sword attack; 0 gives the normal poses back.</summary>
        internal void PresentSeraphimStrike(Vector2 facing, int cel)
        {
            SetFacing(facing);
            _strikeCel = Mathf.Clamp(cel, 0, StrikeCels);
            if (_strikeCel > 0) _attackProgress = -1f;
            else
            {
                _usingSeraphimFrame = false;
                if (_strikeSword) _strikeSword.enabled = false;
            }
        }

        private bool StrikeUsesHd(int row) => AssetMode.IsReimagined && _liftFrames != null && HdLiftRaised(row);

        private Sprite HdLiftRaised(int row) => HdPoseFrame("lift", row * LiftColumns + StrikeLiftColumn, LiftColumns, AtlasRows,
            CellSize, RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _liftFrames);

        private bool PresentStrikeFrame(int octant)
        {
            if (_strikeCel <= 0) return false;
            if (AssetMode.IsReimagined && PresentSeraphimHdFrame()) return true;
            int row = AtlasRowByOctant[octant];
            Sprite sprite;
            if (StrikeUsesHd(row))
            {
                // No HD drawing exists for every native cel: raised arm from the lift bank, then the attack bank.
                if (_strikeCel == 1) return false;
                int swing = _strikeCel <= 4 ? -1 : _strikeCel <= 7 ? 0 : 2;
                sprite = swing < 0 ? HdLiftRaised(row) : HdPoseFrame("attack", row * 3 + swing, 3, AtlasRows, CellSize,
                    RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _attackFrames);
            }
            else sprite = NativeStrikeFrame(row);
            if (!sprite) return false;
            _renderer.sprite = sprite;
            _renderer.flipX = octant is >= 1 and <= 3;
            return true;
        }

        private Sprite NativeStrikeFrame(int row)
        {
            if (_strikeFrames == null)
            {
                var atlas = AssetMode.Load<Texture2D>("Tower/KohStrikePose");
                if (!atlas || atlas.width != StrikeCels * CellSize || atlas.height != AtlasRows * CellSize) return null;
                _strikeFrames = new Sprite[StrikeCels * AtlasRows];
                for (int y = 0; y < AtlasRows; y++)
                for (int x = 0; x < StrikeCels; x++)
                    _strikeFrames[y * StrikeCels + x] = Sprite.Create(atlas,
                        new Rect(x * CellSize, (AtlasRows - 1 - y) * CellSize, CellSize, CellSize),
                        new Vector2(.5f, 11f / CellSize), RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            return _strikeFrames[row * StrikeCels + _strikeCel - 1];
        }

        /// <summary>The equipped sword in the raised hand; the normal hand sprites only know the lowered arm.</summary>
        private void PresentStrikeSword(int octant)
        {
            int row = AtlasRowByOctant[octant];
            bool hd = _strikeCel > 0 && StrikeUsesHd(row);
            bool custom = hd ? _strikeCel is >= 2 and <= 4 : _strikeCel is >= 3 and <= 5;
            var source = custom && _equippedWeaponIsSword ? EquipmentFrame(_weaponRow, 2) : null; // side view: whole blade, tip left
            if (!source || !_renderer.enabled)
            {
                if (_strikeSword) _strikeSword.enabled = false;
                return;
            }
            if (_strikeSwordSource != source || !_strikeSwordSprite)
            {
                if (_strikeSwordSprite) Destroy(_strikeSwordSprite);
                _strikeSwordSource = source;
                // Pivot on the hilt so the blade turns around the hand.
                var cell = Rendering.SpriteCells.Texels(source); // the hilt is measured in the whole cell
                var hilt = cell.position + Vector2.Scale(new Vector2(28.5f / 64f, 26.5f / 64f), cell.size) - source.rect.position;
                _strikeSwordSprite = Sprite.Create(source.texture, source.rect, hilt / source.rect.size,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            SetHandSprite(ref _strikeSword, _strikeSwordSprite, "Koh raised sword");
            var grip = (hd ? HdGrip : _strikeCel == 3 ? RaisedGrip : _strikeCel == 4 ? SwingGrip : LowGrip)[row];
            bool mirrored = octant is >= 1 and <= 3;
            var body = _renderer.sprite;
            Vector2 pivot = body ? Rendering.SpriteCells.Pivot(body) * (RetailPixelsPerUnit / body.pixelsPerUnit) : new Vector2(32f, 11f);
            var offset = new Vector2(32f + grip.x, 11f + grip.y) - pivot;
            if (mirrored) offset.x = -offset.x;
            _strikeSword.enabled = true;
            _strikeSword.color = _renderer.color;
            _strikeSword.flipX = mirrored;
            _strikeSword.transform.localScale = Vector3.one;
            _strikeSword.transform.localPosition = offset / RetailPixelsPerUnit;
            float turn = grip.z - 180f;
            _strikeSword.transform.localRotation = Quaternion.Euler(0f, 0f, mirrored ? -turn : turn);
            _strikeSword.sortingOrder = _renderer.sortingOrder + (!hd && _strikeCel == 3 && row == 1 ? -1 : 1);
            if (_rightWeapon) _rightWeapon.enabled = false;
            if (_leftShield) _leftShield.enabled = false;
        }

        private void ReleaseStrikeFrames()
        {
            ReleaseSeraphimHdFrames();
            if (_strikeSwordSprite) Destroy(_strikeSwordSprite);
            if (_strikeFrames == null) return;
            foreach (var frame in _strikeFrames) if (frame) Destroy(frame);
            _strikeFrames = null;
        }
    }
}
