using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Finds the walls that really stand between the camera and Koh, for the see-through in
    /// Shaders/KohWallFade.cginc. Three rays (feet, body, head) go from the camera to Koh against the
    /// colliders of the scenery meshes drawn with a see-through shader; the plane of every face they hit
    /// is sent to the shader, which fades the surfaces lying on those planes (the whole wall row, its top
    /// included) and nothing else. A wall beside Koh is never on a ray, so it never fades.
    /// Scenery meshes without a collider (generated tower walls, town and interior geometry) get one on
    /// the Ignore Raycast layer: the game's own queries use DefaultRaycastLayers, which skip it.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int WallOccluderLayer = 2; // Ignore Raycast
        private const int MaxWallPlanes = 4;
        private static readonly int PropFocusId = Shader.PropertyToID("_TowerPropFocus");
        private static readonly int WallFadeTargetId = Shader.PropertyToID("_KohWallFadeTarget");
        private static readonly int WallPlanesId = Shader.PropertyToID("_KohWallPlanes");
        private static readonly int WallPlaneCountId = Shader.PropertyToID("_KohWallPlaneCount");
        private static readonly int WallPointsId = Shader.PropertyToID("_KohWallPoints");
        private static readonly float[] WallRayHeights = { 0.3f, 0.8f, 1.4f };
        private static readonly HashSet<string> SeeThroughShaders = new()
        {
            "AzureDreams/TownCaptured", "AzureDreams/RetailTowerTile",
            "AzureDreams/RetailTowerTranslucent", "AzureDreams/KohForegroundWall",
        };

        private readonly HashSet<Collider> _wallOccluders = new();
        private readonly Dictionary<Shader, bool> _seeThroughShaderCache = new();
        private readonly Vector4[] _wallPlanes = new Vector4[MaxWallPlanes];
        private readonly Vector4[] _wallPoints = new Vector4[MaxWallPlanes];
        private readonly RaycastHit[] _wallHits = new RaycastHit[16];
        private readonly List<MeshRenderer> _wallRendererScan = new();
        private int _wallOccluderScanCount = -1;
        private Object _wallOccluderScanInterior;
        private Area _wallOccluderScanArea;
        private int _wallOccluderRescan;

        private void UpdateKohWallFade()
        {
            // Off in the town outside (by request); interiors and the tower keep it.
            // Only in the tower: off in the open town and in every interior.
            bool townOutside = _area != Area.Tower;
            if (!_player || !_player.activeInHierarchy || !_gameCamera || townOutside)
            {
                Shader.SetGlobalVector(PropFocusId, Vector4.zero);
                Shader.SetGlobalVector(WallFadeTargetId, Vector4.zero);
                Shader.SetGlobalInt(WallPlaneCountId, 0);
                return;
            }
            EnsureWallOccluders();
            var feet = _player.transform.position - Vector3.up * TownActorFootOffset;
            Shader.SetGlobalVector(PropFocusId, new Vector4(feet.x, feet.y, feet.z, 1));
            var eye = _gameCamera.transform.position;
            int count = 0;
            const int mask = (1 << 0) | (1 << WallOccluderLayer);
            foreach (float height in WallRayHeights)
            {
                var target = feet + Vector3.up * height;
                var ray = target - eye;
                float distance = ray.magnitude - 0.2f; // stop just short of Koh
                if (distance <= 0f) continue;
                int hits = Physics.RaycastNonAlloc(eye, ray / ray.magnitude, _wallHits, distance, mask, QueryTriggerInteraction.Ignore);
                // The floor's blocks count as one surface: only its first face on the ray matters.
                var floor = _managedFloorMesh ? _managedFloorMesh.transform : null;
                float firstFloorHit = float.MaxValue;
                if (floor)
                    for (int i = 0; i < hits; i++)
                        if (_wallHits[i].transform.parent == floor) firstFloorHit = Mathf.Min(firstFloorHit, _wallHits[i].distance);
                for (int i = 0; i < hits && count < MaxWallPlanes; i++)
                {
                    var hit = _wallHits[i];
                    if (floor && hit.distance > firstFloorHit && hit.transform.parent == floor) continue;
                    if (!_wallOccluders.Contains(hit.collider)) continue;
                    var normal = hit.normal;
                    if (normal.y < -0.5f) continue;                 // undersides never hide him
                    if (hit.point.y < feet.y + 0.12f) continue;     // the floor never does either
                    var plane = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, hit.point));
                    if (ContainsWallPlane(plane, count)) continue;
                    _wallPoints[count] = hit.point;
                    _wallPlanes[count++] = plane;
                }
            }
            for (int i = count; i < MaxWallPlanes; i++) _wallPlanes[i] = _wallPoints[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(WallPlanesId, _wallPlanes);
            Shader.SetGlobalVectorArray(WallPointsId, _wallPoints);
            Shader.SetGlobalInt(WallPlaneCountId, count);
            Shader.SetGlobalVector(WallFadeTargetId, new Vector4(feet.x, feet.y, feet.z, count > 0 ? 1f : 0f));
        }

        private bool ContainsWallPlane(Vector4 plane, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var other = _wallPlanes[i];
                if (Vector3.Dot(plane, other) > 0.98f && Mathf.Abs(plane.w - other.w) < 0.05f) return true;
            }
            return false;
        }

        /// <summary>Registers (and if needed creates) colliders for every see-through scenery mesh. Rescanned when the scene content changes.</summary>
        private void EnsureWallOccluders()
        {
            bool changed = _generated.Count != _wallOccluderScanCount || _wallOccluderScanArea != _area ||
                _wallOccluderScanInterior != (Object)_interior || --_wallOccluderRescan <= 0;
            // (The periodic rescan catches scenery that appears without touching _generated.)
            if (!changed) return;
            _wallOccluderScanCount = _generated.Count;
            _wallOccluderScanArea = _area;
            _wallOccluderScanInterior = _interior;
            _wallOccluderRescan = 600;
            _wallOccluders.RemoveWhere(collider => !collider);
            _wallRendererScan.Clear();
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy && UsesSeeThroughShader(renderer))
                    _wallRendererScan.Add(renderer);
            foreach (var renderer in _wallRendererScan)
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                if (renderer.TryGetComponent<MeshCollider>(out var existing) && existing.sharedMesh == filter.sharedMesh)
                {
                    _wallOccluders.Add(existing);
                    continue;
                }
                var child = renderer.transform.Find("See-through occluder");
                if (child && child.TryGetComponent<MeshCollider>(out var made))
                {
                    if (made.sharedMesh != filter.sharedMesh) made.sharedMesh = filter.sharedMesh;
                    _wallOccluders.Add(made);
                    continue;
                }
                // Only readable meshes can be cooked at runtime (meshes built by the game always are).
                if (!filter.sharedMesh.isReadable) continue;
                var occluder = new GameObject("See-through occluder") { layer = WallOccluderLayer };
                occluder.transform.SetParent(renderer.transform, false);
                var collider = occluder.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                _wallOccluders.Add(collider);
            }
        }

        private bool UsesSeeThroughShader(Renderer renderer)
        {
            var material = renderer.sharedMaterial;
            var shader = material ? material.shader : null;
            if (!shader) return false;
            if (!_seeThroughShaderCache.TryGetValue(shader, out bool uses))
                _seeThroughShaderCache[shader] = uses = SeeThroughShaders.Contains(shader.name);
            return uses;
        }
    }
}
