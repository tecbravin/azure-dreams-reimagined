using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>Procedural redesigned brazier flame, sparks, and cached light flicker.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerBrazierFire : MonoBehaviour
    {
        private const int FlameParticleLimit = 40;
        private const int SparkParticleLimit = 12;
        private ParticleSystem _flames;
        private ParticleSystem _sparks;
        private Light _light;
        private Material _particleMaterial;
        private float _lightBaseIntensity;
        private float _flickerPhase;
        private bool _initialized;

        public void Initialize(bool redesigned)
        {
            if (_initialized) return;
            _initialized = true;
            if (!redesigned)
            {
                enabled = false;
                return;
            }

            var shader = Resources.Load<Shader>("Shaders/TowerBrazierParticle");
            if (!shader) shader = Shader.Find("AzureDreams/TowerBrazierParticle");
            if (!shader)
            {
                Debug.LogWarning("Tower brazier particle shader could not be found.", this);
                enabled = false;
                return;
            }

            _particleMaterial = new Material(shader) { name = "Tower brazier particles (runtime)" };
            int seed = MakeSeed(transform.position);
            _flickerPhase = (seed & 0xFFFF) * (Mathf.PI * 2f / 65536f);
            // Web and mobile: half the particles (the flame stays readable at this size).
            bool lowEnd = PostProcessingController.LowEndPlatform;
            _flames = CreateParticleSystem("Brazier flames", seed, lowEnd ? FlameParticleLimit * 3 / 5 : FlameParticleLimit, lowEnd ? 16f : 24f,
                new Vector2(.48f, .84f), new Vector2(.55f, .95f), new Vector2(.28f, .44f),
                new Color(1f, .37f, .045f, .50f), new Color(1f, .72f, .16f, .40f));
            _sparks = CreateParticleSystem("Brazier sparks", seed ^ 0x5F3759DF, lowEnd ? SparkParticleLimit * 2 / 3 : SparkParticleLimit, lowEnd ? 1.5f : 2.2f,
                new Vector2(.24f, .58f), new Vector2(1.25f, 1.85f), new Vector2(.025f, .052f),
                new Color(1f, .35f, .045f, 1f), new Color(1f, .82f, .28f, .78f), sparks: true);

            var lightObject = new GameObject("Brazier flame light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, .31f, 0f);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, .43f, .12f);
            _light.range = 3.2f;
            _lightBaseIntensity = 1.35f;
            _light.intensity = _lightBaseIntensity;
            _light.shadows = LightShadows.None;
            // Soft glow around the flame (Reimagined; follows the light's flicker).
            _halo = AzureDreamsReimagined.Rendering.GlowHalo.Attach(transform, new Color(1f, .5f, .16f, .55f), 1.5f, .04f,
                Vector3.up * .35f);

        }

        private ParticleSystem CreateParticleSystem(string objectName, int seed, int maxParticles, float rate,
            Vector2 lifetime, Vector2 speed, Vector2 size, Color startColor, Color endColor, bool sparks = false)
        {
            var particleObject = new GameObject(objectName);
            particleObject.transform.SetParent(transform, false);
            particleObject.transform.localPosition = new Vector3(0f, sparks ? .17f : .10f, 0f);
            var system = particleObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = unchecked((uint)seed);

            var main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            if (sparks)
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            else
            {
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(.28f, .44f);
                main.startSizeY = new ParticleSystem.MinMaxCurve(.75f, 1.1f);
                main.startSizeZ = new ParticleSystem.MinMaxCurve(.28f, .44f);
            }
            main.startColor = new ParticleSystem.MinMaxGradient(startColor, endColor);

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.angle = sparks ? 10f : 5f;
            shape.radius = sparks ? .07f : .10f;
            shape.radiusThickness = .45f;

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(sparks ? .20f : .10f, sparks ? .55f : .30f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            if (!sparks)
            {
                var noise = system.noise;
                noise.enabled = true;
                noise.strength = .16f;
                noise.frequency = .7f;
                noise.scrollSpeed = .2f;
            }

            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(startColor, 0f),
                    new GradientColorKey(endColor, .52f),
                    new GradientColorKey(new Color(.55f, .10f, .015f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(startColor.a, 0f),
                    new GradientAlphaKey(endColor.a, .72f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            var sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, .72f), new Keyframe(.28f, 1f), new Keyframe(1f, .12f)));

            var renderer = particleObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sharedMaterial = _particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            system.Play();
            return system;
        }

        private void Update()
        {
            if (!_light) return;
            float time = Time.time;
            float flicker = .88f + .065f * Mathf.Sin(time * 9.7f + _flickerPhase)
                + .04f * Mathf.Sin(time * 15.3f + _flickerPhase * 1.73f)
                + .015f * Mathf.Sin(time * 26.1f + _flickerPhase * .37f);
            _light.intensity = _lightBaseIntensity * flicker;
            if (_halo) _halo.SetFlicker(flicker);
        }
        private AzureDreamsReimagined.Rendering.GlowHalo _halo;

        private void OnDestroy()
        {
            if (_particleMaterial)
            {
                if (Application.isPlaying) Destroy(_particleMaterial);
                else DestroyImmediate(_particleMaterial);
                _particleMaterial = null;
            }
        }

        private static int MakeSeed(Vector3 position)
        {
            unchecked
            {
                int x = Mathf.RoundToInt(position.x * 37f);
                int y = Mathf.RoundToInt(position.y * 53f);
                int z = Mathf.RoundToInt(position.z * 71f);
                int seed = (x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ 0x2A61B;
                return seed == 0 ? 1 : seed;
            }
        }
    }
}
