using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Tells whether any water surface is in the camera's view. Foam and refraction make URP copy the whole
    /// supersampled depth and colour buffers; that used to happen every frame, in every room and floor.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float WaterViewCell = 16f;
        private readonly List<Bounds> _waterBounds = new();
        private readonly Dictionary<Vector2Int, Bounds> _waterCells = new();
        private readonly List<Material> _waterMaterials = new();
        private readonly Plane[] _waterPlanes = new Plane[6];
        private readonly List<WaterSurface> _viewSurfaces = new(), _viewScanned = new();
        private readonly List<Renderer> _viewRenderers = new();
        private int _waterScanCount = -1, _waterScanFloor, _waterRescan;
        private Area _waterScanArea;
        private Object _waterScanInterior;

        private bool WaterInView()
        {
            if (!_gameCamera) return true;
            // Same triggers as the light pools, plus a slow rescan for surfaces that appear without any of them.
            if (_generated.Count != _waterScanCount || _waterScanArea != _area || _waterScanFloor != _floor ||
                _waterScanInterior != (Object)_interior || --_waterRescan <= 0) ScanWaterSurfaces();
            if (_waterBounds.Count == 0) return false;
            var planes = Rendering.ActorVisualBudget.GetFrustumPlanes(_gameCamera, _waterPlanes);
            for (int i = 0; i < _waterBounds.Count; i++)
                if (GeometryUtility.TestPlanesAABB(planes, _waterBounds[i])) return true;
            return false;
        }

        private void ScanWaterSurfaces()
        {
            _waterScanCount = _generated.Count;
            _waterScanArea = _area;
            _waterScanFloor = _floor;
            _waterScanInterior = _interior;
            _waterRescan = 1200;
            _viewSurfaces.Clear();
            _viewRenderers.Clear();
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                renderer.GetSharedMaterials(_waterMaterials);
                Mesh mesh = null;
                for (int i = 0; i < _waterMaterials.Count; i++)
                {
                    if (!IsWaterMaterial(_waterMaterials[i])) continue;
                    if (!mesh) mesh = renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    _viewSurfaces.Add(new WaterSurface(mesh, i, renderer.transform.localToWorldMatrix));
                    _viewRenderers.Add(renderer);
                }
            }
            _waterMaterials.Clear();
            if (!SameWater(_viewSurfaces, _viewScanned))
            {
                _waterBounds.Clear();
                for (int i = 0; i < _viewSurfaces.Count; i++)
                    AddWaterBounds(_viewRenderers[i], _viewSurfaces[i].Mesh, _viewSurfaces[i].Submesh);
            }
            _viewRenderers.Clear();
        }

        private static Shader s_townWaterShader, s_poolBasinShader;

        private static bool IsWaterMaterial(Material material)
        {
            if (!material) return false;
            var shader = material.shader;
            // Compared by reference: Shader.name allocates a string for every material of the town.
            if (!s_townWaterShader) s_townWaterShader = Shader.Find("AzureDreams/TownWater");
            if (!s_poolBasinShader) s_poolBasinShader = Shader.Find("AzureDreams/PoolBasin");
            return shader && (shader == s_townWaterShader || shader == s_poolBasinShader ||
                material.HasProperty(IsWaterId) && material.GetFloat(IsWaterId) > 0.5f);
        }

        private static readonly int IsWaterId = Shader.PropertyToID("_IsWater");

        // The river is one surface that crosses the whole town: its triangles are grouped in areas.
        private void AddWaterBounds(Renderer renderer, Mesh mesh, int submesh)
        {
            if (!mesh || !mesh.isReadable || submesh >= mesh.subMeshCount)
            {
                _waterBounds.Add(renderer.bounds);
                return;
            }
            var vertices = TownMeshScratch.Vertices(mesh);
            var triangles = TownMeshScratch.Triangles(mesh, submesh);
            var matrix = renderer.transform.localToWorldMatrix;
            _waterCells.Clear();
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                Vector3 a = matrix.MultiplyPoint3x4(vertices[triangles[i]]), b = matrix.MultiplyPoint3x4(vertices[triangles[i + 1]]),
                    c = matrix.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                var cell = new Vector2Int(Mathf.FloorToInt((a.x + b.x + c.x) / (3f * WaterViewCell)),
                    Mathf.FloorToInt((a.z + b.z + c.z) / (3f * WaterViewCell)));
                if (!_waterCells.TryGetValue(cell, out var bounds)) bounds = new Bounds(a, Vector3.zero);
                bounds.Encapsulate(a);
                bounds.Encapsulate(b);
                bounds.Encapsulate(c);
                _waterCells[cell] = bounds;
            }
            foreach (var bounds in _waterCells.Values)
            {
                var wide = bounds;
                wide.Expand(2f); // animated surfaces (the fountain's jet widens in its vertex shader)
                _waterBounds.Add(wide);
            }
        }
    }
}
