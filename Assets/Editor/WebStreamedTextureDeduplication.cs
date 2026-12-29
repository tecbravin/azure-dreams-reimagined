using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AzureDreamsReimagined.Editor
{
    public sealed class WebStreamedTextureDeduplication : IPostprocessBuildWithReport, IPreprocessBuildWithReport
    {
        private const string ManifestPath = "Assets/AzureDreams/Resources/Reimagined/hd_streamed.txt";

        public int callbackOrder => int.MaxValue;

        internal static void Preflight(Action checkBundleCache = null) =>
            RepackBrotli("--check", Path.Combine(Application.streamingAssetsPath, StreamedTextures.Folder), checkBundleCache: checkBundleCache);

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!WebDeferredPlayerBuild.Active && report.summary.platform == BuildTarget.WebGL &&
                !report.summary.options.HasFlag(BuildOptions.BuildScriptsOnly)) Preflight();
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL ||
                report.summary.options.HasFlag(BuildOptions.BuildScriptsOnly)) return;

            string output = Path.Combine(report.summary.outputPath, "StreamingAssets", StreamedTextures.Folder);
            RepackBrotli(output, Application.streamingAssetsPath);
        }

        internal static string RepackBrotli(string output) => RepackBrotli(output, null);

        internal static void RefreshArt(string streamRoot, bool hd)
        {
            if (hd)
            {
                Preflight();
                // The full HD pipeline also rebuilds media aliases and the Community manifest.
                RepackBrotli(Path.Combine(streamRoot, StreamedTextures.Folder), Application.streamingAssetsPath);
            }
            else RepackBrotli(streamRoot, Application.streamingAssetsPath, true);
        }

        /// <summary>Release: the smallest lossless packing of the HD art (slow only for textures not packed before).</summary>
        internal static bool SmallestDownload;

        internal static string WebNode()
        {
            string tools = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "WebGLSupport", "BuildTools");
            string nodeRoot = Path.Combine(tools, "Emscripten", "node");
            string nodeName = Application.platform == RuntimePlatform.WindowsEditor ? "node.exe" : "node";
            return Directory.EnumerateFiles(nodeRoot, nodeName, SearchOption.AllDirectories).First();
        }

        private static string RepackBrotli(string output, string streamingSource, bool imagesOnly = false,
            Action checkBundleCache = null)
        {
            string tools = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "WebGLSupport", "BuildTools");
            string decoder = Path.Combine(tools, "UnityLoader", "Brotli.js");
            string node = WebNode();
            string script = Path.GetFullPath(imagesOnly ? "Tools/dedupe_webgl_media.cjs" : "Tools/repack_webgl_hd_textures.cjs");
            string mediaSource = streamingSource == null ? "" : $" \"{Path.GetFullPath(streamingSource)}\"";

            var timer = Stopwatch.StartNew();
            string destination = output == "--check" ? output : Path.GetFullPath(output);
            var start = new ProcessStartInfo
            {
                FileName = node,
                Arguments = imagesOnly ? $"\"{script}\"{mediaSource} \"{destination}\"" :
                    $"\"{script}\" \"{destination}\" \"{decoder}\" \"{Path.GetFullPath(ManifestPath)}\"{mediaSource}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (SmallestDownload)
            {
                start.EnvironmentVariables["AZURE_WEB_HD_QUALITY"] = "11";
                start.EnvironmentVariables["UV_THREADPOOL_SIZE"] = "8";
            }
            start.EnvironmentVariables["AZURE_WEB_HD_CACHE"] = Path.GetFullPath("Validation/WebHdCache");
            string baseGameData = !string.IsNullOrEmpty(WebDeferredPlayerBuild.StagedRoot)
                ? Path.Combine(WebDeferredPlayerBuild.StagedRoot, "BaseGameData")
                : "Assets/AzureDreams/Resources/BaseGameData";
            if (!Directory.Exists(baseGameData)) baseGameData = "Assets/AzureDreams/Resources/BaseGameData";
            start.EnvironmentVariables["AZURE_WEB_BASE_DATA_DIR"] = Path.GetFullPath(baseGameData);
            using var process = Process.Start(start);
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            // Both pipes are draining. Keep AssetDatabase calls on the editor thread.
            try { checkBundleCache?.Invoke(); }
            finally { process.WaitForExit(); }
            if (process.ExitCode != 0) throw new BuildFailedException(stderr.GetAwaiter().GetResult());
            string summary = stdout.GetAwaiter().GetResult().Trim();
            Debug.Log($"WebGL HD {(output == "--check" ? "preflight" : "repack")} {timer.Elapsed.TotalSeconds:F2}s: {summary}");
            return summary;
        }
    }
}
