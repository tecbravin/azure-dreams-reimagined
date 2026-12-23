using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The captured town is one mesh with over a hundred surfaces, so Unity drew all of them from anywhere in the city.
    /// The renderer stays in place, silenced, as the owner of the mesh, materials and property blocks that the rest of
    /// the town code edits; only the surfaces inside the camera's view are submitted.
    /// </summary>
    [DefaultExecutionOrder(20000)] // after the camera (and its mirrored projection) is final for the frame
    internal sealed class TownSurfaceCulling : MonoBehaviour
    {
        private const int MinimumSurfaces = 16;
        private const float Padding = 1.5f; // water and the fountain jet move their vertices

        private sealed class Surfaces
        {
            internal MeshRenderer Renderer;
            internal MeshFilter Filter;
            internal Mesh Mesh;
            internal Bounds[] World;
            internal Bounds Whole;
        }

        private readonly List<Surfaces> _surfaces = new();
        private readonly List<Material> _materials = new();
        private readonly Plane[] _planes = new Plane[6];
        private MaterialPropertyBlock _block;
        private Camera _camera;
        private bool _stale;

        internal static int DrawnSurfaces { get; private set; }

        internal void Configure(Camera camera)
        {
            _camera = camera;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
                if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh && filter.sharedMesh.isReadable &&
                    filter.sharedMesh.subMeshCount >= MinimumSurfaces)
                    _surfaces.Add(new Surfaces { Renderer = renderer, Filter = filter });
            _stale = true;
            if (isActiveAndEnabled) Silence(true);
        }

        private void OnEnable()
        {
            AssetMode.Changed += MarkStale;
            Silence(true);
        }

        private void OnDisable()
        {
            AssetMode.Changed -= MarkStale;
            Silence(false);
        }

        private void MarkStale() => _stale = true; // the bridges move faces between surfaces when the style changes

        private void Silence(bool silent)
        {
            foreach (var surface in _surfaces) if (surface.Renderer) surface.Renderer.forceRenderingOff = silent;
        }

        private static void Measure(Surfaces surface)
        {
            var mesh = surface.Mesh = surface.Filter.sharedMesh;
            var matrix = surface.Renderer.localToWorldMatrix;
            var vertices = TownMeshScratch.Vertices(mesh);
            surface.Whole = surface.Renderer.bounds;
            surface.World = new Bounds[mesh.subMeshCount];
            for (int sub = 0; sub < surface.World.Length; sub++)
            {
                var triangles = TownMeshScratch.Triangles(mesh, sub);
                if (triangles.Count == 0) continue; // size zero: nothing to draw
                Vector3 min = vertices[triangles[0]], max = min;
                for (int i = 1; i < triangles.Count; i++)
                {
                    var vertex = vertices[triangles[i]];
                    min = Vector3.Min(min, vertex);
                    max = Vector3.Max(max, vertex);
                }
                // The town is scaled and mirrored but never rotated, so two corners are enough.
                var bounds = new Bounds(matrix.MultiplyPoint3x4(min), Vector3.zero);
                bounds.Encapsulate(matrix.MultiplyPoint3x4(max));
                bounds.Expand(Padding * 2f);
                surface.World[sub] = bounds;
            }
        }

        private void LateUpdate()
        {
            var camera = _camera ? _camera : _camera = Camera.main;
            if (camera) Submit(camera);
        }

        /// <param name="onlyFor">Previews: keep the submission to this camera. In the game every camera may show it.</param>
        internal void Submit(Camera camera, Camera onlyFor = null)
        {
            GeometryUtility.CalculateFrustumPlanes(camera.projectionMatrix * camera.worldToCameraMatrix, _planes);
            _block ??= new MaterialPropertyBlock();
            int drawn = 0;
            foreach (var surface in _surfaces)
            {
                var renderer = surface.Renderer;
                if (!renderer || !renderer.enabled || !surface.Filter.sharedMesh) continue;
                if (_stale || surface.Mesh != surface.Filter.sharedMesh) Measure(surface);
                renderer.GetSharedMaterials(_materials);
                var matrix = renderer.localToWorldMatrix;
                int count = Mathf.Min(_materials.Count, surface.World.Length);
                bool blocks = renderer.HasPropertyBlock();
                for (int sub = 0; sub < count; sub++)
                {
                    if (!_materials[sub] || surface.World[sub].size == Vector3.zero ||
                        !GeometryUtility.TestPlanesAABB(_planes, surface.World[sub])) continue;
                    var parameters = new RenderParams(_materials[sub])
                    {
                        camera = onlyFor, layer = renderer.gameObject.layer, renderingLayerMask = renderer.renderingLayerMask,
                        shadowCastingMode = renderer.shadowCastingMode, receiveShadows = renderer.receiveShadows,
                        worldBounds = surface.Whole // same sorting distance as the single renderer
                    };
                    if (blocks)
                    {
                        renderer.GetPropertyBlock(_block, sub);
                        if (_block.isEmpty) renderer.GetPropertyBlock(_block);
                        if (!_block.isEmpty) parameters.matProps = _block;
                    }
                    Graphics.RenderMesh(parameters, surface.Mesh, sub, matrix);
                    drawn++;
                }
            }
            _stale = false;
            DrawnSurfaces = drawn;
        }
    }
}
