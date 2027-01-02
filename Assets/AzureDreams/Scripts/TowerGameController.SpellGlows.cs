using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Light of the magic that is not a spell cue (those light themselves, SpellCue.Illuminate): the crystals' circles,
    /// short flashes and the effects that stay on the floor. Written into the same 8 pools as every other light.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private struct GlowPulse
        {
            public Vector3 Position;
            public Color Color;
            public float Power, Radius, Age, Duration;
        }

        private const int MaxGlowPulses = 16;
        private const float GlowMergeSqr = 1.44f, GlowViewSqr = 144f;
        private readonly List<GlowPulse> _glowPulses = new(MaxGlowPulses), _deferredGlows = new();
        private static readonly Color MagicGlow = new(.66f, .6f, 1f);

        /// <summary>One flash of light on the surroundings (Reimagined).</summary>
        private void PulseGlow(Vector3 position, Color color, float power, float duration = .6f, float radius = 3.6f)
        {
            if (AssetMode.IsReimagined) AddGlowPulse(position, color, power, duration, radius);
        }

        private void AddGlowPulse(Vector3 position, Color color, float power, float duration, float radius)
        {
            var pulse = new GlowPulse { Position = position, Color = color, Power = power, Radius = radius, Duration = duration };
            // Decided while Koh is still walking: shown when he arrives, like the rest of the effect.
            if (_planningEarly) { _deferredGlows.Add(pulse); return; }
            // The same event often asks twice (generic magic sparkle + its own flash): the stronger one stays.
            for (int i = 0; i < _glowPulses.Count; i++)
            {
                var other = _glowPulses[i];
                if (other.Age > .05f || (other.Position - position).sqrMagnitude >= GlowMergeSqr) continue;
                if (power > other.Power) _glowPulses[i] = pulse;
                return;
            }
            if (_glowPulses.Count >= MaxGlowPulses) _glowPulses.RemoveAt(0);
            _glowPulses.Add(pulse);
        }

        private void FlushDeferredGlows()
        {
            if (_deferredGlows.Count == 0) return;
            if (_glowPulses.Count + _deferredGlows.Count > MaxGlowPulses) _glowPulses.Clear();
            for (int i = 0; i < _deferredGlows.Count && i < MaxGlowPulses; i++) _glowPulses.Add(_deferredGlows[i]);
            _deferredGlows.Clear();
        }

        private void ClearGlows()
        {
            _glowPulses.Clear();
            _deferredGlows.Clear();
        }

        private void TickGlowPulses(float deltaTime)
        {
            for (int i = _glowPulses.Count - 1; i >= 0; i--)
            {
                var pulse = _glowPulses[i];
                pulse.Age += deltaTime;
                if (pulse.Age >= pulse.Duration) _glowPulses.RemoveAt(i);
                else _glowPulses[i] = pulse;
            }
        }

        private int AddGlowPool(int count, Vector3 centre, float radius, Color color, float power)
        {
            if (power <= .001f) return count;
            for (int i = 0; i < count; i++)
                if (((Vector3)_targetLightPositions[i] - centre).sqrMagnitude < GlowMergeSqr) return count;
            _targetLightPositions[count] = new Vector4(centre.x, centre.y, centre.z, radius);
            _targetLightColors[count] = new Vector4(color.r * power, color.g * power, color.b * power, 0f);
            _targetLightSources[count] = null;
            return count + 1;
        }

        /// <summary>Adds the glows after the spell cues; scene lights take the slots that are left.</summary>
        private int WriteGlowPools(int count, Vector3 focus)
        {
            bool mobile = MobileProfile.Active;
            int limit = mobile ? 3 : 5;
            count = WriteCrystalGlow(_returnMagicShow, count, limit);
            count = WriteCrystalGlow(_waterShow, count, limit);
            count = WriteCrystalGlow(_oleemShow, count, limit);
            if (_oleemTail != _oleemShow) count = WriteCrystalGlow(_oleemTail, count, limit);
            for (int i = _glowPulses.Count - 1; i >= 0 && count < limit; i--)
            {
                var pulse = _glowPulses[i];
                count = AddGlowPool(count, pulse.Position, pulse.Radius, pulse.Color, pulse.Power * (1f - pulse.Age / pulse.Duration));
            }
            if (!AssetMode.IsReimagined) return count;
            // Lasting ones: the nearest first, without taking all the braziers' slots.
            int room = Mathf.Min(limit + 1 - count, mobile ? 2 : 3);
            float after = -1f;
            while (room-- > 0)
            {
                SpellGlow best = null;
                float bestSqr = GlowViewSqr;
                foreach (var glow in SpellGlow.Active)
                {
                    if (!glow) continue;
                    float sqr = (glow.transform.position - focus).sqrMagnitude;
                    if (sqr <= after || sqr >= bestSqr) continue;
                    best = glow;
                    bestSqr = sqr;
                }
                if (!best) break;
                after = bestSqr;
                count = AddGlowPool(count, best.Centre, best.Radius, best.Color, best.Level);
            }
            return count;
        }

        private int WriteCrystalGlow(ReturnMagicShow show, int count, int limit)
        {
            if (show == null || !AssetMode.IsReimagined) return count;
            for (int i = 0; count < limit && show.Light(i, out var centre, out float radius, out var color, out float power); i++)
                count = AddGlowPool(count, centre, radius, color, power);
            return count;
        }

        private sealed partial class ReturnMagicShow
        {
            private int _lightTick;

            /// <summary>Light 0 is the circle (drawn up to tick 31, beams until 64, gone at 79); the others, the familiars' circles.</summary>
            internal bool Light(int index, out Vector3 centre, out float radius, out Color color, out float power)
            {
                color = _water ? new Color(.26f, .5f, 1f) : new Color(.34f, 1f, .46f);
                if (index == 0)
                {
                    float draw = Mathf.Clamp01(_lightTick / (float)CircleCompleteTick);
                    float fade = Mathf.InverseLerp(CircleLastTick, FadeStartTick, _lightTick);
                    centre = _ground + Vector3.up * .45f;
                    radius = 3f + 1.6f * draw;
                    power = (_lightTick >= CircleCompleteTick ? 1.05f + .12f * Mathf.Sin(_lightTick * .9f) : .62f * draw) * fade;
                    return true;
                }
                centre = default;
                radius = 2.6f;
                power = 0f;
                if (_recoveryCircles == null || index > _recoveryCircles.Length) return false;
                var circle = _recoveryCircles[index - 1];
                if (!circle || !circle.activeSelf) return true;
                centre = circle.transform.position + Vector3.up * .4f;
                power = .7f;
                return true;
            }
        }
    }
}
