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
        private readonly PartyGaugeState[] _partyGaugeStates = new PartyGaugeState[9];

        // Cosmetic only: numbers, status, damage and turn resolution use the real values immediately.
        private float PartyGaugeFraction(int cache, ActorRecord actor, bool mp, int current, int max, float now)
        {
            return GaugeFraction(ref _partyGaugeStates[cache * 2 + (mp ? 1 : 0)], actor, current, max, now, !mp);
        }

        private void DrawPartyResourceBar(Rect bar, int cache, ActorRecord actor, bool mp, int current, int max, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            float now = Time.unscaledTime;
            float edge = PartyGaugeFraction(cache, actor, mp, current, max, now);
            ref var state = ref _partyGaugeStates[cache * 2 + (mp ? 1 : 0)];
            DrawPartyVitalsBar(bar, Mathf.Min(edge, state.Target), color);
            if (AssetMode.IsReimagined && state.From < state.Target && edge > state.From)
            {
                // Only the recovered portion glows. It never extends past the animated fill.
                float gain = Mathf.Clamp01(1f - (now - state.Started) / .42f);
                if (gain > 0f)
                {
                    float inner = Mathf.Max(0f, bar.width - 4f);
                    Color tint = mp ? new Color(.68f, .94f, 1f, .65f * gain)
                                    : new Color(.55f, 1f, .66f, .9f * gain);
                    DrawHudFill(new Rect(bar.x + 2f + inner * state.From, bar.y + 2f,
                        inner * (edge - state.From), bar.height - 4f), tint);
                }
            }
            if (!mp && _criticalFlashesEnabled && _criticalBarActors[cache] == actor && now < _criticalBarUntil[cache])
                DrawHudFill(bar, new Color(1f, 0f, 0f, Mathf.Min(.95f, (_criticalBarUntil[cache] - now) * 5f)));
            if (edge <= state.Target) return;

            float remaining = (edge - state.Target) / (state.From - state.Target);
            Color trail = mp ? new Color(.65f, .90f, 1f, .48f * remaining)
                             : new Color(1f, .49f + .33f * remaining, .38f + .29f * remaining, .95f * remaining);
            float width = Mathf.Max(0f, bar.width - 4f);
            DrawHudFill(new Rect(bar.x + 2f + width * state.Target, bar.y + 2f,
                width * (edge - state.Target), bar.height - 4f), trail);
        }

        /// <summary>Experience inside the current level: empty right after a level up, full at the next one.</summary>
        private float PartyExperienceFraction(int cache, ActorRecord actor, float now)
        {
            int level = ClampActorLevel(actor.Level);
            if (level >= HighestActorLevel) return 1f;
            int start = ExperienceThresholds[level - 1], end = ExperienceThresholds[level];
            return GaugeFraction(ref _partyGaugeStates[6 + cache], actor, actor.Experience - start, end - start, now);
        }

        private static float GaugeFraction(ref PartyGaugeState state, ActorRecord actor, int current, int max, float now, bool health = false)
        {
            float target = Mathf.Clamp01(current / (float)Mathf.Max(1, max));
            if (state.Actor != actor || state.Max != max || now < state.Started)
            {
                state.Actor = actor; state.Max = max;
                state.From = state.Target = target; state.Started = now;
                return target;
            }
            bool damage = health && state.From > state.Target;
            float elapsed = now - state.Started;
            float progress = damage ? (elapsed - .10f) / .34f : elapsed / .15f;
            float displayed = Mathf.SmoothStep(state.From, state.Target, progress);
            if (state.Target != target)
            {
                // Chain hits from the visible edge. Healing cancels any remaining loss overlay.
                if (target < state.Target) displayed = Mathf.Max(displayed, state.Target);
                else displayed = Mathf.Min(displayed, state.Target);
                state.From = displayed; state.Target = target; state.Started = now;
            }
            return displayed;
        }
    }
}
