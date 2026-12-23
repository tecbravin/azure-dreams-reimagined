using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Wind in the open town (Redesigned, with "Particles" on; not in the original): leaves tumbling past Koh and, in the
    /// gusts, faint streaks of air. Same slow gusts that already sway the trees (TownNaturalSurface.shader) and the breeze
    /// sound (AmbientSound.cs).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly Vector3 TownWindDirection = new Vector3(1f, 0f, 0.35f).normalized;

        private ParticleSystem _windLeaves, _windStreaks;
        private Material _leafMaterial, _streakMaterial;
        private bool _townWindFailed;

        /// <summary>0..1 at that place, now; the same wave as the trees' Sway().</summary>
        internal static float TownGust(Vector3 at) => 0.5f + 0.5f * Mathf.Sin(TownGustPhase(at));
        private static float TownGustPhase(Vector3 at) => Time.timeSinceLevelLoad * 0.35f + at.x * 0.05f + at.z * 0.04f;

        private void UpdateTownWind()
        {
            bool wanted = ParticlesEnabled && AssetMode.IsReimagined && _area == Area.Town && !_interior && _player &&
                _titlePage == TitlePage.Closed && _prologue == Prologue.Off;
            if (!wanted || !_windLeaves && !CreateTownWind())
            {
                if (_windLeaves && _windLeaves.gameObject.activeSelf)
                {
                    _windLeaves.gameObject.SetActive(false);
                    _windStreaks.gameObject.SetActive(false);
                }
                return;
            }
            var koh = _player.transform.position;
            float ground = koh.y - TownActorFootOffset - _townJumpHeight;
            // Leaves start upwind, so that they cross the view.
            _windLeaves.transform.position = new Vector3(koh.x, ground + 2.6f, koh.z) - TownWindDirection * 5f;
            _windStreaks.transform.position = new Vector3(koh.x, ground + 1.7f, koh.z) - TownWindDirection * 5f;
            if (!_windLeaves.gameObject.activeSelf)
            {
                _windLeaves.gameObject.SetActive(true);
                _windStreaks.gameObject.SetActive(true);
                _windLeaves.Clear();
                _windStreaks.Clear();
                _windLeaves.Play();
                _windStreaks.Play();
            }
            SetTownWind(TownGust(koh));
        }

        private void SetTownWind(float gust)
        {
            var leaves = _windLeaves.emission;
            leaves.rateOverTime = Mathf.Lerp(0.8f, 4.5f, gust * gust);
            var streaks = _windStreaks.emission;
            streaks.rateOverTime = gust > 0.62f ? Mathf.Lerp(0.5f, 2.2f, (gust - 0.62f) / 0.38f) : 0f;
            var push = _windLeaves.velocityOverLifetime;
            float speed = Mathf.Lerp(0.7f, 2.1f, gust);
            push.x = new ParticleSystem.MinMaxCurve(TownWindDirection.x * speed * 0.7f, TownWindDirection.x * speed * 1.3f);
            push.z = new ParticleSystem.MinMaxCurve(TownWindDirection.z * speed * 0.3f, TownWindDirection.z * speed * 1.7f);
            push.y = new ParticleSystem.MinMaxCurve(-0.5f, -0.2f);
        }

        private bool CreateTownWind()
        {
            if (_townWindFailed) return false;
            var leafShader = AssetMode.Load<Shader>("Shaders/TownLeaf");
            var streakShader = AssetMode.Load<Shader>("Shaders/DustMote");
            if (!leafShader || !leafShader.isSupported || !streakShader) { _townWindFailed = true; return false; }
            _leafMaterial = new Material(leafShader) { name = "Town leaves (runtime)", hideFlags = HideFlags.DontSave };
            _streakMaterial = new Material(streakShader) { name = "Town wind (runtime)", hideFlags = HideFlags.DontSave };
            _windLeaves = CreateWindLeaves();
            _windStreaks = CreateWindStreaks();
            SetTownWind(0.5f);
            return true;
        }

        private ParticleSystem NewWindSystem(string objectName, Vector3 box)
        {
            var holder = new GameObject(objectName);
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private ParticleSystem CreateWindLeaves()
        {
            var system = NewWindSystem("Town leaves", new Vector3(12f, 3.4f, 16f));
            var main = system.main;
            main.maxParticles = 40;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.38f);
            main.startRotation3D = true;
            // Tilted, seldom edge-on: a leaf seen from its edge is lost at the game's resolution.
            var tilt = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);
            main.startRotationX = tilt; main.startRotationY = tilt; main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // The town's own trees: mostly olive and yellowed green, a few turned.
            var colours = new Gradient { mode = GradientMode.Fixed };
            colours.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.44f, 0.55f, 0.18f), 0.35f), new GradientColorKey(new Color(0.62f, 0.66f, 0.24f), 0.65f),
                new GradientColorKey(new Color(0.80f, 0.68f, 0.26f), 0.88f), new GradientColorKey(new Color(0.76f, 0.44f, 0.20f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
            var push = system.velocityOverLifetime;
            push.enabled = true;
            push.space = ParticleSystemSimulationSpace.World;
            var noise = system.noise; // the wandering fall
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.3f;
            var tumble = system.rotationOverLifetime;
            tumble.enabled = true;
            tumble.separateAxes = true;
            tumble.x = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            tumble.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            tumble.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
            FadeInOut(system, 1f, 0.1f, 0.85f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _leafMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return system;
        }

        private ParticleSystem CreateWindStreaks()
        {
            var system = NewWindSystem("Town wind", new Vector3(6f, 2.2f, 13f));
            var main = system.main;
            main.maxParticles = 6;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2f);
            main.startColor = new Color(1f, 1f, 0.94f, 1f);
            main.startSize = 0.1f;
            var push = system.velocityOverLifetime;
            push.enabled = true;
            push.space = ParticleSystemSimulationSpace.World;
            push.x = new ParticleSystem.MinMaxCurve(TownWindDirection.x * 4.5f, TownWindDirection.x * 6.5f);
            push.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            push.z = new ParticleSystem.MinMaxCurve(TownWindDirection.z * 4.5f, TownWindDirection.z * 6.5f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.35f;
            var trails = system.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = 0.32f;
            trails.minVertexDistance = 0.12f;
            trails.dieWithParticles = false;
            trails.inheritParticleColor = false;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.widthOverTrail = 0.7f;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(1f, 1f, 0.94f), 0f), new GradientColorKey(new Color(1f, 1f, 0.94f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.26f, 0.3f), new GradientAlphaKey(0.26f, 0.6f), new GradientAlphaKey(0f, 1f) });
            trails.colorOverLifetime = fade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.None; // only the trail
            renderer.trailMaterial = _streakMaterial;
            return system;
        }

        private static void FadeInOut(ParticleSystem system, float alpha, float shown, float leaving)
        {
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, shown), new GradientAlphaKey(alpha, leaving), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }
    }
}
