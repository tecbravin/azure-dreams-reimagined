using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Mesh _wallMesh;
        private Material _elementalWallMaterial;
        private MaterialPropertyBlock _wallProperties;
        private static readonly int WallTint = Shader.PropertyToID("_Tint");
        private static readonly int WallPhase = Shader.PropertyToID("_Phase");
        private static readonly int WallHD = Shader.PropertyToID("_HD");

        // Reference: dungeon/effect/sprite/draw_shaded_textured_cylinder.c (16 quads)
        // and motion/draw_cylindrical.c (radii 0x20 and 0x18). Wall assignment,
        // world scale, surface pattern and timings are presentation choices.
        private static Mesh BuildWallMesh()
        {
            const int sides = 16;
            var vertices = new Vector3[4 * (sides + 1)];
            var uv = new Vector3[vertices.Length];
            var indices = new int[12 * sides];
            for (int layer = 0; layer < 2; layer++)
            for (int n = 0; n <= sides; n++)
            {
                float u = n / (float)sides;
                float angle = u * Mathf.PI * 2f;
                int v = (layer * (sides + 1) + n) * 2;
                vertices[v] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (layer == 0 ? 1f : .75f);
                vertices[v + 1] = vertices[v] + Vector3.up;
                uv[v] = new Vector3(u, 0, layer);
                uv[v + 1] = new Vector3(u, 1, layer);
                if (n == sides) continue;
                int j = (layer * sides + n) * 6;
                indices[j] = v; indices[j + 1] = v + 1; indices[j + 2] = v + 2;
                indices[j + 3] = v + 2; indices[j + 4] = v + 1; indices[j + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Wall layers", vertices = vertices, triangles = indices };
            mesh.SetUVs(0, uv);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private bool PresentWall(SpellCue cue, float phase)
        {
            if (!cue.Wall)
            {
                if (!_elementalWallMaterial)
                {
                    var shader = AssetMode.Load<Shader>("Shaders/ElementalWall");
                    if (!shader || !shader.isSupported) return false;
                    _elementalWallMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                    _wallProperties = new MaterialPropertyBlock();
                }
                if (!_wallMesh) _wallMesh = BuildWallMesh();
                var go = new GameObject("Elemental Wall");
                go.transform.SetParent(transform, false);
                go.transform.position = cue.To - Vector3.up * .27f;
                go.AddComponent<MeshFilter>().sharedMesh = _wallMesh;
                cue.Wall = go.AddComponent<MeshRenderer>();
                cue.Wall.sharedMaterial = _elementalWallMaterial;
                cue.Wall.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cue.Wall.receiveShadows = false;
                cue.Wall.sortingOrder = 4;
                _generated.Add(go);
                if (cue.Orb) RemoveGenerated(cue.Orb.gameObject);
                cue.Orb = null;
            }

            // draw_concentric_effect_layers.c grows both dimensions with sine.
            // draw_double_cylinder_effect.c contracts the radius at full height.
            float rise = Mathf.Sin(Mathf.Clamp01(phase / .42f) * Mathf.PI * .5f);
            float close = Mathf.Sin(Mathf.Clamp01((1f - phase) / .34f) * Mathf.PI * .5f);
            float radius = .53f * Mathf.Max(.02f, rise * close);
            cue.Wall.transform.localScale = new Vector3(radius, Mathf.Max(.02f, rise) * 1.24f, radius);
            _wallProperties.SetColor(WallTint, cue.Color);
            _wallProperties.SetFloat(WallPhase, phase);
            _wallProperties.SetFloat(WallHD, AssetMode.IsReimagined ? 1f : 0f);
            cue.Wall.SetPropertyBlock(_wallProperties);
            return true;
        }
    }
}
