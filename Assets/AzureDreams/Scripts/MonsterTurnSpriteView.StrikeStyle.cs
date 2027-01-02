using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        private enum StrikeArchetype : byte
        {
            Standard,
            Heavy,
            Agile,
            Aerial,
            Springy
        }

        private readonly struct StrikeProfile
        {
            public readonly float WindupEnd;
            public readonly float Pullback;
            public readonly float PeakReach;
            public readonly float RecoverySeconds;
            public readonly float WindupArcY;
            public readonly float ImpactArcY;
            public readonly float WindupSquashY;
            public readonly float ImpactStretchY;
            public readonly float SettleBounce;

            public StrikeProfile(float windupEnd, float pullback, float peakReach, float recoverySeconds,
                float windupArcY, float impactArcY, float windupSquashY, float impactStretchY, float settleBounce)
            {
                WindupEnd = windupEnd;
                Pullback = pullback;
                PeakReach = peakReach;
                RecoverySeconds = recoverySeconds;
                WindupArcY = windupArcY;
                ImpactArcY = impactArcY;
                WindupSquashY = windupSquashY;
                ImpactStretchY = impactStretchY;
                SettleBounce = settleBounce;
            }
        }

        private static readonly StrikeProfile StandardStrike = new(0.22f, -0.26f, 1.48f, 0.095f, 0.00f, 0.02f, 0.95f, 1.05f, 0.03f);
        private static readonly StrikeProfile HeavyStrike = new(0.30f, -0.36f, 1.56f, 0.135f, -0.02f, 0.01f, 0.91f, 1.08f, 0.055f);
        private static readonly StrikeProfile AgileStrike = new(0.16f, -0.22f, 1.62f, 0.075f, 0.01f, 0.06f, 0.94f, 1.09f, 0.025f);
        private static readonly StrikeProfile AerialStrike = new(0.25f, -0.28f, 1.54f, 0.105f, 0.08f, -0.03f, 1.04f, 0.95f, 0.035f);
        private static readonly StrikeProfile SpringyStrike = new(0.26f, -0.30f, 1.46f, 0.115f, -0.01f, 0.10f, 0.87f, 1.12f, 0.07f);

        private StrikeArchetype _strikeArchetype;
        private bool _strikeArchetypeResolved;
        private Vector3 _motionBaseScale;
        private bool _motionScaleCaptured;
        private float _secondaryScaleY = 1f;
        private float _secondaryScaleVel;
        private float _presentedAngle;
        private bool _presentedAngleReady;
        private int _bossEnrageLevel;
        private float _bossEnragePulseUntil;
        private float _victoryHopStarted = -10f;
        private const float VictoryHopDuration = 0.48f;

        internal void SetBossEnrageLevel(int level) => _bossEnrageLevel = Mathf.Clamp(level, 0, 2);

        internal void TriggerBossEnragePulse(bool strong)
        {
            if (!AssetMode.IsReimagined) return;
            _bossEnragePulseUntil = Mathf.Max(_bossEnragePulseUntil, Time.time + (strong ? 0.28f : 0.20f));
            _secondaryScaleVel += strong ? -3.4f : -2.2f;
        }

        internal void TriggerVictoryHop()
        {
            if (!AssetMode.IsReimagined) return;
            _victoryHopStarted = Time.time;
            _secondaryScaleVel += 2.6f;
        }

        private StrikeArchetype CurrentStrikeArchetype
        {
            get
            {
                if (_strikeArchetypeResolved) return _strikeArchetype;
                _strikeArchetypeResolved = true;
                _strikeArchetype = ClassifyStrikeArchetype(DefeatSpecies);
                return _strikeArchetype;
            }
        }

        private ref readonly StrikeProfile CurrentStrikeProfile
        {
            get
            {
                switch (CurrentStrikeArchetype)
                {
                    case StrikeArchetype.Heavy: return ref HeavyStrike;
                    case StrikeArchetype.Agile: return ref AgileStrike;
                    case StrikeArchetype.Aerial: return ref AerialStrike;
                    case StrikeArchetype.Springy: return ref SpringyStrike;
                    default: return ref StandardStrike;
                }
            }
        }

        private static StrikeArchetype ClassifyStrikeArchetype(int species) => species switch
        {
            // Heavy bruisers: deep windup, strong impact, weighty follow-through.
            20 or 22 or 28 or 31 or 42 or 43 or 44 or 45 or 64 or 81 => StrikeArchetype.Heavy,
            // Agile strikers: snappy anticipation, fast lunge, crisp recovery.
            1 or 9 or 14 or 19 or 21 or 32 or 35 or 36 or 40 or 67 or 71 => StrikeArchetype.Agile,
            // Aerial swoopers: rise on windup, dive into impact, lift on follow-through.
            3 or 4 or 8 or 13 or 17 or 38 or 41 or 59 or 75 or 78 => StrikeArchetype.Aerial,
            // Springy bouncers: squash anticipation, hopping lunge, elastic settle.
            10 or 25 or 27 or 60 or 61 or 62 or 63 or 70 or 76 or 80 => StrikeArchetype.Springy,
            _ => StrikeArchetype.Standard
        };

        private float StrikeRecoveryDuration => AssetMode.IsReimagined
            ? CurrentStrikeProfile.RecoverySeconds
            : StrikeRecoverySeconds;

        private float EvaluateStrikeReach(float progress, out float arcY, out float strikeScaleY)
        {
            if (!AssetMode.IsReimagined)
            {
                arcY = 0f;
                strikeScaleY = 1f;
                return StrikeReach(progress);
            }

            ref readonly var p = ref CurrentStrikeProfile;
            if (progress >= StrikeContact)
            {
                float r = Mathf.Clamp01((progress - StrikeContact) / (1f - StrikeContact));
                float smooth = Mathf.SmoothStep(0f, 1f, r);
                // Follow-through: slight elastic settle on recovery after impact.
                float settle = Mathf.Sin(r * Mathf.PI) * p.SettleBounce;
                arcY = Mathf.Lerp(p.ImpactArcY, 0f, smooth);
                strikeScaleY = Mathf.Lerp(p.ImpactStretchY, 1f, smooth) - settle;
                return Mathf.Lerp(p.PeakReach, 0f, smooth);
            }

            float t = progress / StrikeContact;
            if (t < p.WindupEnd)
            {
                float w = Mathf.SmoothStep(0f, 1f, t / p.WindupEnd);
                arcY = p.WindupArcY * w;
                strikeScaleY = Mathf.Lerp(1f, p.WindupSquashY, w);
                return p.Pullback * w;
            }

            float s = Mathf.SmoothStep(0f, 1f, (t - p.WindupEnd) / (1f - p.WindupEnd));
            arcY = Mathf.Lerp(p.WindupArcY, p.ImpactArcY, s);
            // Brief smear-frame stretch during peak forward velocity on agile/enraged strikes.
            float smear = (CurrentStrikeArchetype == StrikeArchetype.Agile || _bossEnrageLevel > 0)
                ? Mathf.Sin(s * Mathf.PI) * 0.06f : 0f;
            strikeScaleY = Mathf.Lerp(p.WindupSquashY, p.ImpactStretchY, s) - smear;
            return Mathf.Lerp(p.Pullback, p.PeakReach, s);
        }

        private float SmoothDirectionalAngle(float targetAngle, bool instant)
        {
            if (!AssetMode.IsReimagined || instant || !_presentedAngleReady)
            {
                _presentedAngle = targetAngle;
                _presentedAngleReady = true;
                return targetAngle;
            }

            float delta = Mathf.DeltaAngle(_presentedAngle, targetAngle);
            if (Mathf.Abs(delta) < 1f)
            {
                _presentedAngle = targetAngle;
                return targetAngle;
            }

            // Fast turn (~1800 deg/s when attacking, ~1350 deg/s when turning/walking) so a 180° flip
            // shows 2–3 intermediate octant cels in ~0.06–0.10s without lagging gameplay.
            float speed = _progress < 1f ? 2200f : 1400f;
            _presentedAngle = Mathf.MoveTowardsAngle(_presentedAngle, targetAngle, speed * Time.deltaTime);
            return _presentedAngle;
        }

        private void ApplySecondaryMotionScale(float idleHeight, float strikeScaleY, bool hit, bool walking, bool sleeping)
        {
            if (!AssetMode.IsReimagined || _beldoSprites != null || TowerGameController.ReduceMotionEnabled)
            {
                if (_motionScaleCaptured)
                {
                    transform.localScale = _motionBaseScale;
                    _motionScaleCaptured = false;
                    _secondaryScaleY = 1f;
                    _secondaryScaleVel = 0f;
                }
                return;
            }

            float targetY = idleHeight * strikeScaleY;
            if (hit && _locomotion)
            {
                float hp = _locomotion.HitProgress;
                targetY *= 1f - 0.09f * Mathf.Sin(hp * Mathf.PI);
            }
            else if (walking && !sleeping && _progress >= 1f)
            {
                // Subtle volume-preserving stride bounce (secondary squash/stretch on footfalls).
                float stride = _partyStrideActive ? _walkProgress : Mathf.Repeat(_walkProgress + _gaitOffset, 1f);
                float bounce = Mathf.Sin(stride * Mathf.PI * 4f);
                targetY *= 1f + bounce * (_running ? 0.032f : 0.02f);
            }
            if (_bossEnrageLevel > 0 && !sleeping && !_defeated)
            {
                float rate = _bossEnrageLevel >= 2 ? 12f : 7.5f;
                float amp = _bossEnrageLevel >= 2 ? 0.028f : 0.014f;
                targetY *= 1f + Mathf.Sin(Time.time * rate) * amp;
            }
            if (Time.time < _bossEnragePulseUntil)
            {
                float rem = (_bossEnragePulseUntil - Time.time) / 0.28f;
                targetY *= 1f - 0.07f * Mathf.Sin(Mathf.Clamp01(rem) * Mathf.PI);
            }
            float hopElapsed = Time.time - _victoryHopStarted;
            if (hopElapsed >= 0f && hopElapsed < VictoryHopDuration)
            {
                float u = hopElapsed / VictoryHopDuration;
                targetY *= 1f + Mathf.Sin(u * Mathf.PI * 2f) * 0.09f;
            }

            if (!_motionScaleCaptured && Mathf.Abs(targetY - 1f) < 0.0005f && Mathf.Abs(_secondaryScaleY - 1f) < 0.0005f)
                return;

            if (!_motionScaleCaptured)
            {
                _motionBaseScale = transform.localScale;
                _motionScaleCaptured = true;
            }

            // Critically-damped spring for smooth secondary lag and settle.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            const float stiffness = 320f;
            const float damping = 28f;
            float force = (targetY - _secondaryScaleY) * stiffness - _secondaryScaleVel * damping;
            _secondaryScaleVel += force * dt;
            _secondaryScaleY = Mathf.Clamp(_secondaryScaleY + _secondaryScaleVel * dt, 0.80f, 1.22f);

            if (Mathf.Abs(_secondaryScaleY - 1f) < 0.0005f && Mathf.Abs(_secondaryScaleVel) < 0.005f && Mathf.Abs(targetY - 1f) < 0.0005f)
            {
                transform.localScale = _motionBaseScale;
                _motionScaleCaptured = false;
                _secondaryScaleY = 1f;
                _secondaryScaleVel = 0f;
                return;
            }

            Vector3 scale = _motionBaseScale;
            scale.y *= _secondaryScaleY;
            scale.x /= Mathf.Sqrt(Mathf.Max(0.5f, _secondaryScaleY));
            if (transform.localScale != scale) transform.localScale = scale;
        }
    }
}
