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
        }

        private Settings _settings;
        private Mesh _mesh;
        private Material _material;
        private Vector3[] _vertices;
        private Color32[] _colours;
        private Vector2[] _seeds;
        private float _started;

        /// <param name="overTop">Draw over everything (the bath room is painted without a depth buffer).</param>
        internal static SteamPlume Create(string name, Transform parent, Vector3 position, Settings settings,
            bool overTop = false, int sortingOrder = 0)
        {
            if (!TowerGameController.ParticlesEnabled) return null; // "Particles" graphics option off
            var shader = Resources.Load<Shader>("Shaders/Steam");
            if (!shader) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(position, Quaternion.identity);
            var plume = holder.AddComponent<SteamPlume>();
            plume.Build(shader, settings, overTop, sortingOrder);
            return plume;
        }

        private void Build(Shader shader, Settings settings, bool overTop, int sortingOrder)
        {
            _settings = settings;
            _started = Time.unscaledTime;
            _material = new Material(shader) { name = "Steam (runtime)" };
            _material.SetFloat("_ZTest", (float)(overTop
                ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
            _material.renderQueue = overTop ? 3150 : 3050;

            int puffs = settings.Puffs;
            _vertices = new Vector3[puffs * 4];
            _colours = new Color32[puffs * 4];
            _seeds = new Vector2[puffs * 4];
            var uv = new Vector2[puffs * 4];
            var triangles = new int[puffs * 6];
            for (int i = 0; i < puffs; i++)
            {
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
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = _material;
            view.sortingOrder = sortingOrder;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
        }

        private static float Random01(int puff, int life, int channel) =>
            Mathf.Repeat(Mathf.Sin(puff * 12.9898f + life * 78.233f + channel * 37.719f) * 43758.5453f, 1f);

        private void LateUpdate()
        {
            var view = Camera.main;
            if (!view || !_mesh) return;
            Vector3 right = view.transform.right, up = view.transform.up;
            float time = Time.unscaledTime - _started;
            for (int i = 0; i < _settings.Puffs; i++)
            {
                // The puffs are spread evenly over one life, so the plume is already full when it appears.
                float cycle = time / _settings.Life + (i + 0.5f) / _settings.Puffs;
                int life = Mathf.FloorToInt(cycle);
                float age = cycle - life;
                var spread = _settings.Spread;
                var centre = new Vector3(
                    (Random01(i, life, 0) * 2f - 1f) * spread.x,
                    (Random01(i, life, 1) * 2f - 1f) * spread.y,
                    (Random01(i, life, 2) * 2f - 1f) * spread.z);
                float phase = Random01(i, life, 3) * 6.2832f;
                float climb = _settings.Rise * age * (0.75f + 0.5f * Random01(i, life, 4));
                centre.y += climb;
                centre += right * (Mathf.Sin(phase + age * 4.2f) * _settings.Sway * age);
                float half = 0.5f * Mathf.Lerp(_settings.StartSize, _settings.EndSize, age) *
                    (0.8f + 0.4f * Random01(i, life, 5));
                float alpha = _settings.Opacity * Mathf.SmoothStep(0f, 1f, age / 0.25f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (age - 0.4f) / 0.6f));
                var colour = new Color32(244, 247, 250, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                var seed = new Vector2(Random01(i, life, 6), age);
                // A little taller than wide, which reads as rising vapour.
                Vector3 side = right * half, lift = up * (half * 1.15f);
                int v = i * 4;
                _vertices[v] = centre - side - lift; _vertices[v + 1] = centre + side - lift;
                _vertices[v + 2] = centre - side + lift; _vertices[v + 3] = centre + side + lift;
                for (int k = 0; k < 4; k++) { _colours[v + k] = colour; _seeds[v + k] = seed; }
            }
            _mesh.vertices = _vertices;
            _mesh.colors32 = _colours;
            _mesh.uv2 = _seeds;
            float reach = _settings.Rise * 1.5f + _settings.EndSize + _settings.Spread.magnitude;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 2f));
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_material) Destroy(_material);
        }
    }
}
