using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AzureDreamsReimagined.Editor
{
    /// <summary>
    /// Builds WebGL LZ4 AssetBundles for Resources that are candidates for deferred loading.
    /// Nothing is moved or reimported; callers choose an output directory outside Resources.
    /// </summary>
    public static class WebDeferredResourcePacks
    {
        public const string BootSharedPack = "boot_shared";
        public const string TowerPack = "tower";
        private const string ResourceRoot = "Assets/AzureDreams/Resources/";
        private const string ManifestFileName = "deferred-resource-packs.json";

        private static readonly string[] IncludedResourceRoots =
        {
            "Monsters",
            "Tower",
            "Reimagined/Monsters",
            "Reimagined/Tower",
            "Music",
            "Reimagined/Music",
            // Only seen after buying them or in minigames; New Game and Continue wait for boot_shared.
            "Town/Home",
            "Reimagined/Town/Home",
            "Town/Retail/Bath",
            "Reimagined/Town/Retail/Bath",
            "Town/Racetrack"
        };

        private static readonly string[] AdditionalResourceAssets =
        {
            "Assets/AzureDreams/Resources/Town/Tower_Gate.prefab",
            "Assets/AzureDreams/Resources/Town/Retail/EggFamiliarPrefabs.asset"
        };

        private static readonly string[] TowerPackSubtrees =
        {
            "Tower/Retail/",
            "Tower/FloorTiles/",
            "Tower/Traps/",
            "Tower/Obstacles/",
            "Tower/Spells/",
            "Reimagined/Tower/Retail/",
            "Reimagined/Tower/FloorTiles/",
            "Reimagined/Tower/Traps/",
            "Reimagined/Tower/Obstacles/"
        };

        [Serializable]
        private sealed class PackManifest
        {
            public int version = 1;
            public string target = "WebGL";
            public string compression = "LZ4";
            public List<PackEntry> entries = new();
            public List<PackInfo> packs = new();
        }

        [Serializable]
        private sealed class PackEntry
        {
            public string logicalPath;
            public string resourcePath;
            public string extension;
            public string type;
            public string[] loadableTypes;
            public string address;
            public string pack;
        }

        [Serializable]
        private sealed class PackInfo
        {
            public string name;
            public string hash;
            public string[] dependencies;
            public int assetCount;
        }

        private sealed class Candidate
        {
            public string AssetPath;
            public string ResourcePath;
            public string LogicalPath;
            public string Extension;
            public string Pack;
            public Type MainType;
            public string[] LoadableTypes;
            public string Address;
        }

        /// <summary>
        /// Builds boot_shared and tower packs using chunk-based (LZ4) compression and writes
        /// a deterministic manifest that maps extensionless Resources keys and requested
        /// Unity types to the bundle address. Bundle addresses preserve the full extension,
        /// so a .png Texture2D and a same-key .json/.bytes TextAsset stay distinct.
        /// </summary>
        public static AssetBundleManifest BuildBundles(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("An output directory is required.", nameof(outputDirectory));

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot))
                throw new InvalidOperationException("Could not determine the Unity project root.");

            string outputPath = Path.GetFullPath(Path.IsPathRooted(outputDirectory)
                ? outputDirectory
                : Path.Combine(projectRoot, outputDirectory));
            if (IsWithinResources(outputPath, projectRoot))
                throw new ArgumentException("AssetBundle output must be outside the Resources trees.", nameof(outputDirectory));
            if (IsWithinAssets(outputPath, projectRoot))
                throw new ArgumentException("AssetBundle output must be outside Assets to avoid importing generated bundles.", nameof(outputDirectory));
            Directory.CreateDirectory(outputPath);

            var candidates = DiscoverCandidates();
            if (candidates.Count == 0)
                throw new InvalidOperationException("No assets were found under the configured Resources roots.");

            var builds = new[]
            {
                BuildDefinition(BootSharedPack, candidates),
                BuildDefinition(TowerPack, candidates)
            };
            var manifest = BuildPipeline.BuildAssetBundles(outputPath, builds,
                BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.WebGL);
            if (manifest == null)
                throw new InvalidOperationException("Unity did not produce the WebGL AssetBundle manifest.");
            if (manifest.GetAllDependencies(BootSharedPack).Contains(TowerPack, StringComparer.Ordinal))
                throw new InvalidOperationException("boot_shared depends on tower. Move the shared prerequisite into boot_shared or remove the reverse reference.");

            WriteManifest(outputPath, candidates, manifest);
            return manifest;
        }

        internal static string DependencyKey()
        {
            var key = new System.Text.StringBuilder();
            foreach (var candidate in DiscoverCandidates())
                key.AppendLine(candidate.AssetPath).AppendLine(candidate.Address).AppendLine(candidate.Pack)
                    .AppendLine(string.Join(",", candidate.LoadableTypes))
                    .AppendLine(AssetDatabase.GetAssetDependencyHash(candidate.AssetPath).ToString());
            return Hash128.Compute(key.ToString()).ToString();
        }

        private static List<Candidate> DiscoverCandidates()
        {
            var candidates = new List<Candidate>();
            foreach (string resourceRoot in IncludedResourceRoots)
            {
                string folder = ResourceRoot + resourceRoot;
                foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { folder }))
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                    if (!assetPath.StartsWith(folder + "/", StringComparison.Ordinal) ||
                        AssetDatabase.IsValidFolder(assetPath) || assetPath.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string resourcePath = assetPath.Substring(ResourceRoot.Length);
                    string extension = Path.GetExtension(resourcePath).ToLowerInvariant();
                    if (string.IsNullOrEmpty(extension)) continue;
                    var mainType = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                    if (mainType == null) continue;

                    string logicalPath = resourcePath.Substring(0, resourcePath.Length - extension.Length);
                    string pack = IsTowerPackPath(resourcePath) ? TowerPack : BootSharedPack;
                    string[] loadableTypes = FindLoadableTypes(assetPath, mainType);
                    candidates.Add(new Candidate
                    {
                        AssetPath = assetPath,
                        ResourcePath = resourcePath,
                        LogicalPath = logicalPath,
                        Extension = extension,
                        Pack = pack,
                        MainType = mainType,
                        LoadableTypes = loadableTypes,
                        // Bundle addresses are deterministic and unique for same-key assets
                        // imported under different extensions (e.g. image.png + layout.json).
                        Address = resourcePath
                    });
                }
            }

            foreach (string assetPath in AdditionalResourceAssets)
            {
                var mainAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
                if (!mainAsset) continue;
                Type mainType = mainAsset.GetType();
                string resourcePath = assetPath.Substring(ResourceRoot.Length);
                string extension = Path.GetExtension(resourcePath).ToLowerInvariant();
                string logicalPath = resourcePath.Substring(0, resourcePath.Length - extension.Length);
                candidates.Add(new Candidate
                {
                    AssetPath = assetPath,
                    ResourcePath = resourcePath,
                    LogicalPath = logicalPath,
                    Extension = extension,
                    Pack = BootSharedPack,
                    MainType = mainType,
                    LoadableTypes = FindLoadableTypes(assetPath, mainType),
                    Address = resourcePath
                });
            }

            foreach (string assetPath in WebDeferredSceneAssets.CollectPaths())
            {
                if (candidates.Any(candidate => candidate.AssetPath == assetPath)) continue;
                string key = WebDeferredSceneAssets.Key(assetPath);
                var mainType = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                if (mainType == null) continue;
                candidates.Add(new Candidate
                {
                    AssetPath = assetPath,
                    ResourcePath = assetPath,
                    LogicalPath = key,
                    Extension = Path.GetExtension(assetPath),
                    Pack = BootSharedPack,
                    MainType = mainType,
                    LoadableTypes = FindLoadableTypes(assetPath, mainType),
                    Address = key
                });
            }

            // Essential presentation must remain in the player, including dependencies
            // of its prefabs/materials, rather than entering either downloadable pack.
            var embedded = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { ResourceRoot.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (AssetDatabase.IsValidFolder(path) || !IsBaseGameAsset(path)) continue;
                embedded.Add(path);
                foreach (string dependency in AssetDatabase.GetDependencies(path, true)) embedded.Add(dependency);
            }
            candidates.RemoveAll(candidate => embedded.Contains(candidate.AssetPath));
            candidates.Sort((a, b) => string.CompareOrdinal(a.ResourcePath, b.ResourcePath));
            var duplicateAddresses = candidates.GroupBy(c => c.Pack + "/" + c.Address, StringComparer.Ordinal)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
            if (duplicateAddresses.Length > 0)
                throw new InvalidOperationException("Duplicate bundle addresses: " + string.Join(", ", duplicateAddresses));
            var duplicateTypedKeys = candidates
                .SelectMany(candidate => candidate.LoadableTypes.Select(type => new { candidate.LogicalPath, Type = type }))
                .GroupBy(entry => entry.LogicalPath + "\n" + entry.Type, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key.Replace("\n", " [", StringComparison.Ordinal) + "]")
                .ToArray();
            if (duplicateTypedKeys.Length > 0)
                throw new InvalidOperationException("A logical Resources key resolves to multiple assets of the same type: " +
                    string.Join(", ", duplicateTypedKeys));
            return candidates;
        }

        private static bool IsBaseGameAsset(string path)
        {
            string key = path.StartsWith(ResourceRoot, StringComparison.Ordinal) ? path[ResourceRoot.Length..] : path;
            if (key.StartsWith("Reimagined/", StringComparison.Ordinal)) key = key[11..];
            if (key.StartsWith("BaseGameData/", StringComparison.Ordinal) ||
                key.StartsWith("BaseGameMedia/", StringComparison.Ordinal)) return true;
            if (key.IndexOf("portrait", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("StatusSheet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("KohStatusFaces", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return key.StartsWith("UI/", StringComparison.Ordinal) ||
                key.StartsWith("Monsters/NativeEffects/", StringComparison.Ordinal) ||
                key.StartsWith("Town/MonsterHut/AuraClassic.", StringComparison.Ordinal) ||
                key.StartsWith("Town/Plants/RedFlowerAtlas.", StringComparison.Ordinal) ||
                key.StartsWith("Town/Home/KohFurnitureWood.", StringComparison.Ordinal) ||
                key.StartsWith("BaseGameData/", StringComparison.Ordinal) ||
                key.StartsWith("Town/Residents/", StringComparison.Ordinal) ||
                key.StartsWith("Town/Vegetation/", StringComparison.Ordinal) ||
                key.StartsWith("Town/Critters/", StringComparison.Ordinal) ||
                key.StartsWith("Town/Retail/Construction/Textures/page_12_clut_3238", StringComparison.Ordinal) ||
                key.StartsWith("Town/Retail/Construction/Textures/page_44_clut_3239", StringComparison.Ordinal) ||
                key.StartsWith("Tower/Entrance/", StringComparison.Ordinal) ||
                key.StartsWith("Tower/Familiar_", StringComparison.Ordinal) ||
                key.StartsWith("Tower/RetailHudFrames.", StringComparison.Ordinal) ||
                key.StartsWith("Tower/GroundItemIcons.", StringComparison.Ordinal) ||
                key.StartsWith("Town/Tower_Gate.", StringComparison.Ordinal) ||
                key.IndexOf("Kewne", StringComparison.OrdinalIgnoreCase) >= 0 &&
                key.IndexOf("Hikewne", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static string[] FindLoadableTypes(string assetPath, Type mainType)
        {
            var types = new SortedSet<string>(StringComparer.Ordinal) { mainType.FullName };
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (!asset) continue;
                Type type = asset.GetType();
                // Sprite textures commonly expose Sprite subassets. Both are resolved from
                // the same address with AssetBundle.LoadAsset<T>(address).
                if (type == typeof(Sprite) || type == typeof(Texture2D) || type == typeof(TextAsset) ||
                    type == typeof(AudioClip) || type == typeof(Material) || type == typeof(GameObject) ||
                    type == typeof(Shader) || type == typeof(ScriptableObject))
                    types.Add(type.FullName);
            }
            return types.ToArray();
        }

        private static bool IsTowerPackPath(string resourcePath)
        {
            foreach (string subtree in TowerPackSubtrees)
                if (resourcePath.StartsWith(subtree, StringComparison.Ordinal)) return true;
            return false;
        }

        private static AssetBundleBuild BuildDefinition(string packName, List<Candidate> candidates)
        {
            var assets = candidates.Where(candidate => candidate.Pack == packName).ToArray();
            return new AssetBundleBuild
            {
                assetBundleName = packName,
                assetNames = assets.Select(candidate => candidate.AssetPath).ToArray(),
                addressableNames = assets.Select(candidate => candidate.Address).ToArray()
            };
        }

        private static void WriteManifest(string outputDirectory, List<Candidate> candidates,
            AssetBundleManifest builtManifest)
        {
            var manifest = new PackManifest();
            foreach (var candidate in candidates)
            {
                manifest.entries.Add(new PackEntry
                {
                    logicalPath = candidate.LogicalPath,
                    resourcePath = candidate.ResourcePath,
                    extension = candidate.Extension,
                    type = candidate.MainType.FullName,
                    loadableTypes = candidate.LoadableTypes,
                    address = candidate.Address,
                    pack = candidate.Pack
                });
            }

            foreach (string packName in new[] { BootSharedPack, TowerPack })
            {
                string[] dependencies = builtManifest.GetAllDependencies(packName);
                Array.Sort(dependencies, StringComparer.Ordinal);
                manifest.packs.Add(new PackInfo
                {
                    name = packName,
                    hash = builtManifest.GetAssetBundleHash(packName).ToString(),
                    dependencies = dependencies,
                    assetCount = candidates.Count(candidate => candidate.Pack == packName)
                });
            }

            string json = JsonUtility.ToJson(manifest, true) + "\n";
            File.WriteAllText(Path.Combine(outputDirectory, ManifestFileName), json);
        }

        private static bool IsWithinResources(string outputPath, string projectRoot)
        {
            string resourcesRoot = Path.GetFullPath(Path.Combine(projectRoot, ResourceRoot));
            string normalizedOutput = outputPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return normalizedOutput.StartsWith(resourcesRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsWithinAssets(string outputPath, string projectRoot)
        {
            string assetsRoot = Path.GetFullPath(Path.Combine(projectRoot, "Assets"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normalizedOutput = outputPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return normalizedOutput.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase);
        }
    }
}
