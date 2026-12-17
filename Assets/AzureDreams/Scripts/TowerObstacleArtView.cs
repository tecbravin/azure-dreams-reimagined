using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Redesigned-only faceted geometry for the existing rock/ice fallbacks.</summary>
    public sealed class TowerObstacleArtView : MonoBehaviour
    {
        private MeshFilter _filter;
        private Renderer _renderer;
        private Mesh _originalMesh, _hdMesh;
        private Material _originalMaterial, _hdMaterial;
        private MaterialPropertyBlock _originalProperties;
        private bool _ice, _heat;
        private float _groundOffset;

        public void Initialize(bool ice, float groundOffset = 0f, bool heat = false)
        {
            if (_filter) return;
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<Renderer>();
            if (!_filter || !_renderer) return;
            _ice = ice;
            _heat = heat; // Volcano's retail rock is glowing lava
            _groundOffset = groundOffset;
            _originalMesh = _filter.sharedMesh;
            _originalMaterial = _renderer.sharedMaterial;
            _originalProperties = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_originalProperties);
            RefreshStyle();
        }

        private void OnEnable()
        {
            AssetMode.Changed += RefreshStyle;
            RefreshStyle();
        }
        private void OnDisable()
        {
            AssetMode.Changed -= RefreshStyle;
            RestoreOriginal();
        }

        private void RestoreOriginal()
        {
            if (!_filter || !_renderer) return;
            _filter.sharedMesh = _originalMesh;
            _renderer.sharedMaterial = _originalMaterial;
            _renderer.SetPropertyBlock(_originalProperties);
        }

        private void RefreshStyle()
        {
            if (!_filter || !_renderer) return;
            if (AssetMode.IsReimagined && !_hdMaterial)
            {
                var texture = AssetMode.Load<Texture2D>("Tower/Obstacles/" + (_ice ? "Ice" : "Rock"));
                var shader = AssetMode.Load<Shader>("Shaders/TowerObstacleSurface");
                if (texture && shader)
                {
                    _hdMesh = BuildMesh(_ice);
                    if (_groundOffset != 0f)
                    {
                        var vertices = _hdMesh.vertices;
                        var correction = transform.InverseTransformVector(Vector3.up * _groundOffset);
                        for (int i = 0; i < vertices.Length; i++) vertices[i] += correction;
                        _hdMesh.vertices = vertices;
                        _hdMesh.RecalculateBounds();
                    }
                    _hdMaterial = new Material(shader) { name = _ice ? "HD ice wall" : "HD rock", mainTexture = texture };
                    _hdMaterial.SetFloat("_Ice", _ice ? 1f : 0f);
                    _hdMaterial.SetFloat("_Heat", _heat ? 1f : 0f);
                }
            }
            bool hd = AssetMode.IsReimagined && _hdMaterial;
            _filter.sharedMesh = hd ? _hdMesh : _originalMesh;
            _renderer.sharedMaterial = hd ? _hdMaterial : _originalMaterial;
            _renderer.SetPropertyBlock(hd ? null : _originalProperties);
        }

        private static Mesh BuildMesh(bool ice)
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            if (ice)
            {
                // Glacier rolls a boulder: taper both caps instead of a flat-sided wall column.
                const int sides = 10;
                float[] heights = { -.5f, -.32f, .10f, .36f, .5f };
                float[] radii = { .29f, .49f, .5f, .36f, .14f };
                for (int layer = 0; layer < heights.Length; layer++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    float r = radii[layer] * (1f + .05f * Mathf.Sin(i * 2.3f + layer));
                    points.Add(new Vector3(Mathf.Cos(angle) * r, heights[layer], Mathf.Sin(angle) * r));
                }
                for (int layer = 0; layer < heights.Length - 1; layer++)
                for (int i = 0; i < sides; i++)
                {
                    int a = layer * sides + i, b = layer * sides + (i + 1) % sides;
                    faces.AddRange(new[] { a, a+sides, b+sides, a, b+sides, b });
                }
                int top = (heights.Length - 1) * sides;
                for (int i = 1; i < sides - 1; i++)
                    faces.AddRange(new[] { top, top+i+1, top+i, 0, i, i+1 });
            }
            else
            {
                float t = (1f + Mathf.Sqrt(5f)) * .5f;
                points.AddRange(new[] { new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
                    new Vector3(0,-1,t), new Vector3(0,1,t), new Vector3(0,-1,-t), new Vector3(0,1,-t),
                    new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1) });
                faces.AddRange(new[] { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                    1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                    3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                    4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 });
                for (int i = 0; i < points.Count; i++)
                {
                    var v = points[i].normalized;
                    points[i] = v * (1f + .10f * Mathf.Sin(v.x*8f + v.y*5f + v.z*3f));
                }
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var v in points) bounds.Encapsulate(v);
                for (int i = 0; i < points.Count; i++)
                {
                    var v = points[i] - bounds.min;
                    points[i] = new Vector3(v.x/bounds.size.x-.5f, v.y/bounds.size.y-.5f, v.z/bounds.size.z-.5f);
                }
            }
            // Independent face normals and planar UVs keep facets readable at game scale.
            var vertices = new Vector3[faces.Count];
            var uv = new Vector2[faces.Count];
            var triangles = new int[faces.Count];
            for (int i = 0; i < faces.Count; i += 3)
            {
                var normal = Vector3.Cross(points[faces[i+1]] - points[faces[i]], points[faces[i+2]] - points[faces[i]]).normalized;
                bool x = Mathf.Abs(normal.x) > Mathf.Abs(normal.y) && Mathf.Abs(normal.x) > Mathf.Abs(normal.z);
                bool y = !x && Mathf.Abs(normal.y) > Mathf.Abs(normal.z);
                for (int c = 0; c < 3; c++)
                {
                    var v = points[faces[i+c]];
                    vertices[i+c] = v;
                    uv[i+c] = x ? new Vector2(v.z+.5f,v.y+.5f) : y ? new Vector2(v.x+.5f,v.z+.5f) : new Vector2(v.x+.5f,v.y+.5f);
                    triangles[i+c] = i+c;
                }
            }
            var mesh = new Mesh { name = ice ? "HD beveled ice wall" : "HD faceted boulder", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            RestoreOriginal();
            if (Application.isPlaying)
            {
                if (_hdMaterial) Destroy(_hdMaterial);
                if (_hdMesh) Destroy(_hdMesh);
            }
            else
            {
                if (_hdMaterial) DestroyImmediate(_hdMaterial);
                if (_hdMesh) DestroyImmediate(_hdMesh);
            }
        }
    }
}
