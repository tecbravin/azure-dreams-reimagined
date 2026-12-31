using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Soft rising steam: a few camera-facing puffs in one mesh, each one born at a new random spot, growing,
    /// swaying and fading as it climbs (Shaders/Steam). A remake addition, used by the bath and the served meal.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class SteamPlume : MonoBehaviour
    {
        internal struct Settings
        {
            public int Puffs;
            public Vector3 Spread;          // half extents of the area the puffs are born in
            public float Rise, Life;        // world units climbed during one life in seconds
            public float StartSize, EndSize;
            public float Opacity, Sway;
            public Color32 Tint;            // left empty: white vapour
        }

        private static Shader _sharedShader;
        private static Material _sharedMaterial, _sharedOverTopMaterial;

        internal static void ReleaseSharedResources()
        {
            if (_sharedMaterial) { Destroy(_sharedMaterial); _sharedMaterial = null; }
            if (_sharedOverTopMaterial) { Destroy(_sharedOverTopMaterial); _sharedOverTopMaterial = null; }
        }

        private Settings _settings;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Material _material;
        private Vector3[] _vertices;
        private Color32[] _colours;
        private Vector2[] _seeds;
        private struct Puff
        {
            public int Life;
            public Vector3 Origin;
            public float Phase, Speed, Scale, Seed;
        }

        private Puff[] _puffs;
        private float _started;
        internal float Strength = 1f;       // fades the whole plume

        /// <param name="overTop">Draw over everything (the bath room is painted without a depth buffer).</param>
        internal static SteamPlume Create(string name, Transform parent, Vector3 position, Settings settings,
            bool overTop = false, int sortingOrder = 0)
        {
            if (!TowerGameController.ParticlesEnabled) return null; // "Particles" graphics option off
            if (!_sharedShader) _sharedShader = Resources.Load<Shader>("Shaders/Steam");
            if (!_sharedShader) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(position, Quaternion.identity);
            var plume = holder.AddComponent<SteamPlume>();
            plume.Build(_sharedShader, settings, overTop, sortingOrder);
            return plume;
        }

        private static Material SharedMaterial(Shader shader, bool overTop)
        {
            ref Material slot = ref (overTop ? ref _sharedOverTopMaterial : ref _sharedMaterial);
            if (!slot)
            {
                slot = new Material(shader)
                {
                    name = overTop ? "Steam over-top (runtime)" : "Steam (runtime)",
                    hideFlags = HideFlags.DontSave
                };
                slot.SetFloat("_ZTest", (float)(overTop
                    ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
                slot.renderQueue = overTop ? 3150 : 3050;
            }
            return slot;
        }

        private void Build(Shader shader, Settings settings, bool overTop, int sortingOrder)
        {
            _settings = settings;
            if (_settings.Tint.a == 0) _settings.Tint = new Color32(244, 247, 250, 255);
            _started = Time.unscaledTime;
            _material = SharedMaterial(shader, overTop);

            int puffs = MobileProfile.Active ? Mathf.Max(4, Mathf.RoundToInt(settings.Puffs * 0.65f)) : settings.Puffs;
            _settings.Puffs = puffs;
            _puffs = new Puff[puffs];
            _vertices = new Vector3[puffs * 4];
            _colours = new Color32[puffs * 4];
            _seeds = new Vector2[puffs * 4];
            var uv = new Vector2[puffs * 4];
            var triangles = new int[puffs * 6];
            for (int i = 0; i < puffs; i++)
            {
                _puffs[i].Life = int.MinValue;
                int v = i * 4, t = i * 6;
                uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(1f, 0f);
                uv[v + 2] = new Vector2(0f, 1f); uv[v + 3] = new Vector2(1f, 1f);
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            _mesh = new Mesh { name = "Steam puffs" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.uv = uv;
            _mesh.triangles = triangles;
            float reach = _settings.Rise * 1.5f + _settings.EndSize + _settings.Spread.magnitude;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 2f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var view = gameObject.AddComponent<MeshRenderer>();
            _renderer = view;
            view.sharedMaterial = _material;
            view.sortingOrder = sortingOrder;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
        }

        private static float Random01(int puff, int life, int channel) =>
            Mathf.Repeat(Mathf.Sin(puff * 12.9898f + life * 78.233f + channel * 37.719f) * 43758.5453f, 1f);

        private void LateUpdate()
        {
            bool visible = Strength > 0.001f;
            if (_renderer && _renderer.enabled != visible) _renderer.enabled = visible;
            if (!visible || (_renderer && !_renderer.isVisible)) return;
            var view = Rendering.ActorVisualBudget.Camera;
            if (!view || !_mesh) return;
            Vector3 right = view.transform.right, up = view.transform.up;
            UpdatePuffs(Time.unscaledTime - _started, right, up);
        }

        private void UpdatePuffs(float time, Vector3 right, Vector3 up)
        {
            for (int i = 0; i < _settings.Puffs; i++)
            {
                // The puffs are spread evenly over one life, so the plume is already full when it appears.
                float cycle = time / _settings.Life + (i + 0.5f) / _settings.Puffs;
                int life = Mathf.FloorToInt(cycle);
                float age = cycle - life;
                ref Puff puff = ref _puffs[i];
                if (puff.Life != life)
                {
                    puff.Life = life;
                    var spread = _settings.Spread;
                    puff.Origin = new Vector3(
                        (Random01(i, life, 0) * 2f - 1f) * spread.x,
                        (Random01(i, life, 1) * 2f - 1f) * spread.y,
                        (Random01(i, life, 2) * 2f - 1f) * spread.z);
                    puff.Phase = Random01(i, life, 3) * 6.2832f;
                    puff.Speed = 0.75f + 0.5f * Random01(i, life, 4);
                    puff.Scale = 0.8f + 0.4f * Random01(i, life, 5);
                    puff.Seed = Random01(i, life, 6);
                }
                var centre = puff.Origin;
                float climb = _settings.Rise * age * puff.Speed;
                centre.y += climb;
                centre += right * (Mathf.Sin(puff.Phase + age * 4.2f) * _settings.Sway * age);
                float half = 0.5f * Mathf.Lerp(_settings.StartSize, _settings.EndSize, age) *
                    puff.Scale;
                float alpha = Strength * _settings.Opacity * Mathf.SmoothStep(0f, 1f, age / 0.25f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (age - 0.4f) / 0.6f));
                var colour = new Color32(_settings.Tint.r, _settings.Tint.g, _settings.Tint.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                var seed = new Vector2(puff.Seed, age);
                // A little taller than wide, which reads as rising vapour.
                Vector3 side = right * half, lift = up * (half * 1.15f);
                int v = i * 4;
                _vertices[v] = centre - side - lift; _vertices[v + 1] = centre + side - lift;
                _vertices[v + 2] = centre - side + lift; _vertices[v + 3] = centre + side + lift;
                for (int k = 0; k < 4; k++) { _colours[v + k] = colour; _seeds[v + k] = seed; }
            }
            const UnityEngine.Rendering.MeshUpdateFlags flags =
                UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds |
                UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices |
                UnityEngine.Rendering.MeshUpdateFlags.DontNotifyMeshUsers;
            _mesh.SetVertices(_vertices, 0, _vertices.Length, flags);
            _mesh.SetColors(_colours, 0, _colours.Length, flags);
            _mesh.SetUVs(1, _seeds, 0, _seeds.Length, flags);
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
