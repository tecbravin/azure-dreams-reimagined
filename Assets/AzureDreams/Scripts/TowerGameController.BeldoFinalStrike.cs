using System.Collections;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // "Lethal Soul Shooter", from the retail code (30 ticks per second):
        // - finale script DUNGEON.BIN ~0x135E7DC: create_encounter_actor_object, voice, 48 frames, Koh attacks;
        // - advance_actor_attack_sequence (0x800B348C): the normal sword attack, except that the effect adds 60
        //   ticks to the action timer (6) and Koh stays frozen in the air, sword raised, until it runs out;
        // - update_dungeon_actor_behavior (0x80170F68): 60 ticks of gathering energy while Koh brightens by 3 per
        //   tick (0x80..0xFC), then nine ticks throwing eight sparks each forward as the sword comes down.
        // Remake additions: the Redesigned hover is higher, and the light, the shake and the spark sprite are ours.
        private const float StrikeLaunch = 8f, StrikeFreeze = 12f, StrikeRelease = 79f, StrikeImpact = 84f;
        private const float StrikeReturn = 111f, StrikeEnd = 113f;
        private const float StrikeStep = 2f / 64f;        // forward travel per tick, 64 units = one tile
        private const float StrikeRise = 1.265625f / 64f; // initial climb per tick (0xFFEBC000)

        /// <summary>Attack cel (1..9, 0 = standing) at a tick; durations from animation groups 124..130.</summary>
        internal static int SeraphimStrikeCel(float tick) =>
            tick < 2f ? 0 : tick < 6f ? 1 : tick < 10f ? 2 : tick < StrikeRelease + 2f ? KohSpriteView.StrikeRaisedCel :
            tick < 85f ? 4 : tick < 91f ? 5 : tick < 99f ? 6 : tick < 105f ? 7 : tick < 109f ? 8 : tick < StrikeEnd ? 9 : 0;

        /// <summary>x = tiles towards Beldo, y = height, at a tick.</summary>
        internal static Vector2 SeraphimStrikeOffset(float tick, float hover)
        {
            if (tick <= StrikeLaunch || tick >= StrikeEnd) return Vector2.zero;
            float air = StrikeFreeze - StrikeLaunch, half = air * StrikeStep, top = air * StrikeRise;
            if (tick < StrikeFreeze) return new Vector2((tick - StrikeLaunch) * StrikeStep, (tick - StrikeLaunch) * StrikeRise);
            if (tick < StrikeRelease)
                return new Vector2(half, top + hover * Mathf.SmoothStep(0f, 1f, (tick - StrikeFreeze) / 45f));
            float fall = Mathf.Clamp01((tick - StrikeRelease) / (StrikeImpact - StrikeRelease));
            float forward = half + half * fall;
            if (tick >= StrikeReturn) forward *= (StrikeEnd - tick) / (StrikeEnd - StrikeReturn);
            return new Vector2(forward, (top + hover) * (1f - fall * fall));
        }

        private IEnumerator BeldoSwordStrike(int generation)
        {
            int enemy = BeldoCreatureIndex();
            if (generation != _beldoGeneration || enemy < 0 || !_player) yield break;
            BeldoCloseWindow();
            var player = _player.transform;
            Vector3 start = player.position;
            Vector3 toward = CellPosition(_creatures[enemy].Cell) - start;
            toward.y = 0f;
            Vector3 direction = toward.sqrMagnitude > .001f ? toward.normalized : Vector3.forward;
            Vector2 facing = new(direction.x, direction.z);
            float hover = AssetMode.IsReimagined ? .3f : 0f;
            var sparks = SeraphimSparks();
            bool landed = false, released = false;
            int emitted = 0;
            try
            {
                for (float tick = 0f; tick < StrikeEnd; tick += Time.unscaledDeltaTime * RetailFrameRate)
                {
                    if (generation != _beldoGeneration || !player) yield break;
                    if (_beldoSkipping) break;
                    Vector2 offset = SeraphimStrikeOffset(tick, hover);
                    player.position = start + direction * offset.x + Vector3.up * offset.y;
                    _kohSprite?.PresentSeraphimStrike(facing, SeraphimStrikeCel(tick));
                    ActorSpriteDepth.Glow(_player, new Color(1f, .98f, .86f), SeraphimGlow(tick));
                    for (; emitted < (int)tick; emitted++) EmitSeraphimSparks(sparks, emitted, player.position, direction);
                    if (!released && tick >= StrikeRelease)
                    {
                        released = true;
                        PlayRetailSound(RetailSfx.WeaponSwing);
                        StartCoroutine(SpellLightFlash(player.position + Vector3.up * .5f + direction * .4f,
                            new Color(1f, .95f, .75f), 4f));
                    }
                    if (!landed && tick >= StrikeImpact)
                    {
                        landed = true;
                        LandBeldoRescueStrike(enemy);
                        ShakeCamera(.12f, .35f);
                    }
                    yield return null;
                }
                if (!landed) LandBeldoRescueStrike(enemy);
            }
            finally
            {
                if (sparks)
                {
                    sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    Destroy(sparks.gameObject, 1.5f);
                }
                // Floor changes/reset may cancel the coroutine while Koh is airborne.
                // Never overwrite the position of a newer scene/player on cancellation.
                _kohSprite?.PresentSeraphimStrike(facing, 0);
                if (generation == _beldoGeneration && player)
                {
                    player.position = start;
                    _playerLocomotion?.Present(direction, 0f, false);
                }
            }
        }

        /// <summary>Retail brightens Koh from 0x80 to 0xFC in 42 ticks, holds it and fades at the same rate.</summary>
        internal static float SeraphimGlow(float tick)
        {
            const float full = .55f, ramp = 42f, fade = 60f;
            return tick < 7f ? 0f : tick < fade ? full * Mathf.Clamp01((tick - 7f) / ramp) :
                full * Mathf.Clamp01(1f - (tick - fade) / ramp);
        }

        private ParticleSystem SeraphimSparks()
        {
            if (!SpellParticleMaterial()) return null; // "Particles" off
            var system = NewSpellParticles("Seraphim strike energy", null, _player.transform.position, MobileProfile.Active ? 220 : 400);
            var main = system.main;
            main.loop = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            Fade(system, new Color(1f, 1f, .92f), new Color(1f, .86f, .45f));
            system.Play();
            return system;
        }

        /// <summary>The sparks one retail tick creates; counts, offsets and speeds come from the effect's code.</summary>
        private static void EmitSeraphimSparks(ParticleSystem system, int tick, Vector3 koh, Vector3 direction)
        {
            if (!system) return;
            Vector3 feet = koh + Vector3.down * .55f;
            const float unit = 1f / 64f, rise = 1.5f * unit * RetailFrameRate;
            static float Side(float units) => Random.Range(-units, units) * unit;

            var emitParams = new ParticleSystem.EmitParams { startColor = new Color(1f, .97f, .85f) };
            // Energy drawn in from up to a tile away (create_timed_offset_motion_effect, every fourth tick).
            if (tick is >= 7 and < 60 && (tick & 3) == 3)
            {
                var away = new Vector3(Side(64f), Side(64f), Side(64f));
                float life = Random.Range(.35f, .7f);
                emitParams.position = feet + Vector3.up * .5f + away;
                emitParams.velocity = -away / life;
                emitParams.startLifetime = life;
                emitParams.startSize = Random.Range(.14f, .22f);
                system.Emit(emitParams, 1);
            }
            int rising = tick < 10 ? 0 : tick < 20 ? 1 : tick < 30 ? 2 : tick < 40 ? 3 : tick < 50 ? 4 : tick < 60 ? 5 :
                tick < 74 ? 5 : 0;
            bool lite = MobileProfile.Active;
            if (lite && rising > 1) rising = (rising + 1) / 2;
            for (int i = 0; i < rising; i++)
            {
                emitParams.position = feet + new Vector3(Side(32f), Random.Range(16f, 79f) * unit, Side(32f));
                emitParams.velocity = Vector3.up * rise;
                emitParams.startLifetime = Random.Range(.25f, .45f);
                emitParams.startSize = Random.Range(.05f, .1f);
                system.Emit(emitParams, 1);
            }
            if (tick is < 74 or > 82) return;
            int burstCount = lite ? 4 : 8;
            for (int i = 0; i < burstCount; i++)
            {
                // 24 units per tick, losing a fifth of the speed each tick: 120 units in all.
                float life = Random.Range(.3f, .5f);
                emitParams.position = feet + new Vector3(Side(32f), Random.Range(24f, 55f) * unit, Side(32f));
                emitParams.velocity = direction * (120f * unit / life) + Vector3.up * rise;
                emitParams.startLifetime = life;
                emitParams.startSize = Random.Range(.08f, .15f);
                system.Emit(emitParams, 1);
            }
        }

        /// <summary>
        /// After the blow Beldo shrinks to two fifths in 120 ticks, giving off six white sparks per tick
        /// (advance_encounter_actor_effect_phase, phase 0); he is removed when his last words close.
        /// </summary>
        private IEnumerator BeldoDwindle(int generation)
        {
            int enemy = BeldoCreatureIndex();
            var view = enemy >= 0 ? _creatures[enemy].View : null;
            if (!view || _beldoSkipping) yield break;
            var body = view.transform;
            Vector3 scale = body.localScale, position = body.position;
            var sparks = SeraphimSparks();
            int emitted = 0;
            int sparksPerTick = MobileProfile.Active ? 3 : 6;
            var emitParams = new ParticleSystem.EmitParams
            {
                startLifetime = 14f / RetailFrameRate,
                startColor = Color.white
            };
            for (float tick = 0f; tick < 120f; tick += Time.unscaledDeltaTime * RetailFrameRate)
            {
                if (generation != _beldoGeneration || !body || _beldoSkipping || BeldoCreatureIndex() != enemy) break;
                float size = BeldoDwindleScale(tick);
                body.localScale = scale * size;
                body.position = position + Vector3.down * (.55f * (1f - size)); // keep his feet on the floor
                emitParams.position = position + Vector3.up * (size * .5f - .55f);
                for (; sparks && emitted < (int)tick; emitted++)
                for (int i = 0; i < sparksPerTick; i++)
                {
                    emitParams.velocity = Random.insideUnitSphere * 1.3f;
                    emitParams.startSize = Random.Range(.04f, .08f);
                    sparks.Emit(emitParams, 1);
                }
                yield return null;
            }
            if (!sparks) yield break;
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(sparks.gameObject, 1.5f);
        }

        internal static float BeldoDwindleScale(float tick) => 1f - Mathf.Clamp(tick, 0f, 120f) * 20f / 4096f;
    }
}
