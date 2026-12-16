using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Small, process-local cache for immutable town vegetation inputs and generated plant meshes.
    /// It deliberately holds no scene objects, renderers, materials, or streamed textures.
    /// </summary>
    internal static class TownStaticPreparationCache
    {
        [Serializable]
        internal struct VegetationPlacement
        {
            public float x, z, height, radius;
            public int kind;
        }

        [Serializable]
        private sealed class VegetationCatalog
        {
            public VegetationPlacement[] plants;
        }

        private const int CacheVersion = 1;
        private const long MaximumMeshBytes = 8L * 1024L * 1024L;
        private static WeakReference<TextAsset> _source;
        private static int _sourceId;
        private static int _version;
        private static bool _reimagined;
        private static bool _hasStyle;
        private static VegetationPlacement[] _placements;
        private static Mesh[] _plantMeshes;
        private static long _cachedMeshBytes;

        internal static void SetStyle(bool reimagined)
        {
            if (_hasStyle && _reimagined != reimagined) ClearCache();
            _reimagined = reimagined;
            _hasStyle = true;
        }

        internal static VegetationPlacement[] GetPlacements(TextAsset source, bool reimagined)
        {
            SetStyle(reimagined);
            if (!source) return null;
            if (Matches(source, reimagined) && _placements != null) return _placements;

            ClearCache();
            var catalog = JsonUtility.FromJson<VegetationCatalog>(source.text);
            if (catalog?.plants == null) return null;

            _source = new WeakReference<TextAsset>(source);
            _sourceId = source.GetEntityId().GetHashCode();
            _version = CacheVersion;
            _reimagined = reimagined;
            _placements = catalog.plants;
            return _placements;
        }

        /// <summary>Returns one reusable generated mesh; uncached meshes are caller-owned.</summary>
        internal static Mesh GetOrBuildPlantMesh(TextAsset source, bool reimagined,
            VegetationPlacement[] placements, int index, out bool cached)
        {
            cached = false;
            if (!source || placements == null || index < 0 || index >= placements.Length) return null;
            SetStyle(reimagined);
            if (!Matches(source, reimagined) || !ReferenceEquals(_placements, placements))
                placements = GetPlacements(source, reimagined);
            if (placements == null) return null;
            _plantMeshes ??= new Mesh[placements.Length];
            if (index >= _plantMeshes.Length) return null;
            if (_plantMeshes[index]) { cached = true; return _plantMeshes[index]; }

            var plant = placements[index];
            int seed = Mathf.RoundToInt(plant.x) * 173 + Mathf.RoundToInt(plant.z) * 997;
            var mesh = plant.kind == 0
                ? TownNaturalTreeMesh.Build(plant.height, plant.radius, seed)
                : TownNaturalTreeMesh.BuildShrub(plant.height, plant.radius, seed, plant.kind == 2);
            long bytes = EstimateMeshBytes(mesh);
            if (bytes <= MaximumMeshBytes - _cachedMeshBytes)
            {
                _plantMeshes[index] = mesh;
                _cachedMeshBytes += bytes;
                cached = true;
            }
            return mesh;
        }

        private static long EstimateMeshBytes(Mesh mesh)
        {
            if (!mesh) return 0;
            long indices = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++) indices += (long)mesh.GetIndexCount(sub);
            // Conservative CPU-side estimate for vertex streams, indices, and per-mesh overhead.
            return (long)mesh.vertexCount * 64L + indices * sizeof(int) + 1024L;
        }

        private static bool Matches(TextAsset source, bool reimagined)
        {
            if (!source || _source == null || _version != CacheVersion || _reimagined != reimagined ||
                _sourceId != source.GetEntityId().GetHashCode()) return false;
            return _source.TryGetTarget(out var previous) && previous && ReferenceEquals(previous, source);
        }

        private static void ClearCache()
        {
            if (_plantMeshes != null)
            {
                foreach (var mesh in _plantMeshes)
                {
                    if (!mesh) continue;
                    if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
                    else UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
            _plantMeshes = null;
            _cachedMeshBytes = 0;
            _placements = null;
            _source = null;
            _sourceId = 0;
            _version = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDomainCache()
        {
            ClearCache();
            _hasStyle = false;
            _reimagined = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterRuntimeInvalidation()
        {
            AssetMode.Changed -= ClearCache;
            AssetMode.Changed += ClearCache;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterEditorInvalidation()
        {
            UnityEditor.EditorApplication.projectChanged -= ClearCache;
            UnityEditor.EditorApplication.projectChanged += ClearCache;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ClearCache;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ClearCache;
        }
#endif
    }
}
