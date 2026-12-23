using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        // Univern and Kid hold half a wing beat in each native group: 0..4 lifts the wings, 5..9 brings them down. The original
        // swaps the two tables whenever one ends, standing or moving (update_entity_movement_and_ground_height 0x8017449C /
        // 0x80174494, Kid update_actor_callbacks_and_terrain), and moves the body against the beat.
        private static readonly int[] UnivernBeat = { 4, 2, 2, 4, 8, 6, 4, 2, 2, 4 };
        private static readonly int[] KidBeat = { 8, 4, 8, 6, 4, 6 };
        private const int UnivernLiftTicks = 20, KidLiftTicks = 20, WingFallbackStep = 5;
        private const float UnivernBob = 16f / 64f, KidBob = 4f / 64f;
        private float _wingBob, _wingHover;

        private static bool BeatsWings(int species) => species is 4 or 17;
        private static int[] WingBeat(int species) => species == 17 ? UnivernBeat : KidBeat;

        private static int WingTotal(int species)
        {
            int total = 0;
            foreach (int ticks in WingBeat(species)) total += ticks;
            return total;
        }

        private static int WingCel(int species, float time)
        {
            var beat = WingBeat(species);
            float ticks = Mathf.Repeat(time * SpriteTicks, WingTotal(species));
            for (int i = 0; i < beat.Length; i++)
                if ((ticks -= beat[i]) < 0f) return i;
            return beat.Length - 1;
        }

        // Spare sheet, used until the streamed one arrives: its five walking columns are the wings coming down.
        private int WingFallbackColumn()
        {
            int step = Mathf.FloorToInt(AnimationTime * SpriteTicks / WingFallbackStep) % 8;
            return WalkStart + (step < 5 ? step : 8 - step);
        }

        /// <summary>Height of the body in the world: it dips while the wings come down and rises while they lift.</summary>
        private float WingHeight(bool awake, bool flying)
        {
            // The original hovers 0.5 (Kid) to 0.75 (Univern) of a tile up; here only enough for the dip to touch the floor.
            _wingHover = Mathf.MoveTowards(_wingHover, awake ? 1f : 0f, Time.deltaTime / 0.15f);
            _wingBob = Mathf.MoveTowards(_wingBob, awake && flying ? 1f : 0f, Time.deltaTime / 0.15f);
            if (_wingHover <= 0f) return 0f;
            // The original sine lasts 21 ticks and restarts with each 19-tick beat; one full wave per beat avoids that jump.
            bool univern = _indexedSpecies == 17;
            float phase = (AnimationTime * SpriteTicks - (univern ? UnivernLiftTicks : KidLiftTicks)) / WingTotal(_indexedSpecies);
            return (_wingHover - Mathf.Sin(phase * Mathf.PI * 2f) * _wingBob) * (univern ? UnivernBob : KidBob);
        }
    }
}
