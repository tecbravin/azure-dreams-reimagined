using System.Collections.Generic;
using System.Collections;
using AzureDreams.Core;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined spell effects layered on the original spell presentation (SpellPresentation.cs): a particle
    /// trail on every projectile, an impact burst, dynamic lighting via SpellCue and a small camera shake. The look follows the spell's genus
    /// (family) and the caster's element; Koh's mix magic follows the element and the weapon held (sword:
    /// fast slashes; wand: a rising spiral of sparks). Classic shows only the original presentation.
    /// Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum VfxKind { Fire, Water, Wind, Poison, Shadow, Spark, Sleep }

        private static Material _spellParticleMaterial;
        private float _impactShakeUntil, _impactShakeStrength;

        private static VfxKind SpellVfxKind(int family, int element, Color color)
        {
            switch (family)
            {
                case 4: return VfxKind.Poison;
                case 10: case 17: return VfxKind.Shadow;
                case 11: return VfxKind.Spark;
                case 12: return VfxKind.Sleep;
            }
            if (family == 5)
                return color.b > color.r && color.b > color.g ? VfxKind.Water : color.g > color.r ? VfxKind.Wind : VfxKind.Fire;
            return element == Element.Water ? VfxKind.Water : element == Element.Wind ? VfxKind.Wind : VfxKind.Fire;
        }

        private static (Color A, Color B) VfxColors(VfxKind kind) => kind switch
        {
            VfxKind.Fire => (new Color(1f, .78f, .25f), new Color(1f, .22f, .05f)),
            VfxKind.Water => (new Color(.75f, .95f, 1f), new Color(.2f, .55f, 1f)),
            VfxKind.Wind => (new Color(.85f, 1f, .8f), new Color(.3f, .95f, .55f)),
            VfxKind.Poison => (new Color(.65f, 1f, .3f), new Color(.25f, .55f, .1f)),
            VfxKind.Shadow => (new Color(.85f, .55f, 1f), new Color(.3f, .1f, .5f)),
            VfxKind.Spark => (new Color(1f, 1f, .75f), new Color(1f, .8f, .2f)),
            _ => (new Color(.8f, .82f, 1f), new Color(.45f, .45f, 1f)),
        };

        private static void ReleaseSpellParticleMaterial()
        {
            if (!_spellParticleMaterial) return;
            Destroy(_spellParticleMaterial);
            _spellParticleMaterial = null;
        }

        private static readonly GradientAlphaKey[] SpellFadeAlphaKeys =
            { new GradientAlphaKey(.95f, 0f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0f, 1f) };
        private static readonly AnimationCurve SpellPuffGrowCurve = AnimationCurve.Linear(0f, .6f, 1f, 1.8f);
        private static readonly ParticleSystem.Burst[] OneBurst = new ParticleSystem.Burst[1];
        private static readonly ParticleSystem.Burst[] TwoBursts = new ParticleSystem.Burst[2];

        private static void SetSingleBurst(ParticleSystem.EmissionModule emission, short count)
        {
            OneBurst[0] = new ParticleSystem.Burst(0f, count);
            emission.SetBursts(OneBurst);
        }

        private static void SetDoubleBurst(ParticleSystem.EmissionModule emission, short first, float secondTime, short second)
        {
            TwoBursts[0] = new ParticleSystem.Burst(0f, first);
            TwoBursts[1] = new ParticleSystem.Burst(secondTime, second);
            emission.SetBursts(TwoBursts);
        }

        private static Material SpellParticleMaterial()
        {
            if (!ParticlesEnabled) return null; // "Particles" off: no trails, bursts or sparks
            if (_spellParticleMaterial) return _spellParticleMaterial;
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return null;
            _spellParticleMaterial = new Material(shader) { name = "Spell particles (runtime)", hideFlags = HideFlags.DontSave };
            _spellParticleMaterial.SetFloat("_Boost", 1.9f); // HDR, so the bloom catches the sparks
            return _spellParticleMaterial;
        }

        // Each key has immutable module settings. Never share a sword arc with a wand or another element.
        private const int CombatBurstLimit = 24;
        private const int CriticalBurstKey = 26, PollenBurstKey = 27;
        private Transform _spellParticleRoot;
        private readonly List<(int Key, ParticleSystem System, float Until)> _combatBursts = new(CombatBurstLimit);

        private readonly List<(int Key, ParticleSystem System)> _idleBursts = new(CombatBurstLimit);
        private int _activeCriticalBursts;

        private bool ReplayCombatBurst(int key, Vector3 position, float duration, Quaternion? rotation = null)
        {
            int burstLimit = MobileProfile.Active ? 14 : CombatBurstLimit;
            // Leave two slots for critical hits even during room-wide attacks.
            if (_combatBursts.Count >= burstLimit ||
                (key != CriticalBurstKey && _combatBursts.Count - _activeCriticalBursts >= burstLimit - 2))
                return true;
            for (int i = _idleBursts.Count - 1; i >= 0; i--)
            {
                var entry = _idleBursts[i];
                if (entry.Key != key) continue;
                _idleBursts.RemoveAt(i);
                var system = entry.System;
                if (!system) continue;
                system.transform.position = position;
                if (rotation.HasValue) system.transform.rotation = rotation.Value;
                system.gameObject.SetActive(true);
                system.Play();
                _combatBursts.Add((key, system, Time.time + duration));
                if (key == CriticalBurstKey) _activeCriticalBursts++;
                return true;
            }
            if (_combatBursts.Count + _idleBursts.Count >= burstLimit)
            {
                var old = _idleBursts[0].System;
                _idleBursts.RemoveAt(0);
                if (old) DestroyGenerated(old.gameObject);
            }
            return false;
        }

        private void PlayCombatBurst(int key, ParticleSystem system, float duration)
        {
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var main = system.main;
            main.duration = .1f; // Last burst at .08s. IsAlive includes the particle tail.
            system.Play();
            if (key == CriticalBurstKey) _activeCriticalBursts++;
            _combatBursts.Add((key, system, Time.time + duration));
        }

        private void TickCombatBursts(float now)
        {
            bool particlesOn = ParticlesEnabled;
            for (int i = _combatBursts.Count - 1; i >= 0; i--)
            {
                var entry = _combatBursts[i];
                if (particlesOn && now < entry.Until && entry.System &&
                    ((entry.System.time < .09f && entry.System.IsAlive(false)) || entry.System.particleCount > 0)) continue; // last burst at .08s; a finished one frees its slot at once, the deadline is for paused (off-screen) ones
                _combatBursts.RemoveAt(i);
                if (entry.Key == CriticalBurstKey) _activeCriticalBursts--;
                if (!entry.System) continue;
                entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                entry.System.gameObject.SetActive(false);
                _idleBursts.Add((entry.Key, entry.System));
            }
        }

        private ParticleSystem NewSpellParticles(string name, Transform parent, Vector3 position, int max)
        {
            var go = new GameObject(name);
            // Track one floor owner, so expiring one-shots never leave dead entries in _generated.
            if (!parent)
            {
                if (!_spellParticleRoot)
                {
                    _spellParticleRoot = new GameObject("Spell particles").transform;
                    _spellParticleRoot.SetParent(transform, false);
                    _generated.Add(_spellParticleRoot.gameObject);
                }
                parent = _spellParticleRoot;
            }
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.maxParticles = max;
            main.playOnAwake = false;
            main.loop = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SpellParticleMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private static void Fade(ParticleSystem system, Color a, Color b)
        {
            var col = system.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) }, SpellFadeAlphaKeys);
            col.color = gradient;
        }

        private static void ShapeForKind(ParticleSystem system, VfxKind kind, bool trail)
        {
            var main = system.main;
            var vel = system.velocityOverLifetime;
            var noise = system.noise;
            switch (kind)
            {
                case VfxKind.Fire: // embers rising and flickering
                    main.gravityModifier = -0.35f;
                    noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low; noise.strength = .6f; noise.frequency = 2f;
                    break;
                case VfxKind.Water: // droplets falling
                    main.gravityModifier = 1.4f;
                    break;
                case VfxKind.Wind: // a swirl
                    vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                    vel.orbitalY = new ParticleSystem.MinMaxCurve(trail ? 6f : 9f);
                    vel.radial = new ParticleSystem.MinMaxCurve(.4f);
                    break;
                case VfxKind.Spark: // short, fast and jittery
                    noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low; noise.strength = 2.5f; noise.frequency = 6f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .22f);
                    break;
                case VfxKind.Sleep: // slow bubbles
                    main.gravityModifier = -0.12f;
                    noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low; noise.strength = .25f; noise.frequency = .8f;
                    break;
                default: // poison / shadow: heavy puffs
                    main.gravityModifier = -0.05f;
                    noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low; noise.strength = .35f; noise.frequency = 1.2f;
                    var size = system.sizeOverLifetime;
                    size.enabled = true;
                    size.size = new ParticleSystem.MinMaxCurve(1f, SpellPuffGrowCurve);
                    break;
            }
        }

        // A detached world-space trail finishes independently of its projectile.
        // Detached trails use a clock deadline as well as particle state. Particle culling pauses
        // simulation outside the camera, so IsAlive alone cannot retire an off-screen trail.
        private readonly List<(VfxKind Kind, ParticleSystem System, float Until)> _trailPool = new(24);
        private readonly Stack<SpriteRenderer> _idleOrbs = new(64);
        private readonly List<(VfxKind Kind, ParticleSystem System)> _idleTrails = new(24);
        private readonly Dictionary<Transform, ParticleSystem> _orbTrails = new(24);

        private SpriteRenderer RentOrb(Color color, Vector3 origin)
        {
            SpriteRenderer orb = null;
            while (_idleOrbs.Count > 0 && !orb) orb = _idleOrbs.Pop();
            if (!orb) orb = CreateSpellOrb(color);
            orb.transform.position = origin;
            orb.transform.localScale = Vector3.one;
            orb.flipX = false;
            orb.sortingOrder = 3;
            orb.color = color;
            orb.sprite = AssetMode.IsReimagined ? SoftOrbSprite() : _spellOrbSprite;
            orb.gameObject.SetActive(true);
            return orb;
        }

        private void ReturnOrb(SpriteRenderer orb)
        {
            if (_orbTrails.Remove(orb.transform, out var trail) && trail)
            {
                trail.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (trail.transform.parent != transform) trail.transform.SetParent(transform, true);
                float tail = trail.main.startLifetime.constantMax;
                for (int i = _trailPool.Count - 1; i >= 0; --i)
                {
                    if (_trailPool[i].System != trail) continue;
                    var entry = _trailPool[i];
                    _trailPool[i] = (entry.Kind, trail, Time.time + tail + .15f);
                    break;
                }
            }
            orb.gameObject.SetActive(false);
            int orbLimit = MobileProfile.Active ? 24 : 64;
            if (_idleOrbs.Count < orbLimit) _idleOrbs.Push(orb);
            else RemoveGenerated(orb.gameObject);
        }

        private void TickTrails(bool enabled)
        {
            float now = Time.time;
            for (int i = _trailPool.Count - 1; i >= 0; --i)
            {
                var entry = _trailPool[i];
                var trail = entry.System;
                if (!trail) { _trailPool.RemoveAt(i); continue; }
                var owner = trail.transform.parent;
                bool detached = owner == transform;
                if (enabled && (!detached || now < entry.Until)) continue;
                if (owner && !detached) _orbTrails.Remove(owner);
                _idleTrails.Add((entry.Kind, trail));
                _trailPool.RemoveAt(i);
                trail.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (trail.transform.parent != transform) trail.transform.SetParent(transform, false);
                trail.gameObject.SetActive(false);
            }
        }

        private void AttachSpellTrail(SpriteRenderer orb, int family, int element, Color color)
        {
            if (!AssetMode.IsReimagined || !orb) return;
            int trailLimit = MobileProfile.Active ? 12 : 24;
            if (_trailPool.Count >= trailLimit || !SpellParticleMaterial()) return;
            var kind = SpellVfxKind(family, element, color);
            var (a, b) = VfxColors(kind);
            float distFactor = 1f;
            if (_gameCamera)
            {
                float d2 = (_gameCamera.transform.position - orb.transform.position).sqrMagnitude;
                distFactor = d2 <= 64f ? 1f : d2 >= 400f ? .55f : Mathf.Lerp(1f, .55f, (Mathf.Sqrt(d2) - 8f) * (1f / 12f));
            }
            float density = (kind == VfxKind.Spark ? 40f : 26f) * (MobileProfile.Active ? .65f : 1f) * distFactor;
            for (int i = _idleTrails.Count - 1; i >= 0; i--)
            {
                var entry = _idleTrails[i];
                if (entry.Kind != kind) continue;
                _idleTrails.RemoveAt(i);
                var cached = entry.System;
                if (!cached) continue;
                _trailPool.Add((entry.Kind, cached, 0f));
                _orbTrails[orb.transform] = cached;
                if (cached.transform.parent != orb.transform) cached.transform.SetParent(orb.transform, false);
                cached.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                cached.transform.localScale = Vector3.one;
                var cachedEmission = cached.emission;
                cachedEmission.rateOverDistance = density;
                cached.gameObject.SetActive(true);
                cached.Play(false);
                return;
            }
            if (_trailPool.Count + _idleTrails.Count >= trailLimit)
            {
                var old = _idleTrails[0].System;
                _idleTrails.RemoveAt(0);
                if (old) RemoveGenerated(old.gameObject);
            }
            var system = NewSpellParticles("Spell trail", orb.transform, orb.transform.position, MobileProfile.Active ? 64 : 120);
            _generated.Add(system.gameObject);
            _trailPool.Add((kind, system, 0f));
            _orbTrails[orb.transform] = system;
            system.transform.localScale = Vector3.one;
            var main = system.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .35f);
            main.startSize = new ParticleSystem.MinMaxCurve(kind is VfxKind.Poison or VfxKind.Shadow ? .18f : .06f,
                kind is VfxKind.Poison or VfxKind.Shadow ? .32f : .14f);
            main.startColor = a;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = density;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .1f;
            ShapeForKind(system, kind, true);
            Fade(system, a, b);
            system.Play();
        }

        /// <summary>Impact: burst, light flash and camera shake. Mix magic uses the weapon style.</summary>
        private void SpellImpactVfx(Vector3 position, int family, int element, Color color, bool mix = false, bool sword = false, bool shake = true)
        {
            if (!AssetMode.IsReimagined || !SpellParticleMaterial()) return;
            var kind = mix ? (element == Element.Water ? VfxKind.Water : element == Element.Wind ? VfxKind.Wind : VfxKind.Fire)
                : SpellVfxKind(family, element, color);
            var (a, b) = VfxColors(kind);
            int burstKey = (int)kind + (mix ? (sword ? 16 : 8) : 0);
            if (!ReplayCombatBurst(burstKey, position, 2.2f))
            {
                float mobileScale = MobileProfile.Active ? 0.55f : 1f;
                short firstBurst = (short)Mathf.Max(12, Mathf.RoundToInt((mix ? 60 : 45) * mobileScale));
                short secondBurst = (short)Mathf.Max(8, Mathf.RoundToInt(20 * mobileScale));
                var system = NewSpellParticles("Spell impact", null, position, firstBurst + secondBurst);
                var main = system.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(.06f, .16f);
                main.startColor = a;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .15f;
                ShapeForKind(system, kind, false);
                if (mix && sword)
                {
                    // Sword mix: bright slashes thrown out in a flat arc.
                    var renderer = system.GetComponent<ParticleSystemRenderer>();
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = .12f;
                    renderer.lengthScale = 2.5f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.15f, .3f);
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.arc = 200f;
                    shape.rotation = new Vector3(90f, 0f, 0f);
                    main.gravityModifier = 0f;
                }
                else if (mix)
                {
                    // Wand mix: a spiral of sparks rising from the target.
                    var vel = system.velocityOverLifetime;
                    vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                    vel.orbitalY = new ParticleSystem.MinMaxCurve(10f);
                    vel.y = new ParticleSystem.MinMaxCurve(1.6f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, .8f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1f);
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = .45f;
                    shape.rotation = new Vector3(90f, 0f, 0f);
                }
                var emission = system.emission;
                emission.enabled = true;
                SetDoubleBurst(emission, firstBurst, .08f, secondBurst);
                Fade(system, a, b);
                PlayCombatBurst(burstKey, system, 2.2f);
            }
            if (shake) ShakeCamera(mix ? .09f : .06f, .22f);
        }

        private IEnumerator SpellLightFlash(Vector3 position, Color color, float intensity)
        {
            // Reuse idle flash lights instead of creating and destroying a GameObject per spell.
            Light light = null;
            while (_idleSpellLights.Count > 0 && !light) light = _idleSpellLights.Pop();
            if (!light)
            {
                var created = new GameObject("Spell light");
                created.transform.SetParent(transform, false);
                light = created.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 4.5f;
                light.shadows = LightShadows.None;
            }
            var go = light.gameObject;
            go.transform.position = position;
            light.color = color;
            light.intensity = intensity;
            go.SetActive(true);
            // Register with the light pools directly (a full FindObjectsByType rescan per spell walked every light);
            // a reused light may have dropped out of the list at the last periodic rescan while it was inactive.
            _poolLights.RemoveAll(static l => !l);
            if (!_poolLights.Contains(light)) _poolLights.Add(light);
            const float duration = .45f;
            for (float t = 0f; t < duration && go; t += Time.deltaTime)
            {
                light.intensity = intensity * (1f - t / duration);
                yield return null;
            }
            if (!go) yield break;
            go.SetActive(false);
            if (_idleSpellLights.Count < 8) _idleSpellLights.Push(light);
            else Destroy(go);
        }

        private readonly Stack<Light> _idleSpellLights = new();

        private void ShakeCamera(float strength, float seconds, bool allowClassic = false)
        {
            if (!allowClassic && !AssetMode.IsReimagined) return;
            _impactShakeStrength = Mathf.Max(strength, Time.time < _impactShakeUntil ? _impactShakeStrength : 0f);
            _impactShakeUntil = Time.time + seconds;
        }

        private Vector3 ImpactShake()
        {
            float scale = CameraShakeScale;
            if (scale <= 0f || !_gameCamera || Time.time >= _impactShakeUntil) return Vector3.zero;
            float left = (_impactShakeUntil - Time.time) * 4f;
            float amount = _impactShakeStrength * Mathf.Clamp01(left) * scale;
            return _gameCamera.transform.right * (Mathf.Sin(Time.time * 97f) * amount) +
                _gameCamera.transform.up * (Mathf.Sin(Time.time * 131f) * amount * .6f);
        }

        /// <summary>Melee/impact juice: white flash on the target, small directional sparks, a light shake on big hits.</summary>
        private void HitJuice(GameObject view, int damage, int targetMaxHp, bool flash, Vector3 attackDirection = default)
        {
            if (!AssetMode.IsReimagined || !view) return;
            if (flash) ActorSpriteDepth.Flash(view);
            bool heavy = targetMaxHp > 0 && damage * 4 >= targetMaxHp;
            if (heavy) TriggerMusicDuck(0.85f);
            if (!SpellParticleMaterial()) return;
            int burstKey = heavy ? 25 : 24;
            attackDirection.y = 0f;
            var rotation = attackDirection.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(attackDirection.normalized, Vector3.up)
                : Quaternion.identity;
            var position = view.transform.position + Vector3.up * .45f;
            if (!ReplayCombatBurst(burstKey, position, 1f, rotation))
            {
                var system = NewSpellParticles("Hit sparks", null, position, heavy ? 8 : 5);
                system.transform.rotation = rotation;
                var main = system.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .28f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, heavy ? 5f : 3.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(.04f, .08f);
                main.startColor = new Color(1f, .95f, .8f);
                var shape = system.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = heavy ? 35f : 28f;
                shape.radius = .08f;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .08f;
                var emission = system.emission;
                SetSingleBurst(emission, (short)(heavy ? 7 : 4)); // a few sparks (was 12/22)
                Fade(system, new Color(1f, .97f, .85f), new Color(1f, .6f, .2f));
                PlayCombatBurst(burstKey, system, 1f);
            }
            ShakeCamera(heavy ? .07f : .03f, heavy ? .2f : .1f);
        }
    }
}
