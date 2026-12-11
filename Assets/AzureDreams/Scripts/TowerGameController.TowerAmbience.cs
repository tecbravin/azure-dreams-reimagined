using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined tower atmosphere: a low drifting mist over the floor and fine dust falling through the
    /// light, both in a box that follows Koh (DustMote particles). Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private Material _ambienceMaterial;

        private ParticleSystem _towerMist, _towerDust;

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
            float ground = _player.transform.position.y - TownActorFootOffset;
            var p = _player.transform.position;
            FollowTowerAmbience(_towerMist, new Vector3(p.x, ground + .15f, p.z));
            FollowTowerAmbience(_towerDust, new Vector3(p.x, ground + 3.2f, p.z));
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
            var gradient = new Gradient();
            if (mist)
            {
                main.maxParticles = 70;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .1f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                main.startColor = new Color(.62f, .5f, .7f, 1f);
                emission.rateOverTime = 8f;
                shape.scale = new Vector3(14f, .3f, 12f);
                noise.strength = .15f; noise.frequency = .2f;
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.07f, .4f), new GradientAlphaKey(.07f, .7f), new GradientAlphaKey(0f, 1f) });
            }
            else
            {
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
            }
            color.color = gradient;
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
