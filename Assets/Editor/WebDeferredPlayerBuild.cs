using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AzureDreamsReimagined.Editor
{
    /// <summary>
    /// Builds AssetBundles first, temporarily removes their Resources sources from the player
    /// build, then restores every GUID-preserving AssetDatabase move even if the build fails.
    /// </summary>
    public static class WebDeferredPlayerBuild
    {
        private const string ResourceRoot = "Assets/AzureDreams/Resources/";
        private const string DeferredIndexAssetPath = ResourceRoot + "WebDeferredResourceIndex.json";
        private const string DeferredIndexDiskPath = "Assets/AzureDreams/Resources/WebDeferredResourceIndex.json";
        private const string BuildCacheRelativePath = "Validation/WebDeferredResourcePacks";

        private static readonly string[] StagedResourceRoots =
        {
            "Assets/AzureDreams/Resources/Monsters",
            "Assets/AzureDreams/Resources/Tower",
            "Assets/AzureDreams/Resources/Reimagined/Monsters",
            "Assets/AzureDreams/Resources/Reimagined/Tower",
            "Assets/AzureDreams/Resources/Music",
            "Assets/AzureDreams/Resources/Reimagined/Music",
            "Assets/AzureDreams/Resources/Town/Tower_Gate.prefab"
        };

        private sealed class StagedAsset
        {
            public string OriginalPath;
            public string StagedPath;
        }

        [Serializable]
        private sealed class BuiltPackIndex
        {
            public BuiltPackEntry[] entries;
        }

        [Serializable]
        private sealed class BuiltPackEntry
        {
            public string resourcePath;
        }

        /// <summary>True only while BuildPipeline.BuildPlayer is consuming the staged project.</summary>
        internal static bool Active { get; private set; }

        /// <summary>Unique temporary Assets folder containing moved source Resources during export.</summary>
        internal static string StagedRoot { get; private set; }

        [MenuItem("Azure Dreams/WebGL/Build Deferred Resource Player...")]
        private static void BuildFromMenu()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot)) throw new InvalidOperationException("Could not determine project root.");
            string destination = EditorUtility.OpenFolderPanel("Build WebGL player", projectRoot, "WebGLBuild");
            if (string.IsNullOrEmpty(destination)) return;
            Build(destination, detailed: false);
        }

        /// <summary>Builds the enabled WebGL scenes into a player folder.</summary>
        public static BuildReport Build(string destination, bool detailed = false)
        {
            if (string.IsNullOrWhiteSpace(destination))
                throw new ArgumentException("A WebGL build destination is required.", nameof(destination));

            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled scenes are configured for the player build.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.GetFullPath(destination),
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = detailed ? BuildOptions.DetailedBuildReport : BuildOptions.None
            };
            return Build(options);
        }

        /// <summary>
        /// Builds the provided WebGL player options with Resources-backed packs removed from
        /// the generated player data. This method never publishes or deploys the result.
        /// </summary>
        internal static BuildReport Build(BuildPlayerOptions options)
        {
            if (options.target != BuildTarget.WebGL)
                throw new ArgumentException("Deferred resource packs are currently configured for WebGL builds only.", nameof(options));
            if (string.IsNullOrWhiteSpace(options.locationPathName))
                throw new ArgumentException("BuildPlayerOptions.locationPathName is required.", nameof(options));
            if (Active) throw new InvalidOperationException("A deferred WebGL build is already active.");

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot)) throw new InvalidOperationException("Could not determine project root.");
            string indexFullPath = Path.GetFullPath(Path.Combine(projectRoot, DeferredIndexDiskPath));
            string cacheRoot = Path.Combine(projectRoot, BuildCacheRelativePath);
            string sessionName = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'") + "-" + Guid.NewGuid().ToString("N");
            string bundleOutput = Path.Combine(cacheRoot, sessionName, "AssetBundles");
            Directory.CreateDirectory(bundleOutput);

            var stagedAssets = new List<StagedAsset>();
            bool indexCreated = false;
            BuildReport report = null;
            Exception buildException = null;
            string originalManifestPath = options.assetBundleManifestPath;
            StagedRoot = "Assets/AzureDreams/DeferredResourceStaging-" + sessionName;

            try
            {
                WebDeferredResourcePacks.BuildBundles(bundleOutput);
                string bundleManifestPath = Path.Combine(bundleOutput, new DirectoryInfo(bundleOutput).Name + ".manifest");
                if (!File.Exists(bundleManifestPath))
                    throw new FileNotFoundException("Unity's AssetBundleManifest output was not found.", bundleManifestPath);

                string generatedIndexPath = Path.Combine(bundleOutput, "deferred-resource-packs.json");
                if (!File.Exists(generatedIndexPath))
                    throw new FileNotFoundException("The deferred resource pack index was not written.", generatedIndexPath);
                if (File.Exists(indexFullPath) || File.Exists(indexFullPath + ".meta"))
                    throw new IOException("A WebDeferredResourceIndex.json already exists; refusing to overwrite user data.");

                Directory.CreateDirectory(Path.GetDirectoryName(indexFullPath));
                File.Copy(generatedIndexPath, indexFullPath, overwrite: false);
                indexCreated = true;
                AssetDatabase.ImportAsset(DeferredIndexAssetPath, ImportAssetOptions.ForceSynchronousImport);

                string stagingGuid = AssetDatabase.CreateFolder("Assets/AzureDreams", Path.GetFileName(StagedRoot));
                if (string.IsNullOrEmpty(stagingGuid) || !AssetDatabase.IsValidFolder(StagedRoot))
                    throw new IOException("Could not create the unique Resources staging folder: " + StagedRoot);
                MoveResourceSources(stagedAssets, generatedIndexPath);

                options.assetBundleManifestPath = bundleManifestPath;
                Active = true;
                report = BuildPipeline.BuildPlayer(options);
                Active = false;
                if (report == null) throw new InvalidOperationException("Unity returned no BuildReport for the WebGL player build.");

                if (report.summary.result == BuildResult.Succeeded)
                    CopyPacksToBuildOutput(bundleOutput, options.locationPathName);
                return report;
            }
            catch (Exception exception)
            {
                buildException = exception;
                throw;
            }
            finally
            {
                Active = false;
                options.assetBundleManifestPath = originalManifestPath;
                Exception restoreException = RestoreResourceSources(stagedAssets);
                if (indexCreated) RemoveTemporaryIndex(indexFullPath);
                string preservedStagingRoot = StagedRoot;
                RemoveEmptyStagingRoot();
                StagedRoot = null;

                if (restoreException != null)
                {
                    string message = "Failed to restore one or more Resources source paths after the build. " +
                        "The unique staging folder was preserved to avoid deleting source assets: " + preservedStagingRoot;
                    if (buildException != null)
                        Debug.LogError(message + " Build error: " + buildException.Message + " Restore error: " + restoreException.Message);
                    else
                        throw new InvalidOperationException(message, restoreException);
                }
            }
        }

        private static void MoveResourceSources(List<StagedAsset> stagedAssets, string generatedIndexPath)
        {
            var sourcePaths = new HashSet<string>(StagedResourceRoots, StringComparer.Ordinal);
            var index = JsonUtility.FromJson<BuiltPackIndex>(File.ReadAllText(generatedIndexPath));
            if (index?.entries != null)
            {
                foreach (var entry in index.entries)
                {
                    if (string.IsNullOrWhiteSpace(entry?.resourcePath)) continue;
                    string resourcePath = entry.resourcePath.Replace('\\', '/');
                    string source = resourcePath.StartsWith("Assets/", StringComparison.Ordinal)
                        ? resourcePath
                        : ResourceRoot + resourcePath;
                    if (!source.StartsWith(ResourceRoot, StringComparison.Ordinal)) continue;
                    if (StagedResourceRoots.Any(root => AssetDatabase.IsValidFolder(root) &&
                        source.StartsWith(root + "/", StringComparison.Ordinal))) continue;
                    sourcePaths.Add(source);
                }
            }

            foreach (string source in sourcePaths.OrderBy(path => path, StringComparer.Ordinal))
            {
                string mainAssetPath = AssetDatabase.IsValidFolder(source)
                    ? source
                    : AssetDatabase.LoadMainAssetAtPath(source) ? source : null;
                if (mainAssetPath == null) continue;

                string relative = source.Substring(ResourceRoot.Length);
                string destination = StagedRoot + "/" + relative;
                EnsureAssetFolder(Path.GetDirectoryName(destination)?.Replace('\\', '/'));
                string error = AssetDatabase.MoveAsset(mainAssetPath, destination);
                if (!string.IsNullOrEmpty(error))
                    throw new IOException($"Could not stage '{mainAssetPath}': {error}");
                stagedAssets.Add(new StagedAsset { OriginalPath = mainAssetPath, StagedPath = destination });
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static Exception RestoreResourceSources(List<StagedAsset> stagedAssets)
        {
            var errors = new List<string>();
            for (int index = stagedAssets.Count - 1; index >= 0; index--)
            {
                var staged = stagedAssets[index];
                if (AssetDatabase.LoadMainAssetAtPath(staged.StagedPath) == null && !AssetDatabase.IsValidFolder(staged.StagedPath))
                    continue;
                EnsureAssetFolder(Path.GetDirectoryName(staged.OriginalPath)?.Replace('\\', '/'));
                string error = AssetDatabase.MoveAsset(staged.StagedPath, staged.OriginalPath);
                if (!string.IsNullOrEmpty(error)) errors.Add(staged.StagedPath + " -> " + staged.OriginalPath + ": " + error);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return errors.Count == 0 ? null : new IOException(string.Join("; ", errors));
        }

        private static void CopyPacksToBuildOutput(string bundleOutput, string playerDestination)
        {
            string targetRoot = Path.Combine(Path.GetFullPath(playerDestination), "StreamingAssets", "WebPacks");
            Directory.CreateDirectory(targetRoot);
            foreach (string pack in new[]
                     {
                         WebDeferredResourcePacks.BootSharedPack,
                         WebDeferredResourcePacks.TowerPack
                     })
            {
                string source = Path.Combine(bundleOutput, pack);
                if (!File.Exists(source)) throw new FileNotFoundException("Built deferred pack is missing.", source);
                File.Copy(source, Path.Combine(targetRoot, pack), overwrite: true);
            }
        }

        private static void RemoveTemporaryIndex(string indexFullPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(DeferredIndexAssetPath))
                AssetDatabase.DeleteAsset(DeferredIndexAssetPath);
            if (File.Exists(indexFullPath)) File.Delete(indexFullPath);
            if (File.Exists(indexFullPath + ".meta")) File.Delete(indexFullPath + ".meta");
        }

        private static void RemoveEmptyStagingRoot()
        {
            if (string.IsNullOrEmpty(StagedRoot) || !AssetDatabase.IsValidFolder(StagedRoot)) return;
            string[] assets = AssetDatabase.FindAssets(string.Empty, new[] { StagedRoot });
            if (assets.Length != 0) return;
            AssetDatabase.DeleteAsset(StagedRoot);
        }

        private static void EnsureAssetFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) throw new IOException("Cannot create an AssetDatabase folder without a parent: " + folder);
            EnsureAssetFolder(parent);
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            if (string.IsNullOrEmpty(guid) && !AssetDatabase.IsValidFolder(folder))
                throw new IOException("Could not create staging folder: " + folder);
        }
    }
}
