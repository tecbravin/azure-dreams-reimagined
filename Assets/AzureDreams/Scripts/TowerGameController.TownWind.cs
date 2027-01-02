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
        private static readonly Gradient TownLeafColors = CreateTownLeafColors();
        private static readonly Gradient TownLeafFade = CreateTownFadeGradient(Color.white, 1f, 0.1f, 0.85f);
        private static readonly Gradient TownStreakFade = CreateTownFadeGradient(new Color(1f, 1f, 0.94f), 0.26f, 0.3f, 0.6f);

        private static Gradient CreateTownLeafColors()
        {
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.44f, 0.55f, 0.18f), 0.35f), new GradientColorKey(new Color(0.62f, 0.66f, 0.24f), 0.65f),
                new GradientColorKey(new Color(0.80f, 0.68f, 0.26f), 0.88f), new GradientColorKey(new Color(0.76f, 0.44f, 0.20f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private static Gradient CreateTownFadeGradient(Color tint, float alpha, float shown, float leaving)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, shown), new GradientAlphaKey(alpha, leaving), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private ParticleSystem _windLeaves, _windStreaks;
        private Material _leafMaterial, _streakMaterial;
        private bool _townWindFailed;
        private bool _townStreaksOn;
        private float _appliedStreakRate;

        /// <summary>0..1 at that place, now; the same wave as the trees' Sway().</summary>
        internal static float TownGust(Vector3 at) => 0.5f + 0.5f * Mathf.Sin(TownGustPhase(at));
        private static float TownGustPhase(Vector3 at) => Time.timeSinceLevelLoad * 0.35f + at.x * 0.05f + at.z * 0.04f;

        private void UpdateTownWind()
        {
            UpdateMeadow();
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
            Vector3 upwind = TownWindDirection * 5f;
            Vector3 leafPos = new Vector3(koh.x, ground + 2.6f, koh.z) - upwind;
            Vector3 streakPos = new Vector3(koh.x, ground + 1.7f, koh.z) - upwind;
            if ((_windLeaves.transform.position - leafPos).sqrMagnitude > 1e-4f) _windLeaves.transform.position = leafPos;
            if ((_windStreaks.transform.position - streakPos).sqrMagnitude > 1e-4f) _windStreaks.transform.position = streakPos;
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

        private float _appliedGust = -1f;

        private void ReleaseTownWind()
        {
            if (_windLeaves) DestroyGenerated(_windLeaves.gameObject);
            if (_windStreaks) DestroyGenerated(_windStreaks.gameObject);
            if (_leafMaterial) DestroyGenerated(_leafMaterial);
            if (_streakMaterial) DestroyGenerated(_streakMaterial);
            _windLeaves = _windStreaks = null;
            _leafMaterial = _streakMaterial = null;
            _appliedGust = -1f;
            _townStreaksOn = false;
            _appliedStreakRate = 0f;
        }

        private void SetTownWind(float gust)
        {
            if (Mathf.Abs(_appliedGust - gust) < .025f && (_appliedGust > .62f) == (gust > .62f)) return;
            _appliedGust = gust;
            float rateScale = MobileProfile.Active ? 0.6f : 1f;
            var leaves = _windLeaves.emission;
            leaves.rateOverTime = Mathf.Lerp(0.8f, 4.5f, gust * gust) * rateScale;
            bool streaksOn = gust > 0.62f;
            if (streaksOn != _townStreaksOn)
            {
                _townStreaksOn = streaksOn;
                _appliedStreakRate = streaksOn ? Mathf.Lerp(0.5f, 2.2f, (gust - 0.62f) / 0.38f) * rateScale : 0f;
                var streaks = _windStreaks.emission;
                streaks.rateOverTime = _appliedStreakRate;
            }
            else if (streaksOn)
            {
                float streakRate = Mathf.Lerp(0.5f, 2.2f, (gust - 0.62f) / 0.38f) * rateScale;
                if (Mathf.Abs(_appliedStreakRate - streakRate) > 0.025f)
                {
                    _appliedStreakRate = streakRate;
                    var streaks = _windStreaks.emission;
                    streaks.rateOverTime = streakRate;
                }
            }
            var push = _windLeaves.velocityOverLifetime;
            float speed = Mathf.Lerp(0.7f, 2.1f, gust);
            push.x = new ParticleSystem.MinMaxCurve(TownWindDirection.x * speed * 0.7f, TownWindDirection.x * speed * 1.3f);
            push.z = new ParticleSystem.MinMaxCurve(TownWindDirection.z * speed * 0.3f, TownWindDirection.z * speed * 1.7f);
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
            main.cullingMode = ParticleSystemCullingMode.Pause;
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
            main.maxParticles = MobileProfile.Active ? 24 : 40;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.38f);
            main.startRotation3D = true;
            // Tilted, seldom edge-on: a leaf seen from its edge is lost at the game's resolution.
            var tilt = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);
            main.startRotationX = tilt; main.startRotationY = tilt; main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // The town's own trees: mostly olive and yellowed green, a few turned.
            main.startColor = new ParticleSystem.MinMaxGradient(TownLeafColors) { mode = ParticleSystemGradientMode.RandomColor };
            var push = system.velocityOverLifetime;
            push.enabled = true;
            push.space = ParticleSystemSimulationSpace.World;
            push.y = new ParticleSystem.MinMaxCurve(-0.5f, -0.2f);
            var noise = system.noise; // the wandering fall
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = 0.55f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.3f;
            var tumble = system.rotationOverLifetime;
            tumble.enabled = true;
            tumble.separateAxes = true;
            tumble.x = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            tumble.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            tumble.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
            var leafFade = system.colorOverLifetime;
            leafFade.enabled = true;
            leafFade.color = TownLeafFade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _leafMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return system;
        }

        private ParticleSystem CreateWindStreaks()
        {
            var system = NewWindSystem("Town wind", new Vector3(6f, 2.2f, 13f));
            var main = system.main;
            main.maxParticles = MobileProfile.Active ? 4 : 6;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2f);
            main.startColor = new Color(1f, 1f, 0.94f, 1f);
            main.startSize = 0.1f;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var push = system.velocityOverLifetime;
            push.enabled = true;
            push.space = ParticleSystemSimulationSpace.World;
            push.x = new ParticleSystem.MinMaxCurve(TownWindDirection.x * 4.5f, TownWindDirection.x * 6.5f);
            push.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            push.z = new ParticleSystem.MinMaxCurve(TownWindDirection.z * 4.5f, TownWindDirection.z * 6.5f);
            var noise = system.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = 0.7f;
            noise.frequency = 0.35f;
            var trails = system.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = 0.32f;
            trails.minVertexDistance = 0.22f;
            trails.dieWithParticles = false;
            trails.inheritParticleColor = false;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.widthOverTrail = 0.7f;
            trails.colorOverLifetime = TownStreakFade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.None; // only the trail
            renderer.trailMaterial = _streakMaterial;
            return system;
        }
    }
}
