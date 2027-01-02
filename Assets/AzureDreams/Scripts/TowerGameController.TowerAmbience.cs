using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined tower atmosphere: a low drifting mist over the floor and fine dust falling through the
    /// light, both in a box that follows Koh (DustMote particles). Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum AmbienceBiome { None, Default, Volcanic, Crystal, DeepForest }

        private static readonly Gradient MistVolcanicGradient = MakeAlphaGradient(Color.white, Color.white, 0.065f, .4f, .7f);
        private static readonly Gradient MistCrystalGradient = MakeAlphaGradient(Color.white, Color.white, 0.085f, .4f, .7f);
        private static readonly Gradient MistForestGradient = MakeAlphaGradient(Color.white, Color.white, 0.06f, .4f, .7f);
        private static readonly Gradient MistDefaultGradient = MakeAlphaGradient(Color.white, Color.white, 0.07f, .4f, .7f);
        private static readonly Gradient DustVolcanicGradient = MakeAlphaGradient(new Color(1f, .95f, .7f), new Color(1f, .35f, .08f), .85f, .18f, .7f, .75f);
        private static readonly Gradient DustCrystalGradient = MakeAlphaGradient(Color.white, new Color(.75f, .92f, 1f), .62f, .25f, .75f, .55f);
        private static readonly Gradient DustForestGradient = MakeAlphaGradient(Color.white, Color.white, .72f, .25f, .75f, .68f);
        private static readonly Gradient DustDefaultGradient = MakeAlphaGradient(Color.white, Color.white, .4f, .25f, .75f, .4f);
        private static readonly Gradient ForegroundDriftGradient = MakeAlphaGradient(Color.white, Color.white, .19f, .25f, .75f, .16f);
        private static readonly AnimationCurve CrystalTwinkleCurve = new(
            new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1.15f), new Keyframe(0.5f, 0.65f),
            new Keyframe(0.75f, 1.2f), new Keyframe(1f, 0.35f));

        private static Gradient MakeAlphaGradient(Color a, Color b, float peakA, float tA, float tB, float peakB = -1f)
        {
            if (peakB < 0f) peakB = peakA;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakA, tA), new GradientAlphaKey(peakB, tB), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private Material _ambienceMaterial, _mistGridMaterial;
        private Rendering.PsxLowResRender _mistGrid;
        private ParticleSystemRenderer _mistRenderer;
        private AmbienceBiome _ambienceBiome;
        private Camera _mistGridCamera, _mistUnsupportedCamera;
        private bool _mistShaderUnsupported, _mistUnsupportedReimagined;

        private ParticleSystem _towerMist, _towerDust, _towerForegroundDrift;

        private void ReleaseTowerAmbienceResources()
        {
            ReleaseSunAndDepth();
            ReleaseRoomLight();
            ParticleFxLibrary.Release();
            SteamPlume.ReleaseSharedResources();
            TowerBrazierFire.ReleaseSharedResources();
            AuraBikeDust.ReleaseSharedResources();
            ReleaseAcidRainResources();
            ReleaseSpellParticleMaterial();
            ReleaseSpellShapeResources();
            ReleaseCrystalBiomeMaterial();
            ReleaseVolcanicBiomeMaterial();
            if (_ambienceMaterial) { Destroy(_ambienceMaterial); _ambienceMaterial = null; }
            if (_mistGridMaterial) { Destroy(_mistGridMaterial); _mistGridMaterial = null; }
            _mistRenderer = null;
            _mistGrid = null;
            _mistGridCamera = null;
            _mistShaderUnsupported = false;
            _mistUnsupportedCamera = null;
            Rendering.PsxLowResRender.GridParticles = false;
        }

        private AmbienceBiome CurrentAmbienceBiome()
        {
            if (InVolcanicFloor) return AmbienceBiome.Volcanic;
            if (InCrystalFloor) return AmbienceBiome.Crystal;
            if (InDeepForestFloor) return AmbienceBiome.DeepForest;
            return AmbienceBiome.Default;
        }

        private void UpdateTowerAmbience()
        {
            bool wanted = ParticlesEnabled && AssetMode.IsReimagined && _area == Area.Tower && _player;
            if (!wanted)
            {
                Rendering.PsxLowResRender.GridParticles = false;
                if (_towerMist && _mistRenderer && _ambienceMaterial && _mistRenderer.sharedMaterial != _ambienceMaterial)
                    _mistRenderer.sharedMaterial = _ambienceMaterial;
                if (_towerMist && _towerMist.gameObject.activeSelf) _towerMist.gameObject.SetActive(false);
                if (_towerDust && _towerDust.gameObject.activeSelf) _towerDust.gameObject.SetActive(false);
                if (_towerForegroundDrift && _towerForegroundDrift.gameObject.activeSelf) _towerForegroundDrift.gameObject.SetActive(false);
                return;
            }
            bool createdMist = !_towerMist;
            bool createdDust = !_towerDust;
            if (createdMist) _towerMist = CreateTowerAmbience("Tower floor mist", mist: true);
            if (createdDust) _towerDust = CreateTowerAmbience("Tower falling dust", mist: false);
            if (!_towerMist || !_towerDust) return;
            UseReducedMist();
            var biome = CurrentAmbienceBiome();
            if (biome != _ambienceBiome)
            {
                _ambienceBiome = biome;
                ApplyTowerAmbienceBiome(_towerMist, mist: true, biome);
                ApplyTowerAmbienceBiome(_towerDust, mist: false, biome);
                if (_towerMist.gameObject.activeSelf) { _towerMist.Clear(); _towerMist.Play(); }
                if (_towerDust.gameObject.activeSelf) { _towerDust.Clear(); _towerDust.Play(); }
            }
            else
            {
                if (createdMist) ApplyTowerAmbienceBiome(_towerMist, mist: true, biome);
                if (createdDust) ApplyTowerAmbienceBiome(_towerDust, mist: false, biome);
            }
            float ground = _player.transform.position.y - TownActorFootOffset;
            var p = _player.transform.position;
            float dustHeight = biome switch
            {
                AmbienceBiome.Volcanic => .35f,
                AmbienceBiome.DeepForest => 1.5f,
                _ => 3.2f
            };
            FollowTowerAmbience(_towerMist, new Vector3(p.x, ground + .15f, p.z));
            FollowTowerAmbience(_towerDust, new Vector3(p.x, ground + dustHeight, p.z));
            UpdateTowerForegroundDrift(p, biome);
        }

        private void UpdateTowerForegroundDrift(Vector3 playerPos, AmbienceBiome biome)
        {
            bool wantNear = _gameCamera && !ReduceMotionEnabled;
            if (!wantNear)
            {
                if (_towerForegroundDrift && _towerForegroundDrift.gameObject.activeSelf)
                    _towerForegroundDrift.gameObject.SetActive(false);
                return;
            }
            if (!_towerForegroundDrift)
            {
                _towerForegroundDrift = CreateTowerAmbience("Tower foreground drift", mist: false);
                if (!_towerForegroundDrift) return;
                var main = _towerForegroundDrift.main;
                main.maxParticles = MobileProfile.Active ? 4 : 10;
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 6.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                var emission = _towerForegroundDrift.emission;
                emission.rateOverTime = MobileProfile.Active ? 0.9f : 2.1f;
                var col = _towerForegroundDrift.colorOverLifetime;
                col.color = ForegroundDriftGradient;
            }
            var mainColor = _towerForegroundDrift.main;
            mainColor.startColor = biome switch
            {
                AmbienceBiome.Volcanic => new Color(1f, 0.62f, 0.28f, 1f),
                AmbienceBiome.Crystal => new Color(0.65f, 0.86f, 1f, 1f),
                AmbienceBiome.DeepForest => new Color(0.72f, 1f, 0.64f, 1f),
                _ => new Color(0.82f, 0.86f, 1f, 1f),
            };
            Vector3 nearPos = Vector3.Lerp(playerPos + Vector3.up * 0.8f, _gameCamera.transform.position, 0.44f);
            FollowTowerAmbience(_towerForegroundDrift, nearPos);
        }

        // The mist is drawn into the reduced picture (a third of the cost, the same look). At native resolution there
        // is no reduced picture and it stays an ordinary particle system.
        private void UseReducedMist()
        {
            if (_mistGridCamera != _gameCamera)
            {
                _mistGridCamera = _gameCamera;
                _mistGrid = _gameCamera && _gameCamera.TryGetComponent(out Rendering.PsxLowResRender grid) ? grid : null;
                _mistShaderUnsupported = false;
                _mistUnsupportedCamera = null;
            }
            bool reduced = _mistGrid && _mistGrid.ReducesPicture;
            if (reduced && !_mistGridMaterial)
            {
                bool sameUnsupportedContext = _mistShaderUnsupported && _mistUnsupportedCamera == _gameCamera &&
                    _mistUnsupportedReimagined == AssetMode.IsReimagined;
                if (!sameUnsupportedContext)
                {
                    _mistShaderUnsupported = false;
                    var shader = AssetMode.Load<Shader>("Shaders/TowerMist");
                    if (shader && shader.isSupported)
                        _mistGridMaterial = new Material(shader) { name = "Tower mist (runtime)" };
                    else if (shader)
                    {
                        _mistShaderUnsupported = true;
                        _mistUnsupportedCamera = _gameCamera;
                        _mistUnsupportedReimagined = AssetMode.IsReimagined;
                    }
                }
            }
            reduced = reduced && _mistGridMaterial;
            Rendering.PsxLowResRender.GridParticles = reduced;
            if (!_mistRenderer || _mistRenderer.gameObject != _towerMist.gameObject)
                _mistRenderer = _towerMist.GetComponent<ParticleSystemRenderer>();
            var material = reduced ? _mistGridMaterial : _ambienceMaterial;
            if (material && _mistRenderer.sharedMaterial != material) _mistRenderer.sharedMaterial = material;
        }

        private static void ApplyTowerAmbienceBiome(ParticleSystem system, bool mist, AmbienceBiome biome)
        {
            var main = system.main;
            var emission = system.emission;
            var shape = system.shape;
            var noise = system.noise;
            var color = system.colorOverLifetime;
            Gradient gradient;

            float budgetScale = MobileProfile.Active ? 0.6f : 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            if (mist)
            {
                main.maxParticles = Mathf.Max(20, Mathf.RoundToInt(70 * budgetScale));
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .1f);
                main.startSize = MobileProfile.Active
                    ? new ParticleSystem.MinMaxCurve(1.3f, 2.2f)
                    : new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                emission.rateOverTime = 8f * budgetScale;
                shape.scale = new Vector3(14f, .3f, 12f);
                noise.strength = .15f; noise.frequency = .2f;
                switch (biome)
                {
                    case AmbienceBiome.Volcanic:
                        main.startColor = new Color(.78f, .28f, .12f, 1f);
                        main.gravityModifier = -.012f;
                        gradient = MistVolcanicGradient;
                        break;
                    case AmbienceBiome.Crystal:
                        main.startColor = new Color(.44f, .62f, .98f, 1f);
                        main.gravityModifier = 0f;
                        gradient = MistCrystalGradient;
                        break;
                    case AmbienceBiome.DeepForest:
                        main.startColor = new Color(.34f, .60f, .38f, 1f);
                        main.gravityModifier = 0f;
                        gradient = MistForestGradient;
                        break;
                    default:
                        main.startColor = new Color(.62f, .5f, .7f, 1f);
                        main.gravityModifier = 0f;
                        gradient = MistDefaultGradient;
                        break;
                }
            }
            else
            {
                switch (biome)
                {
                    case AmbienceBiome.Volcanic:
                        // Rising glowing embers in volcanic lava floors.
                        main.maxParticles = Mathf.Max(30, Mathf.RoundToInt(100 * budgetScale));
                        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .36f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.03f, .065f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(1f, .46f, .08f, 1f), new Color(1f, .86f, .28f, 1f));
                        main.gravityModifier = -.055f;
                        emission.rateOverTime = 16f * budgetScale;
                        shape.scale = new Vector3(13f, .4f, 11f);
                        noise.strength = .28f; noise.frequency = .65f;
                        gradient = DustVolcanicGradient;
                        break;
                    case AmbienceBiome.Crystal:
                        // Drifting icy crystal motes in frozen crystal caverns.
                        main.maxParticles = Mathf.Max(30, Mathf.RoundToInt(100 * budgetScale));
                        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.01f, .07f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.03f, .065f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(.64f, .88f, 1f, 1f), new Color(.92f, .96f, 1f, 1f));
                        main.gravityModifier = .018f;
                        emission.rateOverTime = 18f * budgetScale;
                        shape.scale = new Vector3(13f, .6f, 11f);
                        noise.strength = .18f; noise.frequency = .45f;
                        gradient = DustCrystalGradient;
                        break;
                    case AmbienceBiome.DeepForest:
                        // Drifting golden-green fireflies and leaf spores in deep forest floors.
                        main.maxParticles = Mathf.Max(30, Mathf.RoundToInt(90 * budgetScale));
                        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.04f, .14f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.035f, .07f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(.62f, .94f, .32f, 1f), new Color(.98f, .95f, .46f, 1f));
                        main.gravityModifier = -.004f;
                        emission.rateOverTime = 15f * budgetScale;
                        shape.scale = new Vector3(13f, 2.2f, 11f);
                        noise.strength = .35f; noise.frequency = .75f;
                        gradient = DustForestGradient;
                        break;
                    default:
                        main.maxParticles = Mathf.Max(30, Mathf.RoundToInt(90 * budgetScale));
                        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, .05f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.025f, .05f);
                        main.startColor = new Color(1f, .9f, .75f, 1f);
                        main.gravityModifier = .025f;
                        emission.rateOverTime = 14f * budgetScale;
                        shape.scale = new Vector3(12f, .5f, 10f);
                        noise.strength = .1f; noise.frequency = .5f;
                        gradient = DustDefaultGradient;
                        break;
                }
            }
            var sizeOverLife = system.sizeOverLifetime;
            if (!mist && biome == AmbienceBiome.Crystal)
            {
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, CrystalTwinkleCurve);
            }
            else
            {
                sizeOverLife.enabled = false;
            }
            color.color = gradient;
        }

        private static void FollowTowerAmbience(ParticleSystem system, Vector3 position)
        {
            var t = system.transform;
            if (!system.gameObject.activeSelf) { t.position = position; system.gameObject.SetActive(true); system.Clear(); system.Play(); return; }
            if ((t.position - position).sqrMagnitude > 1e-4f) t.position = position;
        }

        private ParticleSystem CreateTowerAmbience(string name, bool mist)
        {
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.prewarm = false;
            main.playOnAwake = false;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var noise = system.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var color = system.colorOverLifetime;
            color.enabled = true;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            // Every ambience system uses the same DustMote shader and no per-system properties: share one material
            // (a new one per floor was never destroyed).
            if (!_ambienceMaterial) _ambienceMaterial = new Material(shader) { name = "Tower ambience (runtime)" };
            renderer.sharedMaterial = _ambienceMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }
    }
}
