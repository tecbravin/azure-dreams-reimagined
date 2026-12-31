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
        private enum InteriorDustTheme { Default, Blacksmith, Fortune, MonsterHut }

        private static readonly Gradient InteriorDustGradient = CreateInteriorDustGradient();
        private static Gradient CreateInteriorDustGradient()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.35f), new GradientAlphaKey(0.32f, 0.7f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private ParticleSystem _dustMotes;
        private Material _dustMaterial;
        private InteriorDustTheme _dustTheme;
        private readonly System.Collections.Generic.List<Mesh> _ownedShaftMeshes = new();
        private GameObject _shaftObject;
        private MeshRenderer _shaftRenderer;

        private InteriorDustTheme CurrentInteriorDustTheme() => _interior?.interiorId switch
        {
            BlacksmithInterior => InteriorDustTheme.Blacksmith,
            "Interior_17_fortune_house" => InteriorDustTheme.Fortune,
            "Interior_29_monster_hut_8x8" or "Interior_2d_monster_hut_9x9" => InteriorDustTheme.MonsterHut,
            _ => InteriorDustTheme.Default
        };

        private void ReleaseInteriorLightShaftMeshes()
        {
            // The interior may already have been destroyed. Keep our own reference so its child cannot
            // survive that cleanup and block a later rebuild by name.
            if (_shaftObject) Destroy(_shaftObject);
            _shaftInterior = null;
            _shaftObject = null;
            _shaftRenderer = null;
            for (int i = 0; i < _ownedShaftMeshes.Count; i++)
                if (_ownedShaftMeshes[i]) Destroy(_ownedShaftMeshes[i]);
            _ownedShaftMeshes.Clear();
        }

        private void ReleaseDustMotesResources()
        {
            ReleaseInteriorLightShaftMeshes();
            if (_dustMaterial) { Destroy(_dustMaterial); _dustMaterial = null; }
            if (_shaftMaterial) { Destroy(_shaftMaterial); _shaftMaterial = null; }
        }

        private void UpdateDustMotes()
        {
            bool wanted = ParticlesEnabled && AssetMode.IsReimagined && _interior && _player && _area == Area.Town &&
                _interior.interiorId is not (PoolOpenRoom or PoolClosedRoom);
            if (!wanted)
            {
                if (_dustMotes && _dustMotes.gameObject.activeSelf) _dustMotes.gameObject.SetActive(false);
                // Unity's destroyed parent compares equal to null, but its runtime mesh still needs disposal.
                if (_ownedShaftMeshes.Count != 0 && (!_shaftInterior || _shaftInterior != _interior || !_shaftObject))
                    ReleaseInteriorLightShaftMeshes();
                else if (_shaftRenderer && _shaftRenderer.enabled) _shaftRenderer.enabled = false;
                return;
            }
            if (!_dustMotes && !CreateDustMotes()) return;
            var theme = CurrentInteriorDustTheme();
            if (theme != _dustTheme)
            {
                _dustTheme = theme;
                var main = _dustMotes.main;
                main.startColor = theme switch
                {
                    InteriorDustTheme.Blacksmith => new Color(1f, 0.45f, 0.12f, 1f),
                    InteriorDustTheme.Fortune => new Color(0.76f, 0.56f, 1f, 1f),
                    InteriorDustTheme.MonsterHut => new Color(0.60f, 0.88f, 1f, 1f),
                    _ => new Color(1f, 0.88f, 0.66f, 1f)
                };
                main.gravityModifier = theme == InteriorDustTheme.Blacksmith ? -0.025f : -0.002f;
                main.startSize = theme == InteriorDustTheme.Blacksmith
                    ? new ParticleSystem.MinMaxCurve(0.025f, 0.055f)
                    : new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
                _dustMotes.Clear();
            }
            Vector3 dustPos = _player.transform.position + Vector3.up * 1.2f;
            if (!_dustMotes.gameObject.activeSelf)
            {
                _dustMotes.transform.position = dustPos;
                _dustMotes.gameObject.SetActive(true);
                _dustMotes.Clear();
                _dustMotes.Play();
            }
            else if ((_dustMotes.transform.position - dustPos).sqrMagnitude > 1e-4f)
            {
                _dustMotes.transform.position = dustPos;
            }
            if (_shaftInterior != _interior || !_shaftObject) BuildInteriorLightShafts();
            else if (_shaftRenderer && !_shaftRenderer.enabled) _shaftRenderer.enabled = true;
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
            ReleaseInteriorLightShaftMeshes();
            _shaftInterior = _interior;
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
            var c = CurrentInteriorDustTheme() switch
            {
                InteriorDustTheme.Blacksmith => new Color(1f, .58f, .28f, .12f),
                InteriorDustTheme.Fortune => new Color(.70f, .48f, 1f, .13f),
                InteriorDustTheme.MonsterHut => new Color(.55f, .86f, 1f, .12f),
                _ => new Color(1f, .86f, .6f, .11f)
            };
            const int shafts = 3;
            var verts = new Vector3[shafts * 4];
            var uvs = new Vector2[shafts * 4];
            var cols = new Color[shafts * 4];
            var tris = new int[shafts * 6];
            const float width = 1.1f, reach = 3.4f, slant = 1.3f;
            for (int i = 0; i < shafts; i++)
            {
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, 0.3f + 0.2f * i);
                int v = i * 4, t = i * 6;
                verts[v] = new Vector3(x - width * .5f + slant, 0f, z0 + reach);
                verts[v + 1] = new Vector3(x + width * .5f + slant + .5f, 0f, z0 + reach);
                verts[v + 2] = new Vector3(x + width * .35f, top, z0);
                verts[v + 3] = new Vector3(x - width * .35f, top, z0);
                uvs[v] = new Vector2(0, 0); uvs[v + 1] = new Vector2(1, 0);
                uvs[v + 2] = new Vector2(1, 1); uvs[v + 3] = new Vector2(0, 1);
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = c;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Interior light shaft" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            _ownedShaftMeshes.Add(mesh);
            var shaft = new GameObject("Interior light shaft");
            shaft.transform.SetParent(_interior.transform, true);
            _shaftObject = shaft;
            shaft.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = _shaftRenderer = shaft.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _shaftMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private bool CreateDustMotes()
        {
            var shader = Resources.Load<Shader>("Shaders/DustMote");
            if (!shader) return false;
            if (!_ambienceMaterial) _ambienceMaterial = new Material(shader) { name = "Tower ambience (runtime)" };
            var holder = new GameObject("Interior dust motes");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = false;
            main.cullingMode = ParticleSystemCullingMode.Pause;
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
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = 0.08f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = InteriorDustGradient;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _ambienceMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _dustMotes = system;
            return true;
        }
    }
}
