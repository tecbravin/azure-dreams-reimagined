using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Presents the Monster Hut's stored-familiar aura. Classic reconstructs the
    /// town overlay's shaded rings. The link to the Hut callback remains inferred.
    /// </summary>
    public sealed class StoredFamiliarAura : MonoBehaviour
    {
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Mesh _classicMesh;

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() => AssetMode.Changed -= Refresh;

        public void Configure()
        {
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
                _classicMesh = BuildClassicRing();
            }
            Refresh();
        }

        private static Mesh BuildClassicRing()
        {
            // Native town/map/queue_adjacent_shaded_quads.c draws two G4 strips
            // through three projected levels. Ring radius, height and 16 sides
            // are inferred for the Hut pad; the native callback link is unverified.
            const int segments = 16;
            var vertices = new Vector3[(segments + 1) * 3];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 12];
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                for (int row = 0; row < 3; row++)
                {
                    int index = i * 3 + row;
                    vertices[index] = radial + Vector3.up * (row * 1.25f);
                    uv[index] = new Vector2((float)i / segments, row * .5f);
                }
                if (i == segments) continue;
                for (int row = 0; row < 2; row++)
                {
                    int t = i * 12 + row * 6, v = i * 3 + row;
                    triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+3;
                    triangles[t+3] = v+3; triangles[t+4] = v+1; triangles[t+5] = v+4;
                }
            }
            var mesh = new Mesh { name = "Stored familiar classic shaded rings" };
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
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
            var filter = _renderer.GetComponent<MeshFilter>();
            if (filter) filter.sharedMesh = AssetMode.IsReimagined ? _mesh : _classicMesh;
            _renderer.enabled = material;
            _renderer.sortingOrder = AssetMode.IsReimagined ? 0 : -2;
        }

        private void OnDestroy()
        {
            if (_renderer && _renderer.gameObject != gameObject)
            {
                if (Application.isPlaying) Destroy(_renderer.gameObject); else DestroyImmediate(_renderer.gameObject);
            }
            if (!_mesh) return;
            if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
            if (_classicMesh)
            {
                if (Application.isPlaying) Destroy(_classicMesh); else DestroyImmediate(_classicMesh);
            }
        }
    }
}
