using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The six general effects (smoke, dust, magic, lightning, fire, water). The prefabs in Resources/FX have
    /// no particle texture, so every particle showed as a solid square; these replace them. Each effect is a
    /// one-shot built in code and pooled in place of its prefab (TowerGameController.FramePacing.cs).
    /// Effects are made for a spawn point about half a tile above the floor, like CellPosition.
    /// Not part of the original game.
    /// </summary>
    internal static class ParticleFxLibrary
    {
        private const float Floor = -0.5f;

        private static Material _puff, _flame, _dot, _glow, _spark, _ring;

        private static readonly List<ParticleSystemVertexStream> PuffStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.AgePercent,
        };

        /// <summary>Builds the effect that replaces the prefab with this name, or null to keep the prefab.</summary>
        public static GameObject Build(string prefabName)
        {
            if (!EnsureMaterials()) return null;
            return prefabName switch
            {
                "FX_Smoke" => Smoke(),
                "FX_Dust" => Dust(),
                "FX_Magic" => Magic(),
                "FX_Lightning" => Lightning(),
                "FX_Fire" => Fire(),
                "FX_Water" => Water(),
                _ => null
            };
        }

        // Stench uses Pause culling, so off-screen systems need an explicit expiry clock.
        private static readonly List<(ParticleSystem System, float Until)> StenchPool = new(4);
        private static bool _stenchClearPending;
        private static float _nextStenchExpiry;
        internal static void TickStench(bool enabled, float now)
        {
            if (!_stenchClearPending) return;
            if (!enabled) { ClearActive(); return; }
            if (now < _nextStenchExpiry) return;
            _nextStenchExpiry = float.PositiveInfinity;
            foreach (var entry in StenchPool)
            {
                var s = entry.System;
                if (!s || !s.gameObject.activeSelf) continue;
                if (now < entry.Until)
                {
                    _nextStenchExpiry = Mathf.Min(_nextStenchExpiry, entry.Until);
                    continue;
                }
                s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                s.gameObject.SetActive(false);
            }
            _stenchClearPending = !float.IsPositiveInfinity(_nextStenchExpiry);
        }

        internal static void ClearActive()
        {
            if (!_stenchClearPending) return;
            for (int i = StenchPool.Count - 1; i >= 0; i--)
            {
                var s = StenchPool[i].System;
                if (!s) { StenchPool.RemoveAt(i); continue; }
                if (s.IsAlive(true)) s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (s.gameObject.activeSelf) s.gameObject.SetActive(false);
            }
            _stenchClearPending = false;
        }

        internal static void Release()
        {
            for (int i = StenchPool.Count - 1; i >= 0; i--)
            {
                var s = StenchPool[i].System;
                if (!s) continue;
                s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                Object.Destroy(s.gameObject);
            }
            StenchPool.Clear();
            _stenchClearPending = false;
            ReleaseMaterial(ref _puff);
            ReleaseMaterial(ref _flame);
            ReleaseMaterial(ref _dot);
            ReleaseMaterial(ref _glow);
            ReleaseMaterial(ref _spark);
            ReleaseMaterial(ref _ring);
        }

        private static void ReleaseMaterial(ref Material m)
        {
            if (!m) return;
            Object.Destroy(m);
            m = null;
        }

        internal static void Stench(Vector3 center)
        {
            if (!TowerGameController.ParticlesEnabled || !EnsureMaterials()) return;
            int poolLimit = MobileProfile.Active ? 2 : 4;
            float now = Time.time;
            ParticleSystem smoke = null;
            for (int i = StenchPool.Count - 1; i >= 0; i--)
            {
                var entry = StenchPool[i];
                var candidate = entry.System;
                if (!candidate) { StenchPool.RemoveAt(i); continue; }
                if (!candidate.gameObject.activeSelf || now >= entry.Until)
                {
                    if (candidate.gameObject.activeSelf)
                    {
                        candidate.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        candidate.gameObject.SetActive(false);
                    }
                    smoke = candidate;
                    break;
                }
            }
            if (!smoke)
            {
                if (StenchPool.Count >= poolLimit) return;
                smoke = Layer(null, "Stench", _puff, 5, new Vector2(.46f, .78f), new Vector2(.08f, .32f),
                    new Vector2(.32f, .63f), Rgba(.35f, .85f, .08f, .9f), Rgba(.7f, 1f, .2f, .75f), (0f, 9), (.09f, 5))
                    .Sphere(.18f, 0f).Rise(1.55f, 0f).Spin(.7f).Size(Growing()).Alpha(SoftAlpha());
                StenchPool.Add((smoke, 0f));
            }
            smoke.transform.position = center + Vector3.up * Floor;
            if (!smoke.gameObject.activeSelf) smoke.gameObject.SetActive(true);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            smoke.Play(true);
            float until = now + .09f + .78f + .15f;
            _nextStenchExpiry = _stenchClearPending ? Mathf.Min(_nextStenchExpiry, until) : until;
            for (int i = StenchPool.Count - 1; i >= 0; i--)
            {
                if (StenchPool[i].System != smoke) continue;
                StenchPool[i] = (smoke, until);
                break;
            }
            _stenchClearPending = true;
        }

        private static GameObject Smoke()
        {
            var root = Layer(null, "FX_Smoke", _puff, 5, new Vector2(.75f, 1.25f), new Vector2(.35f, 1.05f),
                    new Vector2(.45f, .8f), Rgba(.80f, .78f, .76f, .9f), Rgba(.46f, .44f, .47f, .8f), (0f, 12), (.12f, 6))
                .Sphere(.16f, 0f).Gravity(-.05f).Damp(.1f).Spin(.7f).Size(Growing()).Alpha(SoftAlpha());
            Layer(root.transform, "Wisps", _puff, 6, new Vector2(1f, 1.5f), new Vector2(.05f, .2f),
                    new Vector2(.35f, .6f), Rgba(.88f, .87f, .9f, .6f), Rgba(.66f, .65f, .7f, .5f), (.1f, 6))
                .Sphere(.25f, 0f).Rise(.42f, 0f).Spin(.9f).Size(Growing()).Alpha(SoftAlpha());
            return root.gameObject;
        }

        private static GameObject Dust()
        {
            var root = Layer(null, "FX_Dust", _puff, 5, new Vector2(.5f, .85f), new Vector2(.7f, 1.6f),
                    new Vector2(.24f, .44f), Rgba(.93f, .84f, .66f, 1f), Rgba(.72f, .61f, .46f, .92f), (0f, 13))
                .Disc(.12f, -.42f).Gravity(-.03f).Damp(.13f).Spin(1f).Size(Growing()).Alpha(SoftAlpha());
            Layer(root.transform, "Grit", _dot, 6, new Vector2(.28f, .5f), new Vector2(1.1f, 2.2f),
                    new Vector2(.045f, .085f), Rgba(.55f, .44f, .30f, 1f), Rgba(.78f, .67f, .48f, 1f), (0f, 9))
                .Dome(.12f, -.45f).Gravity(.7f).Size(Shrinking());
            return root.gameObject;
        }

        private static GameObject Magic()
        {
            var violet = Rgba(.62f, .40f, 1f, .7f);
            var root = Layer(null, "FX_Magic", _glow, 5, new Vector2(.4f, .4f), Vector2.zero,
                    new Vector2(1.7f, 1.7f), violet, violet, (0f, 1))
                .Size(Popping());
            Layer(root.transform, "Floor rings", _ring, 0, new Vector2(.55f, .55f), Vector2.zero,
                    new Vector2(1.5f, 1.7f), Rgba(.64f, .40f, 1f, .95f), Rgba(.30f, .80f, 1f, .95f), (0f, 1), (.16f, 1))
                .At(Floor).Size(Spreading()).Flat();
            Layer(root.transform, "Sparkles", _spark, 7, new Vector2(.55f, 1f), new Vector2(.05f, .35f),
                    new Vector2(.14f, .30f), Color.white, Rgba(.82f, .72f, 1f, 1f), (0f, 16), (.15f, 10))
                .Disc(.42f, -.3f).Rise(1.05f, 4.2f).Size(Twinkling())
                .Tint((0f, Rgb(1f, .92f, .72f)), (.35f, Rgb(.72f, .40f, 1f)), (1f, Rgb(.28f, .78f, 1f)));
            Layer(root.transform, "Motes", _glow, 8, new Vector2(.6f, 1.2f), new Vector2(.2f, .8f),
                    new Vector2(.05f, .11f), Rgba(.62f, .38f, 1f, 1f), Rgba(.32f, .82f, 1f, 1f), (0f, 22))
                .Sphere(.35f, 0f).Gravity(-.08f).Damp(.08f).Jitter(.22f);
            return root.gameObject;
        }

        private static GameObject Lightning()
        {
            var flash = Rgba(.70f, .90f, 1f, .9f);
            var root = Layer(null, "FX_Lightning", _glow, 5, new Vector2(.2f, .2f), Vector2.zero,
                    new Vector2(1.6f, 1.6f), flash, flash, (0f, 1))
                .Size(Popping());
            Layer(root.transform, "Arcs", _glow, 6, new Vector2(.12f, .32f), new Vector2(3f, 6.5f),
                    new Vector2(.07f, .12f), Color.white, Rgba(.7f, .9f, 1f, 1f), (0f, 22), (.08f, 8))
                .Sphere(.1f, 0f).Damp(.12f).Stretch(.07f, 1.6f)
                .Tint((0f, Color.white), (1f, Rgb(.4f, .7f, 1f)));
            Layer(root.transform, "Crackles", _spark, 7, new Vector2(.15f, .35f), Vector2.zero,
                    new Vector2(.2f, .42f), Rgba(.85f, .97f, 1f, 1f), Rgba(.6f, .85f, 1f, 1f), (.03f, 7), (.14f, 5))
                .Sphere(.5f, 0f).Size(Twinkling());
            var ring = Rgba(.6f, .85f, 1f, .8f);
            Layer(root.transform, "Floor ring", _ring, 0, new Vector2(.32f, .32f), Vector2.zero,
                    new Vector2(1.3f, 1.3f), ring, ring, (0f, 1))
                .At(Floor).Size(Spreading()).Flat();
            return root.gameObject;
        }

        private static GameObject Fire()
        {
            var root = Layer(null, "FX_Fire", _flame, 5, new Vector2(.35f, .65f), new Vector2(.2f, .8f),
                    new Vector2(.35f, .65f), Rgba(1f, 1f, 1f, .62f), Rgba(1f, .88f, .76f, .55f),
                    (0f, 8), (.1f, 6), (.22f, 4))
                .Sphere(.2f, -.1f).Gravity(-.16f).Damp(.08f).Spin(1.2f).Size(Shrinking()).Alpha(SoftAlpha())
                .Tint((0f, Rgb(1f, .72f, .24f)), (.35f, Rgb(1f, .36f, .04f)), (1f, Rgb(.55f, .06f, .02f)));
            Layer(root.transform, "Smoke", _puff, 6, new Vector2(.7f, 1.1f), new Vector2(.1f, .35f),
                    new Vector2(.35f, .6f), Rgba(.30f, .25f, .23f, .6f), Rgba(.18f, .16f, .16f, .5f),
                    (.18f, 5), (.3f, 4))
                .Sphere(.2f, .15f).Rise(.6f, 0f).Spin(.7f).Size(Growing()).Alpha(SoftAlpha());
            Layer(root.transform, "Embers", _glow, 7, new Vector2(.5f, 1f), new Vector2(.5f, 1.7f),
                    new Vector2(.05f, .09f), Rgba(1f, .85f, .4f, 1f), Rgba(1f, .45f, .1f, 1f), (0f, 16), (.15f, 8))
                .Sphere(.2f, 0f).Gravity(-.1f).Damp(.05f).Jitter(.35f);
            var light = Rgba(1f, .55f, .15f, .75f);
            Layer(root.transform, "Glow", _glow, 8, new Vector2(.35f, .35f), Vector2.zero,
                    new Vector2(1.6f, 1.6f), light, light, (0f, 1))
                .Size(Popping());
            return root.gameObject;
        }

        private static GameObject Water()
        {
            var root = Layer(null, "FX_Water", _dot, 5, new Vector2(.3f, .52f), new Vector2(1.6f, 3.2f),
                    new Vector2(.07f, .13f), Rgba(.85f, .96f, 1f, .95f), Rgba(.35f, .66f, 1f, .9f), (0f, 26), (.07f, 10))
                .Dome(.15f, -.15f).Gravity(.9f).Stretch(.06f, 1.4f);
            Layer(root.transform, "Spray", _puff, 6, new Vector2(.45f, .8f), new Vector2(.3f, .9f),
                    new Vector2(.35f, .65f), Rgba(.78f, .92f, 1f, .65f), Rgba(.45f, .72f, 1f, .55f), (0f, 8))
                .Sphere(.2f, 0f).Gravity(.05f).Damp(.1f).Spin(.8f).Size(Growing()).Alpha(SoftAlpha());
            Layer(root.transform, "Ripples", _ring, 0, new Vector2(.5f, .5f), Vector2.zero,
                    new Vector2(1.2f, 1.5f), Rgba(.55f, .82f, 1f, .85f), Rgba(.8f, .95f, 1f, .85f), (0f, 1), (.18f, 1))
                .At(Floor).Size(Spreading()).Flat();
            return root.gameObject;
        }

        // ------------------------------------------------------------------ materials
        private static bool EnsureMaterials()
        {
            if (_puff && _flame && _dot && _glow && _spark && _ring) return true;
            var puff = Resources.Load<Shader>("Shaders/ParticlePuff");
            var light = Resources.Load<Shader>("Shaders/DustMote");
            if (!puff || !puff.isSupported || !light || !light.isSupported) return false;
            _puff = NewMaterial(puff, "FX puff");
            _flame = NewMaterial(puff, "FX flame");
            _flame.SetFloat("_DstBlend", (float)BlendMode.One);
            _flame.SetFloat("_Shade", .8f);
            _flame.SetFloat("_Hot", .3f);
            _dot = NewMaterial(puff, "FX dot");
            _dot.SetFloat("_Dot", 1f);
            _dot.SetFloat("_Boost", 1.05f);
            _glow = NewMaterial(light, "FX glow");
            _glow.SetFloat("_Boost", 1.35f);
            _spark = NewMaterial(light, "FX sparkle");
            _spark.SetFloat("_Core", 1f);
            _spark.SetFloat("_Boost", 1.3f);
            _ring = NewMaterial(light, "FX ring");
            _ring.SetFloat("_Ring", 1f);
            _ring.SetFloat("_Boost", 1.1f);
            return true;
        }

        private static Material NewMaterial(Shader shader, string name) =>
            new(shader) { name = name, hideFlags = HideFlags.DontSave };

        // ------------------------------------------------------------------ building blocks
        private static ParticleSystem Layer(Transform parent, string name, Material material, int order,
            Vector2 lifetime, Vector2 speed, Vector2 size, Color first, Color second, params (float Time, int Count)[] bursts)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var list = new ParticleSystem.Burst[bursts.Length];
            float burstScale = MobileProfile.Active ? 0.6f : 1f;
            int total = 0;
            float last = 0f;
            for (int i = 0; i < bursts.Length; i++)
            {
                int count = bursts[i].Count <= 1 ? bursts[i].Count : Mathf.Max(1, Mathf.RoundToInt(bursts[i].Count * burstScale));
                list[i] = new ParticleSystem.Burst(bursts[i].Time, (short)count);
                total += count;
                last = Mathf.Max(last, bursts[i].Time);
            }

            var main = system.main;
            main.duration = last + .1f;
            main.loop = false;
            main.playOnAwake = false;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.maxParticles = total;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(first, second);

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(list);
            var shape = system.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material == _puff || material == _flame || material == _dot) renderer.SetActiveVertexStreams(PuffStreams);

            return system.Alpha(FadingAlpha());
        }

        private static ParticleSystem Shaped(this ParticleSystem system, ParticleSystemShapeType type, float radius,
            float height, Vector3 rotation)
        {
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = type;
            shape.radius = radius;
            shape.rotation = rotation;
            shape.position = new Vector3(0f, height, 0f);
            return system;
        }

        private static ParticleSystem Sphere(this ParticleSystem system, float radius, float height) =>
            system.Shaped(ParticleSystemShapeType.Sphere, radius, height, Vector3.zero);

        /// <summary>A flat circle on the floor plane, throwing particles outwards.</summary>
        private static ParticleSystem Disc(this ParticleSystem system, float radius, float height) =>
            system.Shaped(ParticleSystemShapeType.Circle, radius, height, new Vector3(90f, 0f, 0f));

        /// <summary>A half sphere opening upwards.</summary>
        private static ParticleSystem Dome(this ParticleSystem system, float radius, float height) =>
            system.Shaped(ParticleSystemShapeType.Hemisphere, radius, height, new Vector3(-90f, 0f, 0f));

        private static ParticleSystem At(this ParticleSystem system, float height) => system.Sphere(.001f, height);

        private static ParticleSystem Gravity(this ParticleSystem system, float modifier)
        {
            var main = system.main;
            main.gravityModifier = modifier;
            return system;
        }

        private static ParticleSystem Damp(this ParticleSystem system, float amount)
        {
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0f;
            limit.dampen = amount;
            return system;
        }

        private static ParticleSystem Spin(this ParticleSystem system, float radiansPerSecond)
        {
            var main = system.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-radiansPerSecond, radiansPerSecond);
            return system;
        }

        private static ParticleSystem Rise(this ParticleSystem system, float up, float orbit)
        {
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // All three axes of each group must use the same curve mode.
            velocity.x = 0f;
            velocity.y = up;
            velocity.z = 0f;
            velocity.orbitalX = 0f;
            velocity.orbitalY = orbit;
            velocity.orbitalZ = 0f;
            return system;
        }

        private static ParticleSystem Jitter(this ParticleSystem system, float strength)
        {
            var noise = system.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = strength;
            noise.frequency = 1.5f;
            return system;
        }

        private static ParticleSystem Stretch(this ParticleSystem system, float velocityScale, float lengthScale)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
            return system;
        }

        private static ParticleSystem Flat(this ParticleSystem system)
        {
            system.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            return system;
        }

        private static ParticleSystem Size(this ParticleSystem system, AnimationCurve curve)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
            return system;
        }

        /// <summary>Colour over the particle's life (multiplies the start colour); keeps the opacity curve.</summary>
        private static ParticleSystem Tint(this ParticleSystem system, params (float Time, Color Color)[] stops)
        {
            var module = system.colorOverLifetime;
            var colors = new GradientColorKey[stops.Length];
            for (int i = 0; i < stops.Length; i++) colors[i] = new GradientColorKey(stops[i].Color, stops[i].Time);
            var gradient = new Gradient();
            gradient.SetKeys(colors, module.color.gradient.alphaKeys);
            module.color = gradient;
            return system;
        }

        /// <summary>Opacity over the particle's life. Call before Tint.</summary>
        private static ParticleSystem Alpha(this ParticleSystem system, GradientAlphaKey[] alpha)
        {
            var module = system.colorOverLifetime;
            module.enabled = true;
            if (ReferenceEquals(alpha, FadingAlphaKeys)) { module.color = FadingWhiteGradient; return system; }
            if (ReferenceEquals(alpha, SoftAlphaKeys)) { module.color = SoftWhiteGradient; return system; }
            var gradient = new Gradient();
            gradient.SetKeys(WhiteColorKeys, alpha);
            module.color = gradient;
            return system;
        }

        private static readonly GradientColorKey[] WhiteColorKeys =
            { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };

        private static readonly GradientAlphaKey[] FadingAlphaKeys =
            { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.75f, .55f), new GradientAlphaKey(0f, 1f) };

        private static readonly GradientAlphaKey[] SoftAlphaKeys =
        {
            new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(.8f, .5f),
            new GradientAlphaKey(0f, 1f)
        };

        private static readonly Gradient FadingWhiteGradient = MakeWhiteGradient(FadingAlphaKeys);
        private static readonly Gradient SoftWhiteGradient = MakeWhiteGradient(SoftAlphaKeys);

        private static Gradient MakeWhiteGradient(GradientAlphaKey[] alpha)
        {
            var g = new Gradient();
            g.SetKeys(WhiteColorKeys, alpha);
            return g;
        }

        private static readonly AnimationCurve GrowingCurve = new(new Keyframe(0f, .4f, 0f, 2.2f),
            new Keyframe(.35f, .9f, .8f, .8f), new Keyframe(1f, 1.25f, .2f, 0f));

        private static readonly AnimationCurve ShrinkingCurve = new(new Keyframe(0f, .7f, 0f, 2f),
            new Keyframe(.25f, 1f, 0f, 0f), new Keyframe(1f, .15f, -1.2f, 0f));

        private static readonly AnimationCurve PoppingCurve = new(new Keyframe(0f, .3f, 0f, 5f),
            new Keyframe(.3f, 1f, .5f, .5f), new Keyframe(1f, 1.15f, 0f, 0f));

        private static readonly AnimationCurve SpreadingCurve = new(new Keyframe(0f, .15f, 0f, 3f),
            new Keyframe(.45f, .78f, .8f, .8f), new Keyframe(1f, 1f, .1f, 0f));

        private static readonly AnimationCurve TwinklingCurve = new(new Keyframe(0f, 0f), new Keyframe(.15f, 1f),
            new Keyframe(.45f, .5f), new Keyframe(.65f, .95f), new Keyframe(1f, 0f));

        private static GradientAlphaKey[] FadingAlpha() => FadingAlphaKeys;
        private static GradientAlphaKey[] SoftAlpha() => SoftAlphaKeys;
        private static AnimationCurve Growing() => GrowingCurve;
        private static AnimationCurve Shrinking() => ShrinkingCurve;
        private static AnimationCurve Popping() => PoppingCurve;
        private static AnimationCurve Spreading() => SpreadingCurve;
        private static AnimationCurve Twinkling() => TwinklingCurve;

        private static Color Rgb(float r, float g, float b) => new(r, g, b, 1f);
        private static Color Rgba(float r, float g, float b, float a) => new(r, g, b, a);
    }
}
