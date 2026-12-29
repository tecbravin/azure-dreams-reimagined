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

        private Material _ambienceMaterial;
        private AmbienceBiome _ambienceBiome;

        private ParticleSystem _towerMist, _towerDust;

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
                if (_towerMist && _towerMist.gameObject.activeSelf) _towerMist.gameObject.SetActive(false);
                if (_towerDust && _towerDust.gameObject.activeSelf) _towerDust.gameObject.SetActive(false);
                return;
            }
            if (!_towerMist) _towerMist = CreateTowerAmbience("Tower floor mist", mist: true);
            if (!_towerDust) _towerDust = CreateTowerAmbience("Tower falling dust", mist: false);
            if (!_towerMist || !_towerDust) return;
            var biome = CurrentAmbienceBiome();
            if (biome != _ambienceBiome)
            {
                _ambienceBiome = biome;
                ApplyTowerAmbienceBiome(_towerMist, mist: true, biome);
                ApplyTowerAmbienceBiome(_towerDust, mist: false, biome);
                _towerMist.Clear(); _towerMist.Play();
                _towerDust.Clear(); _towerDust.Play();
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
        }

        private static void ApplyTowerAmbienceBiome(ParticleSystem system, bool mist, AmbienceBiome biome)
        {
            var main = system.main;
            var emission = system.emission;
            var shape = system.shape;
            var noise = system.noise;
            var color = system.colorOverLifetime;
            var gradient = new Gradient();

            if (mist)
            {
                main.maxParticles = 70;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .1f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                emission.rateOverTime = 8f;
                shape.scale = new Vector3(14f, .3f, 12f);
                noise.strength = .15f; noise.frequency = .2f;
                float peakAlpha = .07f;
                switch (biome)
                {
                    case AmbienceBiome.Volcanic:
                        main.startColor = new Color(.78f, .28f, .12f, 1f);
                        main.gravityModifier = -.012f;
                        peakAlpha = .065f;
                        break;
                    case AmbienceBiome.Crystal:
                        main.startColor = new Color(.46f, .70f, .96f, 1f);
                        main.gravityModifier = 0f;
                        peakAlpha = .07f;
                        break;
                    case AmbienceBiome.DeepForest:
                        main.startColor = new Color(.34f, .60f, .38f, 1f);
                        main.gravityModifier = 0f;
                        peakAlpha = .06f;
                        break;
                    default:
                        main.startColor = new Color(.62f, .5f, .7f, 1f);
                        main.gravityModifier = 0f;
                        break;
                }
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, .4f), new GradientAlphaKey(peakAlpha, .7f), new GradientAlphaKey(0f, 1f) });
            }
            else
            {
                switch (biome)
                {
                    case AmbienceBiome.Volcanic:
                        // Rising glowing embers in volcanic lava floors.
                        main.maxParticles = 100;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .36f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.03f, .065f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(1f, .46f, .08f, 1f), new Color(1f, .86f, .28f, 1f));
                        main.gravityModifier = -.055f;
                        emission.rateOverTime = 16f;
                        shape.scale = new Vector3(13f, .4f, 11f);
                        noise.strength = .28f; noise.frequency = .65f;
                        gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, .95f, .7f), 0f), new GradientColorKey(new Color(1f, .35f, .08f), 1f) },
                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .18f), new GradientAlphaKey(.75f, .7f), new GradientAlphaKey(0f, 1f) });
                        break;
                    case AmbienceBiome.Crystal:
                        // Drifting icy crystal motes in frozen crystal caverns.
                        main.maxParticles = 100;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.01f, .07f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.03f, .065f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(.64f, .88f, 1f, 1f), new Color(.92f, .96f, 1f, 1f));
                        main.gravityModifier = .018f;
                        emission.rateOverTime = 18f;
                        shape.scale = new Vector3(13f, .6f, 11f);
                        noise.strength = .18f; noise.frequency = .45f;
                        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.75f, .92f, 1f), 1f) },
                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.62f, .25f), new GradientAlphaKey(.55f, .75f), new GradientAlphaKey(0f, 1f) });
                        break;
                    case AmbienceBiome.DeepForest:
                        // Drifting golden-green fireflies and leaf spores in deep forest floors.
                        main.maxParticles = 90;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(.04f, .14f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.035f, .07f);
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(.62f, .94f, .32f, 1f), new Color(.98f, .95f, .46f, 1f));
                        main.gravityModifier = -.004f;
                        emission.rateOverTime = 15f;
                        shape.scale = new Vector3(13f, 2.2f, 11f);
                        noise.strength = .35f; noise.frequency = .75f;
                        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.72f, .25f), new GradientAlphaKey(.68f, .75f), new GradientAlphaKey(0f, 1f) });
                        break;
                    default:
                        main.maxParticles = 90;
                        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, .05f);
                        main.startSize = new ParticleSystem.MinMaxCurve(.025f, .05f);
                        main.startColor = new Color(1f, .9f, .75f, 1f);
                        main.gravityModifier = .025f;
                        emission.rateOverTime = 14f;
                        shape.scale = new Vector3(12f, .5f, 10f);
                        noise.strength = .1f; noise.frequency = .5f;
                        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.4f, .25f), new GradientAlphaKey(.4f, .75f), new GradientAlphaKey(0f, 1f) });
                        break;
                }
            }
            color.color = gradient;
        }

        private static void FollowTowerAmbience(ParticleSystem system, Vector3 position)
        {
            if (!system.gameObject.activeSelf) { system.gameObject.SetActive(true); system.Clear(); system.Play(); }
            system.transform.position = position;
        }

        private ParticleSystem CreateTowerAmbience(string name, bool mist)
        {
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var noise = system.noise;
            noise.enabled = true;
            var color = system.colorOverLifetime;
            color.enabled = true;
            ApplyTowerAmbienceBiome(system, mist, CurrentAmbienceBiome());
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
