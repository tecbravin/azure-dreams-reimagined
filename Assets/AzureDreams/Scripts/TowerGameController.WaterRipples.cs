using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // One dynamic mesh for all contacts. A landing needs two rings and eight drops.
        private enum RippleKind { Swim, Step, Landing, Bike }
        private const int MaxRipples = 8;
        private readonly List<(Vector3 At, float Born, RippleKind Kind, Vector3 Direction, float Speed)> _ripples = new(MaxRipples);
        private readonly List<Vector3> _rippleVertices = new(MaxRipples * 40);
        private readonly List<Vector2> _rippleUvs = new(MaxRipples * 40);
        private readonly List<Color32> _rippleColors = new(MaxRipples * 40);
        private readonly List<int> _rippleIndices = new(MaxRipples * 84);
        private Material _rippleMaterial;
        private Mesh _rippleMesh;
        private MeshRenderer _rippleRenderer;
        private float _bikeWakeSurface = float.NaN;
        private Vector3 _wakePrevious;
        private float _wakeDistance, _nextSwimRing;
        private RippleKind? _wakeSource;

        private void SpawnRipple(Vector3 at, RippleKind kind, Vector3 direction = default, float speed = 0f)
        {
            if (_ripples.Count == MaxRipples) _ripples.RemoveAt(0);
            _ripples.Add((at, Time.time, kind, direction, speed));
        }

        // Measure actual travel so a blocked bike cannot throw spray, and reversing flips the wake.
        private void TrackWaterWake(Vector3 at, RippleKind kind, float now, float dt)
        {
            bool swim = kind == RippleKind.Swim;
            Vector3 delta = at - _wakePrevious;
            _wakePrevious = at;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (_wakeSource != kind || distance > 2f)
            {
                _wakeSource = kind;
                _wakeDistance = 0f;
                _nextSwimRing = now;
                distance = 0f;
            }
            if (distance <= .0001f || dt <= 0f)
            {
                if (swim && now >= _nextSwimRing)
                {
                    SpawnRipple(at, kind);
                    _nextSwimRing = now + .9f;
                }
                return;
            }
            _wakeDistance += distance;
            float speed = Mathf.Clamp01(distance / dt / (swim ? 4f : 22f));
            float spacing = swim ? .38f : Mathf.Lerp(.34f, .8f, speed);
            if (_wakeDistance < spacing) return;
            _wakeDistance %= spacing;
            SpawnRipple(at, kind, delta / distance, speed);
            _nextSwimRing = now + .6f;
        }

        private void UpdateWaterRipples()
        {
            if (!_player || _area != Area.Town || !ParticlesEnabled || !AssetMode.IsReimagined)
            {
                _wakeSource = null;
                _ripples.Clear();
                if (_rippleRenderer) _rippleRenderer.enabled = false;
                return;
            }
            float now = Time.time;
            var at = _player.transform.position;
            float water = _kohSprite ? _kohSprite.SwimWaterline : float.NaN;
            if (_poolKohSwimming && _interior && InRestoredPool && !float.IsNaN(water))
            {
                at.y = water + .012f;
                TrackWaterWake(at, RippleKind.Swim, now, Time.deltaTime);
            }
            else if (!_interior && _ridingAuraBike && !float.IsNaN(_bikeWakeSurface))
            {
                at.y = _bikeWakeSurface + .015f;
                TrackWaterWake(at, RippleKind.Bike, now, Time.deltaTime);
            }
            else _wakeSource = null;
            if (_ripples.Count > 0) RenderWaterRipples(now, _interior && InRestoredPool);
        }

        private void RenderWaterRipples(float now, bool pool)
        {
            _rippleVertices.Clear();
            _rippleUvs.Clear();
            _rippleColors.Clear();
            _rippleIndices.Clear();
            var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                var (at, born, kind, direction, speed) = _ripples[i];
                bool swimming = kind == RippleKind.Swim, landing = kind == RippleKind.Landing;
                float elapsed = now - born;
                bool wake = direction.sqrMagnitude > .5f;
                float age = elapsed / (wake ? (swimming ? .85f : .48f) : swimming ? 1.3f : landing ? .95f : .6f);
                if (age >= 1f || swimming != pool || (_interior && !pool))
                {
                    _ripples.RemoveAt(i);
                    continue;
                }
                if (wake)
                {
                    AddWaterWake(at, direction, right, speed, age, swimming);
                    continue;
                }
                float spread = 1f - (1f - age) * (1f - age);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, age);
                float radius = Mathf.Lerp(swimming ? .175f : .1f, swimming ? .8f : landing ? .72f : .42f, spread);
                AddWaterQuad(at, Vector3.right * radius, Vector3.forward * radius, .55f * fade, true);
                if (swimming) continue;
                if (landing && age > .16f)
                {
                    float inner = radius - .14f;
                    AddWaterQuad(at, Vector3.right * inner, Vector3.forward * inner, .32f * fade, true);
                }
                int count = landing ? 8 : 3;
                for (int j = 0; j < count; j++)
                {
                    float t = elapsed / ((landing ? .34f : .2f) + .035f * (j % 3));
                    if (t >= 1f) continue;
                    float angle = j * (2f * Mathf.PI / count) + born % 6f;
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var p = at + outward * (.08f + t * (landing ? .39f : .18f));
                    p.y += 4f * t * (1f - t) * (landing ? .29f : .13f) * (1f + .18f * (j % 3));
                    var side = right * (landing ? .014f : .01f);
                    var up = Vector3.up * (landing ? .028f : .018f);
                    AddWaterQuad(p, up + side, up - side, .85f * (1f - t * t), false);
                }
            }
            if (_rippleVertices.Count == 0)
            {
                if (_rippleRenderer) _rippleRenderer.enabled = false;
                return;
            }
            if (!_rippleRenderer)
            {
                var shader = AssetMode.Load<Shader>("Shaders/DustMote");
                if (!shader) return;
                _rippleMaterial = new Material(shader) { name = "Water ripples", renderQueue = 3100 };
                _rippleMaterial.SetFloat("_Ring", 1f);
                _rippleMesh = new Mesh { name = "Water contacts" };
                _rippleMesh.MarkDynamic();
                var go = new GameObject("Water ripples");
                go.transform.SetParent(transform, true);
                go.AddComponent<MeshFilter>().sharedMesh = _rippleMesh;
                _rippleRenderer = go.AddComponent<MeshRenderer>();
                _rippleRenderer.sharedMaterial = _rippleMaterial;
                _rippleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rippleRenderer.receiveShadows = false;
            }
            _rippleMesh.Clear();
            _rippleMesh.SetVertices(_rippleVertices);
            _rippleMesh.SetUVs(0, _rippleUvs);
            _rippleMesh.SetColors(_rippleColors);
            _rippleMesh.SetTriangles(_rippleIndices, 0);
            _rippleRenderer.enabled = true;
        }

        private void AddWaterWake(Vector3 at, Vector3 forward, Vector3 right, float speed, float age, bool swim)
        {
            float fade = (1f - age) * (.35f + speed * .4f);
            float length = swim ? .54f : .48f + speed * .68f;
            float spread = swim ? .25f : .18f + speed * .23f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 outward = Vector3.Cross(Vector3.up, forward) * side;
                // A curved, tapered crest on either side of the path. UVs span the bright ring.
                for (int j = 0; j <= 5; j++)
                {
                    float u = j * .2f;
                    float taper = 4f * u * (1f - u);
                    var center = at - forward * (length * u + age * .14f)
                        + outward * (.12f + spread * (age + u * (1.6f - .6f * u)));
                    var width = outward * ((swim ? .048f : .065f) * taper);
                    int n = _rippleVertices.Count;
                    _rippleVertices.Add(center - width);
                    _rippleVertices.Add(center + width);
                    _rippleUvs.Add(new Vector2(.84f, .5f));
                    _rippleUvs.Add(new Vector2(.98f, .5f));
                    Color32 color = new Color(.67f, .93f, 1f, fade * taper);
                    _rippleColors.Add(color);
                    _rippleColors.Add(color);
                    if (j == 0) continue;
                    _rippleIndices.Add(n - 2); _rippleIndices.Add(n - 1); _rippleIndices.Add(n);
                    _rippleIndices.Add(n); _rippleIndices.Add(n - 1); _rippleIndices.Add(n + 1);
                }
                if (swim || speed < .2f || age >= .65f) continue;
                for (int j = 0; j < 2; j++)
                {
                    float t = age / (.5f + j * .15f);
                    if (t >= 1f) continue;
                    var drop = at + outward * (.14f + t * spread) - forward * (.1f + .21f * j);
                    drop.y += 4f * t * (1f - t) * (.08f + speed * (.21f - j * .08f));
                    var up = Vector3.up * .023f;
                    AddWaterQuad(drop, up + right * .012f, up - right * .012f, fade, false);
                }
            }
        }

        private void AddWaterQuad(Vector3 p, Vector3 x, Vector3 y, float alpha, bool ring)
        {
            int n = _rippleVertices.Count;
            _rippleVertices.Add(p - x - y);
            _rippleVertices.Add(p + x - y);
            _rippleVertices.Add(p + x + y);
            _rippleVertices.Add(p - x + y);
            Color32 tint = new Color(.76f, .94f, 1f, alpha);
            // Sample the bright crest of the ring shader across the entire diamond for a drop.
            for (int i = 0; i < 4; i++)
            {
                _rippleColors.Add(tint);
                _rippleUvs.Add(ring ? new Vector2(i == 1 || i == 2 ? 1 : 0, i >= 2 ? 1 : 0) : new Vector2(.91f, .5f));
            }
            _rippleIndices.Add(n); _rippleIndices.Add(n + 2); _rippleIndices.Add(n + 1);
            _rippleIndices.Add(n); _rippleIndices.Add(n + 3); _rippleIndices.Add(n + 2);
        }
    }
}
