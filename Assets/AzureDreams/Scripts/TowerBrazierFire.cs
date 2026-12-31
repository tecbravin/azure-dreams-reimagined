using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>Procedural redesigned brazier flame, sparks, and cached light flicker.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerBrazierFire : MonoBehaviour
    {
        private const int SparkParticleLimit = 12;
        private ParticleSystem _sparks;
        private ParticleSystemRenderer _sparkRenderer;
        private Light _light;
        // One material and one flame mesh for every brazier: they never differed, and the renderer can batch them.
        private static Material _particleMaterial;
        private static Mesh _flameMesh;

        internal static void ReleaseSharedResources()
        {
            if (_particleMaterial) { Destroy(_particleMaterial); _particleMaterial = null; }
            if (_flameMesh) { Destroy(_flameMesh); _flameMesh = null; }
        }
        private static readonly Gradient SparkGradient = CreateSparkGradient();
        private static readonly AnimationCurve SparkSizeCurve = new(new Keyframe(0f, .72f), new Keyframe(.28f, 1f), new Keyframe(1f, .12f));

        private static Gradient CreateSparkGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, .35f, .045f, 1f), 0f),
                    new GradientColorKey(new Color(1f, .82f, .28f, .78f), .52f),
                    new GradientColorKey(new Color(.55f, .10f, .015f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(.78f, .72f),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }
        private Renderer _sideSheet;
        private float _nextDistanceCheck;
        private bool _distant;
        private float _lightBaseIntensity;
        private float _flickerPhase;
        private bool _initialized;
        internal static readonly System.Collections.Generic.List<TowerBrazierFire> Lit = new(); // for their crackle (AmbientSound.cs)

        internal static int LightRevision { get; private set; }
        private void OnEnable()
        {
            Lit.Add(this);
            if (_light) ++LightRevision;
        }
        private void OnDisable() => Lit.Remove(this);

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

            if (!_particleMaterial)
                _particleMaterial = new Material(shader) { name = "Tower brazier particles (runtime)", hideFlags = HideFlags.DontSave };
            int seed = MakeSeed(transform.position);
            _flickerPhase = (seed & 0xFFFF) * (Mathf.PI * 2f / 65536f);
            // Use crossed, animated flame sheets for a defined 3D silhouette. Embers stay particles.
            bool lowEnd = PostProcessingController.LowEndPlatform;
            CreateFlameSheets();
            _sparks = CreateParticleSystem("Brazier sparks", seed ^ 0x5F3759DF, lowEnd ? SparkParticleLimit / 2 : SparkParticleLimit, lowEnd ? 1.6f : 3.2f,
                new Vector2(.36f, .81f), new Vector2(1.25f, 1.85f), new Vector2(.025f, .052f),
                new Color(1f, .35f, .045f, 1f), new Color(1f, .82f, .28f, .78f), sparks: true);
            _sparkRenderer = _sparks.GetComponent<ParticleSystemRenderer>();

            var lightObject = new GameObject("Brazier flame light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, .31f, 0f);
            _light = lightObject.AddComponent<Light>();
            ++LightRevision;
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

        private void CreateFlameSheets()
        {
            var root = new GameObject("Brazier flame volume");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, .13f, 0f);

            if (!_flameMesh) _flameMesh = CreateFlameMesh();
            CreateFlameSheet(root.transform, "Brazier flame front", 0f);
            _sideSheet = CreateFlameSheet(root.transform, "Brazier flame side", 90f);
        }

        private static Renderer CreateFlameSheet(Transform parent, string objectName, float rotationY)
        {
            var sheet = new GameObject(objectName);
            sheet.transform.SetParent(parent, false);
            sheet.transform.localRotation = Quaternion.Euler(0f, rotationY, 0f);
            var filter = sheet.AddComponent<MeshFilter>();
            filter.sharedMesh = _flameMesh;
            var renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        private static Mesh CreateFlameMesh()
        {
            int segments = MobileProfile.Active ? 5 : 8;
            const float halfWidth = .25f;
            const float height = .76f;
            var vertices = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var triangles = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                int left = i * 2;
                vertices[left] = new Vector3(-halfWidth, height * t, 0f);
                vertices[left + 1] = new Vector3(halfWidth, height * t, 0f);
                uvs[left] = new Vector2(0f, t);
                uvs[left + 1] = new Vector2(1f, t);
                Color flameColor = Color.Lerp(new Color(1f, .24f, .025f, .72f), new Color(1f, .68f, .13f, .55f), t);
                colors[left] = flameColor;
                colors[left + 1] = flameColor;
                if (i == segments) continue;

                int triangle = i * 6;
                triangles[triangle] = left;
                triangles[triangle + 1] = left + 2;
                triangles[triangle + 2] = left + 1;
                triangles[triangle + 3] = left + 1;
                triangles[triangle + 4] = left + 2;
                triangles[triangle + 5] = left + 3;
            }

            var mesh = new Mesh { name = "Procedural crossed brazier flame", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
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
            main.prewarm = false;
            // Sparks live under a second: replaying the time out of view costs up to milliseconds and shows nothing new.
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(startColor, endColor);

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.angle = sparks ? 10f : 5f;
            shape.radius = sparks ? .19f : .10f;
            shape.radiusThickness = .45f;

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(sparks ? .20f : .10f, sparks ? .55f : .30f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = system.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = sparks ? .27f : .10f;
            noise.frequency = sparks ? .7f : 1.4f;
            noise.scrollSpeed = .2f;

            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(SparkGradient);

            var sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, SparkSizeCurve);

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
            if (Time.unscaledTime >= _nextDistanceCheck)
            {
                _nextDistanceCheck = Time.unscaledTime + .2f;
                var camera = AzureDreamsReimagined.Rendering.ActorVisualBudget.Camera;
                if (camera)
                {
                    float nearSq = MobileProfile.Active ? 169f : 361f;
                    float farSq = MobileProfile.Active ? 196f : 400f;
                    ShowDistant((camera.transform.position - transform.position).sqrMagnitude >
                        (_distant ? nearSq : farSq));
                }
            }
            if (_distant) return;
            float time = Time.time;
            float flicker = .88f + .065f * Mathf.Sin(time * 9.7f + _flickerPhase)
                + .04f * Mathf.Sin(time * 15.3f + _flickerPhase * 1.73f)
                + .015f * Mathf.Sin(time * 26.1f + _flickerPhase * .37f);
            float s = Mathf.Max(0f, Mathf.Sin(time * 3.4f + _flickerPhase));
            float s2 = s * s;
            float flare = s2 * s2 * s2;
            flicker += flare * .12f;
            _light.color = new Color(1f, .39f + .13f * flare, .09f + .045f * flare);
            _light.intensity = _lightBaseIntensity * flicker;
            if (_halo) _halo.SetFlicker(flicker);
        }
        private AzureDreamsReimagined.Rendering.GlowHalo _halo;

        // Phones: a distant brazier keeps its flame, light and glow, without the second sheet and the embers.
        internal void ShowDistant(bool distant)
        {
            if (distant == _distant) return;
            _distant = distant;
            if (_sideSheet) _sideSheet.enabled = !distant;
            if (!_sparks) return;
            _sparkRenderer.enabled = !distant;
            if (distant) _sparks.Pause(); else _sparks.Play();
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
