using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined only: fine dust drifting in the lamp light of the town interiors. One small particle
    /// system (60 motes) follows Koh in a box around him; nothing in the tower, the open town or the pool.
    /// Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private ParticleSystem _dustMotes;
        private Material _dustMaterial;

        private void UpdateDustMotes()
        {
            bool wanted = ParticlesEnabled && AssetMode.IsReimagined && _interior && _player && _area == Area.Town &&
                _interior.interiorId is not (PoolOpenRoom or PoolClosedRoom);
            if (!wanted)
            {
                if (_dustMotes && _dustMotes.gameObject.activeSelf) _dustMotes.gameObject.SetActive(false);
                _shaftInterior = null;
                return;
            }
            if (!_dustMotes && !CreateDustMotes()) return;
            if (!_dustMotes.gameObject.activeSelf)
            {
                _dustMotes.gameObject.SetActive(true);
                _dustMotes.Clear();
                _dustMotes.Play();
            }
            _dustMotes.transform.position = _player.transform.position + Vector3.up * 1.2f;
            if (_shaftInterior != _interior) BuildInteriorLightShafts();
        }

        private Object _shaftInterior;
        private Material _shaftMaterial;

        /// <summary>
        /// Three soft light shafts slanting down from the back wall (top of the screen) of the room, spread
        /// over the middle of its width. Generic placement: the window positions of each building are not
        /// decoded. Parented to the interior, so they go away with it.
        /// </summary>
        private void BuildInteriorLightShafts()
        {
            _shaftInterior = _interior;
            if (_interior.transform.Find("Interior light shaft")) return;
            var renderer = _interior.GetComponent<MeshRenderer>();
            if (!renderer) return;
            if (!_shaftMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/DustMote");
                if (!shader) return;
                _shaftMaterial = new Material(shader) { name = "Interior light shafts (runtime)" };
                _shaftMaterial.SetFloat("_Ring", 2f);
            }
            var bounds = renderer.bounds;
            float z0 = bounds.min.z + 1.2f, top = Mathf.Min(bounds.max.y, 3.2f);
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, 0.3f + 0.2f * i);
                const float width = 1.1f, reach = 3.4f, slant = 1.3f;
                var mesh = new Mesh { name = "Interior light shaft" };
                mesh.vertices = new[]
                {
                    new Vector3(x - width * .5f + slant, 0f, z0 + reach), new Vector3(x + width * .5f + slant + .5f, 0f, z0 + reach),
                    new Vector3(x + width * .35f, top, z0), new Vector3(x - width * .35f, top, z0),
                };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                var c = new Color(1f, .86f, .6f, .11f);
                mesh.colors = new[] { c, c, c, c };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();
                var shaft = new GameObject("Interior light shaft");
                shaft.transform.SetParent(_interior.transform, true);
                shaft.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = shaft.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _shaftMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private bool CreateDustMotes()
        {
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return false;
            _dustMaterial = new Material(shader) { name = "Interior dust motes (runtime)" };
            var holder = new GameObject("Interior dust motes");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            bool lowEnd = PostProcessingController.LowEndPlatform;
            main.maxParticles = lowEnd ? 30 : 60;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            main.startColor = new Color(1f, 0.88f, 0.66f, 1f);
            main.gravityModifier = -0.002f;
            var emission = system.emission;
            emission.rateOverTime = lowEnd ? 3.5f : 7f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(9f, 2.6f, 7f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.35f), new GradientAlphaKey(0.32f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _dustMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _dustMotes = system;
            return true;
        }
    }
}
