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
            _streamSurfaces.Clear();
            if (!s_townWaterShader) s_townWaterShader = Shader.Find("AzureDreams/TownWater");
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                renderer.GetSharedMaterials(_waterMaterials);
                int subCount = Mathf.Min(_waterMaterials.Count, mesh.subMeshCount);
                for (int sub = 0; sub < subCount; sub++)
                {
                    var material = _waterMaterials[sub];
                    if (!material || material.shader != s_townWaterShader || !mesh.isReadable) continue;
                    if (material.HasProperty(CrystalId) && material.GetFloat(CrystalId) > 0.5f) continue; // fountain
                    _streamSurfaces.Add(new WaterSurface(mesh, sub, renderer.transform.localToWorldMatrix));
                }
            }
            if (SameWater(_streamSurfaces, _streamScanned)) return;
            _townWaterSurface.Clear();
            _waterCellHeads.Clear();
            _waterFaces.Clear();
            Mesh read = null;
            List<Vector3> vertices = null;
            foreach (var surface in _streamSurfaces)
            {
                if (read != surface.Mesh) { vertices = TownMeshScratch.Vertices(surface.Mesh); read = surface.Mesh; }
                var triangles = TownMeshScratch.Triangles(surface.Mesh, surface.Submesh);
                var matrix = surface.Matrix;
                for (int i = 0; i + 2 < triangles.Count; i += 3)
                {
                    var a = matrix.MultiplyPoint3x4(vertices[triangles[i]]);
                    var b = matrix.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                    var c = matrix.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                    // Mathf.Min/Max with three values would allocate an array each.
                    Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                    if (high.y - low.y > 0.05f) continue; // flat surfaces only
                    float y = (a.y + b.y + c.y) / 3f;
                    int x0 = Mathf.RoundToInt(low.x), x1 = Mathf.RoundToInt(high.x);
                    int z0 = Mathf.RoundToInt(low.z), z1 = Mathf.RoundToInt(high.z);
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

        // The water scans run whenever anything enters or leaves the scene (an item, a pot, an actor). The water itself
        // only changes when the town is rebuilt or the room changes: its triangles are read again only then.
        private readonly struct WaterSurface
        {
            internal readonly Mesh Mesh;
            internal readonly int Submesh;
            internal readonly Matrix4x4 Matrix;
            private readonly int _vertices, _indices;

            internal WaterSurface(Mesh mesh, int submesh, Matrix4x4 matrix)
            {
                Mesh = mesh;
                Submesh = submesh;
                Matrix = matrix;
                _vertices = mesh ? mesh.vertexCount : 0;
                _indices = mesh && submesh < mesh.subMeshCount ? (int)mesh.GetIndexCount(submesh) : 0;
            }

            internal bool Same(in WaterSurface other) => ReferenceEquals(Mesh, other.Mesh) && Submesh == other.Submesh &&
                _vertices == other._vertices && _indices == other._indices && Matrix == other.Matrix;
        }

        private static readonly int CrystalId = Shader.PropertyToID("_Crystal");
        private readonly List<WaterSurface> _streamSurfaces = new(), _streamScanned = new();

        /// <summary>True when the surfaces found are the ones of the last scan; otherwise remembers them.</summary>
        private static bool SameWater(List<WaterSurface> found, List<WaterSurface> known)
        {
            bool same = found.Count == known.Count;
            for (int i = 0; same && i < found.Count; i++) same = found[i].Same(known[i]);
            if (same) return true;
            known.Clear();
            known.AddRange(found);
            return false;
        }
    }
}
