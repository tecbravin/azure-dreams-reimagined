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

        private bool ReplayCombatBurst(int key, Vector3 position, float duration, Quaternion? rotation = null)
        {
            for (int i = 0; i < _combatBursts.Count; i++)
            {
                var entry = _combatBursts[i];
                if (entry.Key != key || entry.Until > 0 || !entry.System) continue;
                var system = entry.System;
                system.transform.position = position;
                if (rotation.HasValue) system.transform.rotation = rotation.Value;
                system.gameObject.SetActive(true);
                system.Play();
                // Keep the least recently played systems at the front.
                _combatBursts.RemoveAt(i);
                _combatBursts.Add((key, system, Time.time + duration));
                return true;
            }
            return false;
        }

        private void PlayCombatBurst(int key, ParticleSystem system, float duration)
        {
            system.Play();
            if (_combatBursts.Count == CombatBurstLimit)
            {
                for (int i = 0; i < _combatBursts.Count; i++)
                {
                    var entry = _combatBursts[i];
                    if (entry.System && entry.Until > 0) continue;
                    _combatBursts.RemoveAt(i);
                    if (entry.System)
                    {
                        if (Application.isPlaying) Destroy(entry.System.gameObject);
                        else DestroyImmediate(entry.System.gameObject);
                    }
                    break;
                }
            }
            if (_combatBursts.Count < CombatBurstLimit)
                _combatBursts.Add((key, system, Time.time + duration));
            else Destroy(system.gameObject, duration);
        }

        private void TickCombatBursts(float now)
        {
            for (int i = _combatBursts.Count - 1; i >= 0; i--)
            {
                var entry = _combatBursts[i];
                if (entry.Until <= 0 || now < entry.Until) continue;
                if (!entry.System) { _combatBursts.RemoveAt(i); continue; }
                entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                entry.System.gameObject.SetActive(false);
                _combatBursts[i] = (entry.Key, entry.System, 0f);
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
            gradient.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(.95f, 0f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0f, 1f) });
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
                    noise.enabled = true; noise.strength = .6f; noise.frequency = 2f;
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
                    noise.enabled = true; noise.strength = 2.5f; noise.frequency = 6f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .22f);
                    break;
                case VfxKind.Sleep: // slow bubbles
                    main.gravityModifier = -0.12f;
                    noise.enabled = true; noise.strength = .25f; noise.frequency = .8f;
                    break;
                default: // poison / shadow: heavy puffs
                    main.gravityModifier = -0.05f;
                    noise.enabled = true; noise.strength = .35f; noise.frequency = 1.2f;
                    var size = system.sizeOverLifetime;
                    size.enabled = true;
                    size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1.8f));
                    break;
            }
        }

        /// <summary>Trail of particles following a spell orb.</summary>
        private void AttachSpellTrail(SpriteRenderer orb, int family, int element, Color color)
        {
            if (!AssetMode.IsReimagined || !orb || !SpellParticleMaterial()) return;
            var kind = SpellVfxKind(family, element, color);
            var (a, b) = VfxColors(kind);
            var system = NewSpellParticles("Spell trail", orb.transform, orb.transform.position, 120);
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
            emission.rateOverDistance = kind == VfxKind.Spark ? 40f : 26f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .1f;
            ShapeForKind(system, kind, true);
            Fade(system, a, b);
            system.Play();
        }

        /// <summary>Impact: burst, light flash and camera shake. Mix magic uses the weapon style.</summary>
        private void SpellImpactVfx(Vector3 position, int family, int element, Color color, bool mix = false, bool sword = false)
        {
            if (!AssetMode.IsReimagined || !SpellParticleMaterial()) return;
            var kind = mix ? (element == Element.Water ? VfxKind.Water : element == Element.Wind ? VfxKind.Wind : VfxKind.Fire)
                : SpellVfxKind(family, element, color);
            var (a, b) = VfxColors(kind);
            int burstKey = (int)kind + (mix ? (sword ? 16 : 8) : 0);
            if (!ReplayCombatBurst(burstKey, position, 2.2f))
            {
                var system = NewSpellParticles("Spell impact", null, position, 160);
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
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(mix ? 60 : 45)), new ParticleSystem.Burst(.08f, (short)20) });
                Fade(system, a, b);
                PlayCombatBurst(burstKey, system, 2.2f);
            }
            ShakeCamera(mix ? .09f : .06f, .22f);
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
            _idleSpellLights.Push(light);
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
                var system = NewSpellParticles("Hit sparks", null, position, 30);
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
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(heavy ? 7 : 4)) }); // a few sparks (was 12/22)
                Fade(system, new Color(1f, .97f, .85f), new Color(1f, .6f, .2f));
                PlayCombatBurst(burstKey, system, 1f);
            }
            ShakeCamera(heavy ? .07f : .03f, heavy ? .2f : .1f);
        }
    }
}
