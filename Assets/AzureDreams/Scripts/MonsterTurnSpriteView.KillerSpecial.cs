using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        // Native tables recovered from DUNGEON.BIN 0xFFE890/98/A0 (overlay FF B000,
        // VMA0x80170800): [52,51,50,51,52,53,54,53], +5, +10.
        // Stages50/55/60:4/42/2 ticks. Stage55's dynamic upload pieces are now
        // recovered by extract_killer_shared_effect.py and used by Classic.
        // HD keeps its complete authored attack poses as an explicit adaptation.
        // The lift height/curve is adapted to remake world units; no extra RNG/damage.
        private const float KillerSpecialDuration = (4f + 42f + 2f) / 60f;
        private const float KillerSpecialLift = 0.32f;
        private bool _killerSpecialActive;
        private float _killerSpecialBaseY;

        /// <summary>Starts the Killer's lifted special strike. Returns its presentation duration in seconds.</summary>
        internal float BeginKillerSpecial(Vector2Int direction)
        {
            if (DefeatSpecies != 40 || _defeated) return 0f;
            _direction = direction;
            _walking = false;
            _casting = false;
            _killerSpecialBaseY = _baseLocalY;
            _killerSpecialActive = true;
            PrepareKillerNativeFrames();
            return KillerSpecialDuration;
        }

        /// <summary>
        /// Presents the special after the normal sprite update. The lifted pose
        /// peaks at impact, then drops into the recovered attack pose.
        /// </summary>
        internal bool PresentKillerSpecial(float progress)
        {
            if (!_killerSpecialActive || !_renderer) return false;
            if (_defeated || _sleeping) { EndKillerSpecial(); return false; }
            progress = Mathf.Clamp01(progress);

            float lift = progress < 0.62f
                ? Mathf.Sin(progress / 0.62f * Mathf.PI * 0.5f) * KillerSpecialLift
                : Mathf.Cos((progress - 0.62f) / 0.38f * Mathf.PI * 0.5f) * KillerSpecialLift;
            var localPosition = transform.localPosition;
            localPosition.y = _killerSpecialBaseY + Mathf.Max(0f, lift);
            transform.localPosition = localPosition;

            float angle = Mathf.Atan2(_direction.x, _direction.y) * Mathf.Rad2Deg;
            var camera = Rendering.ActorVisualBudget.Camera;
            if (camera) angle -= camera.transform.eulerAngles.y;
            int octant = Mathf.RoundToInt(angle / 45f) & 7;
            int row = Mathf.Abs(4 - octant);
            if (!_usingCommunityAtlas && _indexedSpecies == 34) row = 4 - row;

            if (!AssetMode.IsReimagined && PresentKillerNativeFrame(progress, row, octant)) return true;

            int pose = progress < 0.3f ? 0 : progress < 0.62f ? 1 : progress < 0.8f ? 2 : 1;
            if (AssetMode.IsReimagined && _hdFrames is { Length: > 0 } && _hdActions is { Length: > 2 } &&
                _hdActions[2]?.directions is { Length: 8 } directions &&
                directions[octant]?.frames is { Length: > 0 } hdFrames)
            {
                int frame = hdFrames[Mathf.Min(pose, hdFrames.Length - 1)];
                if ((uint)frame < (uint)_hdFrames.Length)
                {
                    _renderer.sprite = _hdFrames[frame];
                    _renderer.flipX = _hdLayout.flipX[octant];
                    return true;
                }
            }

            Sprite[] communityAttack = CommunityFrames("attack", row);
            if (communityAttack is { Length: > 0 })
            {
                _renderer.sprite = communityAttack[Mathf.Min(pose, communityAttack.Length - 1)];
                return true;
            }

            if (_frames is { Length: > 0 } && _columns > AttackStart + 4)
            {
                _renderer.flipX = octant is >= 1 and <= 3;
                int frame = row * _columns + AttackStart + pose * 2;
                if ((uint)frame < (uint)_frames.Length)
                {
                    _renderer.sprite = _frames[frame];
                    return true;
                }
            }

            return false;
        }

        internal void EndKillerSpecial()
        {
            if (!_killerSpecialActive) return;
            _killerSpecialActive = false;
            var localPosition = transform.localPosition;
            localPosition.y = _killerSpecialBaseY;
            transform.localPosition = localPosition;
        }
    }
}
