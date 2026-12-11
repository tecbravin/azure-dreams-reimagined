using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined: rings spreading on the pool surface while Koh swims (one every 0.3 s while he moves,
    /// a slower one while he floats). Flat quads with the DustMote shader in ring mode, pooled.
    /// Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float RippleLife = 1.3f;
        private readonly List<(Transform View, MeshRenderer Renderer, float Born)> _ripples = new();
        private Material _rippleMaterial;
        private Vector3 _rippleLastPosition;
        private float _rippleNext;

        private void UpdateWaterRipples()
        {
            bool active = ParticlesEnabled && AssetMode.IsReimagined && _poolKohSwimming && _player && InRestoredPool &&
                _interior.TryGetPoolWaterHeight(_player.transform.position, out _);
            float now = Time.time;
            if (active && now >= _rippleNext && _interior.TryGetPoolWaterHeight(_player.transform.position, out float water))
            {
                var position = _player.transform.position;
                var moved = position - _rippleLastPosition; moved.y = 0f;
                bool moving = moved.sqrMagnitude > 0.0004f;
                _rippleLastPosition = position;
                SpawnRipple(new Vector3(position.x, water + 0.012f, position.z));
                _rippleNext = now + (moving ? 0.3f : 0.9f);
            }
            foreach (var (view, renderer, born) in _ripples)
            {
                if (!view || !view.gameObject.activeSelf) continue;
                float age = (now - born) / RippleLife;
                if (age >= 1f || !active && age > 0.6f) { view.gameObject.SetActive(false); continue; }
                float size = Mathf.Lerp(0.35f, 1.6f, age);
                view.localScale = new Vector3(size, size, 1f);
                SetRippleAlpha(view, (1f - age) * 0.55f);
            }
        }

        private static void SetRippleAlpha(Transform view, float alpha)
        {
            // Every ripple owns its quad mesh, so its vertex alpha fades independently.
            var mesh = view.GetComponent<MeshFilter>().sharedMesh;
            var c = new Color(0.85f, 0.95f, 1f, alpha);
            mesh.colors = new[] { c, c, c, c };
        }

        private void SpawnRipple(Vector3 position)
        {
            if (!_rippleMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/DustMote");
                if (!shader) return;
                _rippleMaterial = new Material(shader) { name = "Pool ripples (runtime)" };
                _rippleMaterial.SetFloat("_Ring", 1f);
                _rippleMaterial.renderQueue = 3100; // over the water surface (same transparent queue otherwise)
            }
            Transform view = null;
            foreach (var ripple in _ripples)
                if (ripple.View && !ripple.View.gameObject.activeSelf) { view = ripple.View; _ripples.Remove(ripple); break; }
            MeshRenderer renderer;
            if (!view)
            {
                var go = new GameObject("Pool ripple");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var mesh = new Mesh { name = "Pool ripple" };
                mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _rippleMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view = go.transform;
            }
            else renderer = view.GetComponent<MeshRenderer>();
            view.position = position;
            view.gameObject.SetActive(true);
            _ripples.Add((view, renderer, Time.time));
        }
    }
}
