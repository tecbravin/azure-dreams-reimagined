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
        // Ambient sound only needs the coarse surface map. Wading needs the actual footprint.
        private readonly Dictionary<int, int> _waterCellHeads = new();
        private readonly List<(Vector3 a, Vector3 b, Vector3 c, int next)> _waterFaces = new();
        private int _townWaterScanCount = -1;
        private float _wadeDepth;
        private bool _wasWading;
        private float _lastWaterWalkCycle, _waterStepDistance;
        private const float WaterStride = .7f;
        private AudioClip _townSplashClip;

        private int _waterLandingFrame = -1;

        private bool TownContactInWater(Vector3 position)
        {
            if (_interior)
                return InRestoredPool && (_poolKohSwimming ||
                    (_interior.TryGetPoolWaterHeight(position, out float water) &&
                     position.y - TownActorFootOffset <= water + TownGroundTolerance));
            return !float.IsNaN(OutdoorWaterHeight(position, out _));
        }

        private float OutdoorWaterHeight(Vector3 p, out float depth)
        {
            if (_townWaterScanCount != _generated.Count) ScanTownWater();
            depth = 0f;
            float feet = p.y - TownActorFootOffset;
            float fountain = FountainWaterSurface(p);
            if (fountain >= feet) return fountain;
            if (TryWadeSurface(p, feet, out float water) &&
                float.IsNegativeInfinity(TownBridgeTop(p)) && float.IsNegativeInfinity(TownSteppingStoneTop(p)))
            {
                depth = StreamWadeDepth;
                return water;
            }
            return float.NaN;
        }

        private void UpdateStreamWading()
        {
            bool outdoors = _area == Area.Town && !_interior && _player && _kohSprite;
            float target = 0f, surface = float.NaN;
            if (outdoors && _townJumpHeight <= 0f)
                surface = OutdoorWaterHeight(_player.transform.position, out target);
            bool landing = _waterLandingFrame == Time.frameCount && outdoors;

            bool wading = !float.IsNaN(surface);
            _bikeWakeSurface = _ridingAuraBike ? surface : float.NaN;
            // The walk cycle only advances by actual horizontal movement, including partial
            // moves against obstacles. A stationary actor or a blocked input cannot splash.
            float walked = Mathf.Max(0f, (_townWalkCycle - _lastWaterWalkCycle) / .65f);
            _lastWaterWalkCycle = _townWalkCycle;
            if (wading && _wasWading) _waterStepDistance += walked;
            else _waterStepDistance = 0f;
            if (wading && (landing || !_wasWading || _waterStepDistance >= WaterStride))
            {
                _waterStepDistance %= WaterStride;
                if (AssetMode.IsReimagined && ParticlesEnabled)
                {
                    Vector3 at = _player.transform.position;
                    at.y = surface + .015f;
                    SpawnRipple(at, landing ? RippleKind.Landing : RippleKind.Step);
                }
                if (!_townSplashClip) _townSplashClip = AssetMode.Load<AudioClip>("Sfx/Town/WaterStep");
                if (_townSplashClip) PlayPlacedClip(_townSplashClip, .65f, _player ? _player.transform.position : (Vector3?)null, RepeatedSoundPitch());
            }
            _wasWading = wading;
            _wadeDepth = Mathf.MoveTowards(_wadeDepth, target, Time.deltaTime * 2.5f);
            if (_kohSprite) _kohSprite.WadeDepth = _wadeDepth;
            if (_player) ActorSpriteDepth.SetWaterClip(_player,
                outdoors ? surface : _kohSprite ? _kohSprite.SwimWaterline : float.NaN);
        }

        private bool TryWadeSurface(Vector3 p, float feet, out float surface)
        {
            surface = float.NegativeInfinity;
            int key = Mathf.RoundToInt(p.z) * RetailTownSize + Mathf.RoundToInt(p.x);
            if (!_waterCellHeads.TryGetValue(key, out int index)) return false;
            while (index >= 0)
            {
                var face = _waterFaces[index];
                index = face.next;
                var ab = face.b - face.a;
                var ac = face.c - face.a;
                var ap = p - face.a;
                float area = ab.x * ac.z - ab.z * ac.x;
                if (Mathf.Abs(area) < 1e-7f) continue;
                float u = (ap.x * ac.z - ap.z * ac.x) / area;
                float v = (ab.x * ap.z - ab.z * ap.x) / area;
                // Include shared edges in either winding to avoid dry seams across a tile.
                if (u < -1e-6f || v < -1e-6f || u + v > 1.000001f) continue;
                float height = face.a.y + u * ab.y + v * ac.y;
                if (height >= feet - .05f && height <= feet + .6f)
                    surface = Mathf.Max(surface, height);
            }
            return !float.IsNegativeInfinity(surface);
        }

        private void ScanTownWater()
        {
            _townWaterScanCount = _generated.Count;
            _townWaterSurface.Clear();
            _waterCellHeads.Clear();
            _waterFaces.Clear();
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
                            int next = _waterCellHeads.TryGetValue(key, out int head) ? head : -1;
                            _waterCellHeads[key] = _waterFaces.Count;
                            _waterFaces.Add((a, b, c, next));
                            _townWaterSurface[key] = _townWaterSurface.TryGetValue(key, out float old) ? Mathf.Max(old, y) : y;
                        }
                    }
                }
            }
        }
    }
}
