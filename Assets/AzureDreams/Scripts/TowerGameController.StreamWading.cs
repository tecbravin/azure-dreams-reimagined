using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The town stream reads as deeper water: walking through it, Koh sinks to the knee and the part of him
    /// below the surface is hidden (ActorSpriteDepth water clip). The water surface comes from the town
    /// meshes drawn with the TownWater shader (the fountain's crystal water is left out). Bridges and the
    /// stepping stones keep him on top. Visual only: the walkable ground does not change.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float StreamWadeDepth = 0.32f;
        private readonly Dictionary<int, float> _townWaterSurface = new();
        private int _townWaterScanCount = -1;
        private float _wadeDepth;
        private bool _wasWading;
        private float _lastWaterWalkCycle, _waterStepDistance;
        private const float WaterStride = .7f;
        private AudioClip _townSplashClip;

        private void UpdateStreamWading()
        {
            bool outdoors = _area == Area.Town && !_interior && _player && _kohSprite;
            if (outdoors && _townWaterScanCount != _generated.Count) ScanTownWater();
            float target = 0f, surface = float.NaN;
            if (outdoors && _townJumpHeight <= 0f)
            {
                var p = _player.transform.position;
                int key = Mathf.RoundToInt(p.z) * RetailTownSize + Mathf.RoundToInt(p.x);
                float feet = p.y - TownActorFootOffset;
                float fountain = FountainWaterSurface(p);
                if (!float.IsNegativeInfinity(fountain) && fountain >= feet)
                    surface = fountain; // the basin floor is already knee-deep (Fountain.cs): only hide the legs
                else if (_townWaterSurface.TryGetValue(key, out float water) && water >= feet - 0.05f && water <= feet + 0.6f &&
                    float.IsNegativeInfinity(TownBridgeTop(p)) && float.IsNegativeInfinity(TownSteppingStoneTop(p)))
                {
                    target = StreamWadeDepth;
                    surface = water;
                }
            }
            bool wading = !float.IsNaN(surface);
            // The walk cycle only advances by actual horizontal movement, including partial
            // moves against obstacles. A stationary actor or a blocked input cannot splash.
            float walked = Mathf.Max(0f, (_townWalkCycle - _lastWaterWalkCycle) / .65f);
            _lastWaterWalkCycle = _townWalkCycle;
            if (wading && _wasWading) _waterStepDistance += walked;
            else _waterStepDistance = 0f;
            if (wading && (!_wasWading || _waterStepDistance >= WaterStride))
            {
                _waterStepDistance %= WaterStride;
                if (!_townSplashClip) _townSplashClip = AssetMode.Load<AudioClip>("Sfx/Town/WaterStep");
                if (_townSplashClip) PlayRetailClip(_townSplashClip, .65f);
            }
            _wasWading = wading;
            _wadeDepth = Mathf.MoveTowards(_wadeDepth, target, Time.deltaTime * 2.5f);
            if (_kohSprite) _kohSprite.WadeDepth = _wadeDepth;
            if (_player) ActorSpriteDepth.SetWaterClip(_player,
                outdoors ? surface : _kohSprite ? _kohSprite.SwimWaterline : float.NaN);
        }

        private void ScanTownWater()
        {
            _townWaterScanCount = _generated.Count;
            _townWaterSurface.Clear();
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                var materials = renderer.sharedMaterials;
                var mesh = filter.sharedMesh;
                Vector3[] vertices = null;
                for (int sub = 0; sub < Mathf.Min(materials.Length, mesh.subMeshCount); sub++)
                {
                    var material = materials[sub];
                    if (!material || !material.shader || material.shader.name != "AzureDreams/TownWater") continue;
                    if (material.HasProperty("_Crystal") && material.GetFloat("_Crystal") > 0.5f) continue; // fountain
                    vertices ??= mesh.vertices;
                    var triangles = mesh.GetTriangles(sub);
                    var matrix = renderer.transform.localToWorldMatrix;
                    for (int i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        var a = matrix.MultiplyPoint3x4(vertices[triangles[i]]);
                        var b = matrix.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                        var c = matrix.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                        if (Mathf.Max(a.y, b.y, c.y) - Mathf.Min(a.y, b.y, c.y) > 0.05f) continue; // flat surfaces only
                        float y = (a.y + b.y + c.y) / 3f;
                        int x0 = Mathf.RoundToInt(Mathf.Min(a.x, b.x, c.x)), x1 = Mathf.RoundToInt(Mathf.Max(a.x, b.x, c.x));
                        int z0 = Mathf.RoundToInt(Mathf.Min(a.z, b.z, c.z)), z1 = Mathf.RoundToInt(Mathf.Max(a.z, b.z, c.z));
                        for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int key = z * RetailTownSize + x;
                            _townWaterSurface[key] = _townWaterSurface.TryGetValue(key, out float old) ? Mathf.Max(old, y) : y;
                        }
                    }
                }
            }
        }
    }
}
