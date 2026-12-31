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

        // One file per language (GameLanguage.PackOf). English and Portuguese are part of the game.
        private static readonly (string Prefix, string Pack)[] LanguagePacks =
        {
            ("Localization/Spanish.", "lang_es"), ("Localization/European", "lang_de_fr"), ("Localization/Italian.", "lang_it"),
            ("Localization/Russian.", "lang_ru"), ("Localization/Japanese", "lang_ja"), ("Localization/Fonts/ja/", "lang_ja"),
            ("Localization/Chinese.", "lang_zh"), ("Localization/Fonts/zh/", "lang_zh")
        };

        public static readonly string[] AllPacks =
            new[] { BootSharedPack, TowerPack }.Concat(LanguagePacks.Select(entry => entry.Pack).Distinct()).ToArray();

        private static string PackFor(string resourcePath)
        {
            if (!resourcePath.StartsWith("Localization/", StringComparison.Ordinal))
                return IsTowerPackPath(resourcePath) ? TowerPack : BootSharedPack;
            foreach (var (prefix, pack) in LanguagePacks)
                if (resourcePath.StartsWith(prefix, StringComparison.Ordinal)) return pack;
            throw new InvalidOperationException("No language pack is defined for " + resourcePath);
        }
        private const string ResourceRoot = "Assets/AzureDreams/Resources/";
        private const string ManifestFileName = "deferred-resource-packs.json";

        private static readonly string[] IncludedResourceRoots =
        {
            "BaseGameData",
            "BaseGameMedia",
            "Monsters",
            "Tower",
            "Town",
            "Reimagined/Monsters",
            "Reimagined/Tower",
            "Reimagined/Town",
            "Music",
            "Reimagined/Music",
            "Localization"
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
            "Reimagined/Tower/Obstacles/",
            "Reimagined/Tower/Entrance/",
            "Reimagined/Tower/StatusPortraits/",
            "Reimagined/Tower/KohActionsHD/",
            "Reimagined/Tower/KohWeaponsHD/",
            "Reimagined/Tower/GuyAttack.png"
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
            public bool png;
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
            public bool Unused; // listed (so it stays out of the player too) but not shipped
            public string SharedAddress; // the identical sheet of the same pack that is shipped instead of this one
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

            ShareIdenticalSheets(candidates);
            AssetBundleManifest manifest;
            try
            {
                WritePngBytes(candidates);
                var builds = AllPacks.Select(pack => BuildDefinition(pack, candidates)).ToArray();
                manifest = BuildPipeline.BuildAssetBundles(outputPath, builds,
                    BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.WebGL);
            }
            finally { AssetDatabase.DeleteAsset(PngBytesFolder); }
            if (manifest == null)
                throw new InvalidOperationException("Unity did not produce the WebGL AssetBundle manifest.");
            if (manifest.GetAllDependencies(BootSharedPack).Contains(TowerPack, StringComparer.Ordinal))
                throw new InvalidOperationException("boot_shared depends on tower. Move the shared prerequisite into boot_shared or remove the reverse reference.");

            foreach (string pack in AllPacks)
                if (pack.StartsWith("lang_", StringComparison.Ordinal) && manifest.GetAllDependencies(pack).Length > 0)
                    throw new InvalidOperationException(pack + " depends on another pack: " + string.Join(", ", manifest.GetAllDependencies(pack)));

            WriteManifest(outputPath, candidates, manifest);
            return manifest;
        }

        // The floor tile sheets are uncompressed textures of up to 17 MB each. LZ4 packed them badly (98 MB for the pack);
        // their .png is many times smaller and loses nothing, so the pack carries the file and WebDeferredResources opens
        // it. The project keeps using the ordinary textures: the copies only exist while the bundles are built.
        private const string PngBytesFolder = "Assets/AzureDreams/WebPackPngBytes";

        private static bool IsPackedAsPng(Candidate candidate) => candidate.Pack == TowerPack && candidate.Extension == ".png" &&
            (candidate.ResourcePath.StartsWith("Tower/Retail/tiles_", StringComparison.Ordinal) ||
             candidate.ResourcePath.StartsWith("Reimagined/Tower/Retail/tiles_", StringComparison.Ordinal));

        // The embedded HD sheets of the residents, shop fronts and Koh's home: gzip in the project, smaller Brotli in the pack.
        private static bool IsRepacked(Candidate candidate) => candidate.Extension == ".bytes" &&
            candidate.ResourcePath.StartsWith("BaseGameData/", StringComparison.Ordinal);

        private static bool IsCatalogJson(Candidate candidate) => candidate.Extension == ".json" &&
            candidate.ResourcePath.StartsWith("Localization/", StringComparison.Ordinal);

        internal static string CompactCatalog(string json)
        {
            // Dates in dialogue are text. Preserve spelling, order and speaker variants.
            using var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(json))
                { DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
            var catalog = Newtonsoft.Json.Linq.JObject.Load(reader);
            catalog.Remove("provenance");
            foreach (Newtonsoft.Json.Linq.JObject entry in catalog["entries"]) entry.Remove("source");
            return catalog.ToString(Newtonsoft.Json.Formatting.None);
        }

        private static bool IsCopied(Candidate candidate) => IsCatalogJson(candidate) || IsPackedAsPng(candidate) || IsRepacked(candidate) || IsExteriorCatalog(candidate);

        private static bool IsExteriorCatalog(Candidate candidate) => candidate.ResourcePath == "Town/BuildingExteriors/Catalog.asset";

        private static string PngBytesPath(Candidate candidate) =>
            PngBytesFolder + "/" + candidate.ResourcePath.Replace('/', '_') + (IsPackedAsPng(candidate) ? ".bytes" : "");

        private static void WritePngBytes(List<Candidate> candidates)
        {
            AssetDatabase.DeleteAsset(PngBytesFolder); // an interrupted build
            Directory.CreateDirectory(PngBytesFolder);
            RepackTextures(candidates.Where(c => IsRepacked(c) && c.SharedAddress == null)
                .Select(c => Path.GetFullPath(c.AssetPath) + "\t" + Path.GetFullPath(PngBytesPath(c))).ToArray());
            foreach (var candidate in candidates.Where(c => IsCopied(c) && c.SharedAddress == null))
            {
                string path = PngBytesPath(candidate);
                if (IsExteriorCatalog(candidate))
                {
                    WritePackCatalog(candidate, candidates, path);
                    continue;
                }
                if (IsCatalogJson(candidate))
                    File.WriteAllText(path, CompactCatalog(File.ReadAllText(candidate.AssetPath)), new System.Text.UTF8Encoding(false));
                else if (IsPackedAsPng(candidate)) File.Copy(candidate.AssetPath, path);
                // A fixed GUID: an unchanged pack keeps its hash, and players keep it in the browser cache.
                File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + Hash128.Compute("web-png:" + candidate.ResourcePath) +
                    "\nTextScriptImporter:\n  externalObjects: {}\n");
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        // The catalog recognises a texture by identity, so it pulled every captured page into the pack. Only the pages that
        // other packed assets use (the buildings of the carpenter) can ever match a texture of the pack: the ones of the
        // city come with the scene, which has its own table (WriteExteriorCopies). The other 251 only took memory.
        private static void WritePackCatalog(Candidate catalog, List<Candidate> candidates, string path)
        {
            var used = new HashSet<string>(AssetDatabase.GetDependencies(candidates.Where(c => c != catalog && !c.Unused)
                .Select(c => c.AssetPath).ToArray(), true).Select(AssetDatabase.AssetPathToGUID), StringComparer.Ordinal);
            int kept = 0, dropped = 0;
            string text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(catalog.AssetPath),
                @"^  - native: \{fileID: \d+, guid: (\w+), type: 3\}\r?\n    resource: .*\r?\n", match =>
                {
                    bool keep = used.Contains(match.Groups[1].Value);
                    if (keep) kept++; else dropped++;
                    return keep ? match.Value : string.Empty;
                }, System.Text.RegularExpressions.RegexOptions.Multiline);
            if (kept == 0 || dropped == 0) throw new InvalidOperationException($"Exterior catalog for the pack: {kept} kept, {dropped} dropped.");
            File.WriteAllText(path, text);
            File.WriteAllText(path + ".meta", "fileFormatVersion: 2\nguid: " + Hash128.Compute("web-catalog:" + catalog.ResourcePath) +
                "\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n");
            Debug.Log($"[WebGL packs] Exterior catalog: {kept} textures kept, {dropped} left out.");
        }

        // Several residents use the same sheet under their own name: one copy travels, every name finds it.
        private static void ShareIdenticalSheets(List<Candidate> candidates)
        {
            var first = new Dictionary<string, Candidate>();
            foreach (var candidate in candidates.Where(IsRepacked).OrderBy(c => c.Address, StringComparer.Ordinal))
            {
                string key = candidate.Pack + Hash128.Compute(File.ReadAllBytes(candidate.AssetPath));
                if (!first.TryGetValue(key, out var same)) first.Add(key, candidate);
                else if (File.ReadAllBytes(same.AssetPath).AsSpan().SequenceEqual(File.ReadAllBytes(candidate.AssetPath)))
                    candidate.SharedAddress = same.Address;
            }
        }

        // Slow only for sheets that changed: the results are kept in Validation/WebHdCache.
        private static void RepackTextures(string[] rows)
        {
            if (rows.Length == 0) return;
            string list = Path.GetTempFileName();
            try
            {
                File.WriteAllLines(list, rows);
                var start = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = WebStreamedTextureDeduplication.WebNode(),
                    Arguments = $"\"{Path.GetFullPath("Tools/pack_web_textures.cjs")}\" \"{list}\" \"{Path.GetFullPath("Validation/WebHdCache")}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                start.EnvironmentVariables["UV_THREADPOOL_SIZE"] = "8";
                using var process = System.Diagnostics.Process.Start(start);
                var error = process.StandardError.ReadToEndAsync();
                string summary = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("Embedded textures: " + error.GetAwaiter().GetResult());
                Debug.Log("[WebGL packs] Embedded textures " + summary.Trim());
            }
            finally { File.Delete(list); }
        }

        internal static string DependencyKey()
        {
            var key = new System.Text.StringBuilder("tiles as png v4 - route GuyAttack to tower pack - base sheets as brotli, shared - one copy of the interiors, no old floor sheets - small exterior catalog\n");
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
                    string pack = PackFor(resourcePath);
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
                if (candidates.Any(candidate => candidate.AssetPath == assetPath)) continue;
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

            // The interior scenes already carry their own materials, geometry and heights in the player: a second copy in
            // boot_shared was only dead weight. Left in Resources, they are still found by path.
            var inScenes = new HashSet<string>(AssetDatabase.GetDependencies(WebDeferredPlayerBuild.PlayerScenes(), true), StringComparer.Ordinal);
            candidates.RemoveAll(candidate => candidate.ResourcePath.StartsWith("Town/Interiors/Interior_", StringComparison.Ordinal) &&
                inScenes.Contains(candidate.AssetPath));

            // Sheets of the old floor mesh, only for a floor without its retail map, which the generator no longer produces
            // (0 in 12,880). Floors 1-2 are still used by the entrance and the ice rocks.
            foreach (var candidate in candidates)
                // Raw VRAM diagnostics used only by TownRetailVramTests.
                candidate.Unused = candidate.ResourcePath is "Town/Retail/town_vram_variant_0.bytes"
                    or "Town/Retail/town_vram_variant_0_written.bytes"
                    or "Town/Retail/town_vram_variant_0_metadata.json" ||
                    candidate.ResourcePath.StartsWith("Tower/FloorTiles/", StringComparison.Ordinal) &&
                    candidate.ResourcePath != "Tower/FloorTiles/TowerFloor_Monster_Tower_1F-2F.mat";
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
            string fullKey = path.StartsWith(ResourceRoot, StringComparison.Ordinal) ? path[ResourceRoot.Length..] : path;
            // Needed by the title screen even when the first film is skipped offline (StreamMediaTexture).
            if (fullKey.StartsWith("BaseGameMedia/Title/WreathResting", StringComparison.Ordinal) ||
                fullKey.StartsWith("BaseGameMedia/Title/Newborn", StringComparison.Ordinal)) return true;
            // Deferred to boot_shared: only used after leaving the title screen.
            if (fullKey.StartsWith("BaseGameData/", StringComparison.Ordinal) ||
                fullKey.StartsWith("BaseGameMedia/", StringComparison.Ordinal) ||
                fullKey.StartsWith("Reimagined/Tower/Entrance/", StringComparison.Ordinal)) return false;
            string key = fullKey.StartsWith("Reimagined/", StringComparison.Ordinal) ? fullKey[11..] : fullKey;
            if (key.IndexOf("portrait", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("StatusSheet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("KohStatusFaces", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return key.StartsWith("UI/", StringComparison.Ordinal) ||
                key.StartsWith("Monsters/NativeEffects/", StringComparison.Ordinal) ||
                key.StartsWith("Town/MonsterHut/AuraClassic.", StringComparison.Ordinal) ||
                key.StartsWith("Town/Plants/RedFlowerAtlas.", StringComparison.Ordinal) ||
                key.StartsWith("Town/Home/KohFurnitureWood.", StringComparison.Ordinal) ||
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
            var assets = candidates.Where(candidate => candidate.Pack == packName && candidate.SharedAddress == null && !candidate.Unused).ToArray();
            return new AssetBundleBuild
            {
                assetBundleName = packName,
                assetNames = assets.Select(candidate => IsCopied(candidate) ? PngBytesPath(candidate) : candidate.AssetPath).ToArray(),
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
                    address = candidate.SharedAddress ?? candidate.Address,
                    pack = candidate.Pack,
                    png = IsPackedAsPng(candidate)
                });
            }

            foreach (string packName in AllPacks)
            {
                string[] dependencies = builtManifest.GetAllDependencies(packName);
                Array.Sort(dependencies, StringComparer.Ordinal);
                manifest.packs.Add(new PackInfo
                {
                    name = packName,
                    hash = builtManifest.GetAssetBundleHash(packName).ToString(),
                    dependencies = dependencies,
                    assetCount = candidates.Count(candidate => candidate.Pack == packName && candidate.SharedAddress == null && !candidate.Unused)
                });
            }

            string json = JsonUtility.ToJson(manifest) + "\n";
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
