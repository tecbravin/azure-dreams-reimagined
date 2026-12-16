using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private struct PartyGaugeState
        {
            internal ActorRecord Actor;
            internal int Max;
            internal float From, Target, Started;
        }
        private readonly PartyGaugeState[] _partyGaugeStates = new PartyGaugeState[6];

        // Cosmetic only: numbers, status, damage and turn resolution use the real values immediately.
        private float PartyGaugeFraction(int cache, ActorRecord actor, bool mp, int current, int max, float now)
        {
            int index = cache * 2 + (mp ? 1 : 0);
            ref var state = ref _partyGaugeStates[index];
            float target = Mathf.Clamp01(current / (float)Mathf.Max(1, max));
            if (state.Actor != actor || state.Max != max || now < state.Started)
            {
                state.Actor = actor; state.Max = max;
                state.From = state.Target = target; state.Started = now;
                return target;
            }
            float displayed = Mathf.Lerp(state.From, state.Target, Mathf.SmoothStep(0f, 1f, (now - state.Started) / .15f));
            if (state.Target != target)
            {
                state.From = displayed; state.Target = target; state.Started = now;
            }
            return displayed;
        }
    }
}
