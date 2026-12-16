using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Presents the Monster Hut's stored-familiar aura. The Classic material is a visual
    /// reconstruction from the owner's original-game capture; no native effect resource
    /// or palette pointer has been authenticated yet.
    /// </summary>
    public sealed class StoredFamiliarAura : MonoBehaviour
    {
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private SpriteRenderer _classic;

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() => AssetMode.Changed -= Refresh;

        public void Configure(SpriteRenderer classic)
        {
            _classic = classic;
            if (!_renderer)
            {
                // Keep HD geometry in a separate world-aligned child: actor sprites can tilt/rotate.
                var column = new GameObject("HD floor-anchored aura");
                column.transform.SetParent(transform, false);
                _renderer = column.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                var filter = column.AddComponent<MeshFilter>();
                const int segments = 48;
                var vertices = new Vector3[(segments + 1) * 2];
                var uv = new Vector2[vertices.Length];
                var triangles = new int[segments * 6];
                // Shape/size inferred from supplied screenshot: straight column around one pad.
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    // The pale pad spans two floor tiles, centred on the stored familiar.
                    var point = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    vertices[i * 2] = point;
                    vertices[i * 2 + 1] = point + Vector3.up * 2.5f;
                    uv[i * 2] = new Vector2((float)i / segments, 0);
                    uv[i * 2 + 1] = new Vector2((float)i / segments, 1);
                    if (i == segments) continue;
                    int t = i * 6, v = i * 2;
                    triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                    triangles[t+3] = v+2; triangles[t+4] = v+1; triangles[t+5] = v+3;
                }
                _mesh = new Mesh { name = "Stored familiar aura cylinder" };
                _mesh.vertices = vertices; _mesh.uv = uv; _mesh.triangles = triangles;
                _mesh.RecalculateBounds();
                filter.sharedMesh = _mesh;
            }
            Refresh();
        }

        public void AnchorAt(Vector3 floorPosition)
        {
            if (!_renderer) return;
            _renderer.transform.SetParent(transform.parent.parent, true);
            _renderer.transform.SetPositionAndRotation(floorPosition, Quaternion.identity);
            _renderer.transform.localScale = Vector3.one;
        }

        private void Refresh()
        {
            if (!_renderer) return;
            var material = AssetMode.Load<Material>(AssetMode.IsReimagined
                ? "Town/MonsterHut/Aura"
                : "Town/MonsterHut/AuraClassic");
            _renderer.sharedMaterial = material;
            _renderer.enabled = material;
            if (_classic) _classic.enabled = !material;
        }

        private void OnDestroy()
        {
            if (_renderer && _renderer.gameObject != gameObject)
            {
                if (Application.isPlaying) Destroy(_renderer.gameObject); else DestroyImmediate(_renderer.gameObject);
            }
            if (!_mesh) return;
            if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
        }
    }
}
