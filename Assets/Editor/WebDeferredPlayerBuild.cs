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
    /// build, then restores every GUID-preserving move even if the build fails.
    /// </summary>
    public static class WebDeferredPlayerBuild
    {
        private const string ResourceRoot = "Assets/AzureDreams/Resources/";
        private const string DeferredIndexAssetPath = ResourceRoot + "WebDeferredResourceIndex.json";
        private const string DeferredIndexDiskPath = "Assets/AzureDreams/Resources/WebDeferredResourceIndex.json";
        private const string BuildCacheRelativePath = "Validation/WebDeferredResourcePacks";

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
            StagedRoot = "Assets/AzureDreams/WebPackStaging-" + sessionName[^8..];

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

                if (Directory.Exists(StagedRoot))
                    throw new IOException("Resources staging path already exists: " + StagedRoot);
                Directory.CreateDirectory(StagedRoot);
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
            var index = JsonUtility.FromJson<BuiltPackIndex>(File.ReadAllText(generatedIndexPath));
            if (index?.entries == null) throw new IOException("The deferred resource index has no entries.");
            var sourcePaths = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var entry in index.entries)
            {
                string path = entry.resourcePath;
                if (string.IsNullOrEmpty(path)) continue;
                string source = path.StartsWith("Assets/", StringComparison.Ordinal) ? path : ResourceRoot + path;
                if (!source.StartsWith(ResourceRoot, StringComparison.Ordinal)) continue;
                if (source.Contains('\\') || source.Split('/').Any(part => part is "" or "." or ".."))
                    throw new IOException("Invalid deferred resource path: " + source);
                sourcePaths.Add(source);
            }

            foreach (string source in sourcePaths)
            {
                string destination = StagedRoot + "/" + source[ResourceRoot.Length..];
                MoveAssetFiles(source, destination);
                stagedAssets.Add(new StagedAsset { OriginalPath = source, StagedPath = destination });
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void MoveAssetFiles(string source, string destination)
        {
            string sourceMeta = source + ".meta";
            if (!File.Exists(source) || !File.Exists(sourceMeta))
                throw new IOException("Deferred resource or its meta is missing: " + source);

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Move(source, destination);
            try
            {
                File.Move(sourceMeta, destination + ".meta");
            }
            catch
            {
                File.Move(destination, source);
                throw;
            }
        }

        private static Exception RestoreResourceSources(List<StagedAsset> stagedAssets)
        {
            var errors = new List<Exception>();
            for (int index = stagedAssets.Count - 1; index >= 0; index--)
            {
                var staged = stagedAssets[index];
                try { MoveAssetFiles(staged.StagedPath, staged.OriginalPath); }
                catch (Exception error) { errors.Add(error); }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return errors.Count == 0 ? null : new AggregateException(errors);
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
            foreach (string file in Directory.EnumerateFiles(StagedRoot, "*", SearchOption.AllDirectories))
                if (!file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) ||
                    !Directory.Exists(file[..^5])) return;
            AssetDatabase.DeleteAsset(StagedRoot);
        }

    }
}
