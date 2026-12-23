using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        // Golem, module at DUNGEON.BIN 0x10A3000. As a familiar it counts 60 ticks while Koh stands in his waiting pose
        // (advance_timed_directional_reset), powers down (groups 10..14) and rests (groups 15..19, also its sleep) until a
        // button is pressed (update_directional_transition_state).
        internal const int GolemSpecies = 44;
        private static readonly int[] GolemPowerDownTicks = { 2, 2, 2, 6, 2, 4, 4, 6, 6, 8, 8 };
        private const int GolemRestTicks = 14, GolemRestCels = 4;
        private const float SpriteTicks = 60f;

        private bool _resting;
        private float _restStartedAt;

        /// <summary>Set by the controller: a waiting familiar may settle into its resting pose.</summary>
        internal bool Resting
        {
            set
            {
                if (value && !_resting) _restStartedAt = AnimationTime;
                _resting = value;
            }
        }

        // Anything else the familiar does (turn, hit, sleep) wins over the rest, which then starts from the top again.
        private bool ShowsRest(bool hit)
        {
            if (!_resting) return false;
            if (!hit && !_walking && !_sleeping && !_defeated && !_paralyzed && _progress >= 1f) return true;
            _restStartedAt = AnimationTime;
            return false;
        }

        private float RestTicks => (AnimationTime - _restStartedAt) * SpriteTicks;

        private static int GolemRestCel(float ticks)
        {
            for (int i = 0; i < GolemPowerDownTicks.Length; i++)
                if ((ticks -= GolemPowerDownTicks[i]) < 0f) return i;
            return GolemPowerDownTicks.Length + Mathf.FloorToInt(ticks / GolemRestTicks) % GolemRestCels;
        }

        // The HD sheet has one bowed cel: the drop, its rebound and the slow breathing of groups 15..19 move that drawing.
        private static float GolemRestHeight(float ticks)
        {
            const float drop = 6f;
            if (ticks < drop) return 1f - 0.08f * ticks / drop;
            float t = (ticks - drop) / SpriteTicks;
            float breath = 0.018f * (0.5f - 0.5f * Mathf.Cos(t * SpriteTicks * Mathf.PI * 2f / (GolemRestTicks * GolemRestCels)));
            return 1f - 0.07f * Mathf.Exp(-5f * t) * Mathf.Cos(t * 15f) - breath * Mathf.Clamp01(t);
        }

        // Arachne, DUNGEON.BIN 0xB6824C: it rolls onto its back (groups 25..29) and kicks (35..39), each kick held longer than
        // the last, while it fades. The legs then fold as in its sleep (30..34); the original ends on the kicks.
        private const int ArachneSpecies = 12;
        private const float ArachneDefeatSeconds = 0.8f, ArachneRollSeconds = 0.1f;
        // Cels of monster_0c_defeated: roll 0..2, kicks 3 and 4, folded in the last column.
        private static readonly (float until, int cel)[] ArachneDefeat =
            { (0.033f, 0), (0.067f, 1), (0.1f, 2), (0.18f, 3), (0.27f, 4), (0.37f, 3), (0.5f, 4), (float.MaxValue, -1) };

        private static int ArachneDefeatCel(float age, int count)
        {
            foreach (var (until, cel) in ArachneDefeat)
                if (age < until) return cel < 0 || cel >= count ? count - 1 : cel;
            return count - 1;
        }

        private void StartDefeatClock()
        {
            _defeatStartedAt = AnimationTime;
            // Asleep it is already lying on its back.
            if (_indexedSpecies == ArachneSpecies && _sleeping) _defeatStartedAt -= ArachneRollSeconds;
        }
    }
}
