using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AzureDreamsReimagined.Editor
{
    public sealed class WebStreamedTextureDeduplication : IPostprocessBuildWithReport
    {
        private const string ManifestPath = "Assets/AzureDreams/Resources/Reimagined/hd_streamed.txt";
        private const string Extension = ".dxt5z";

        public int callbackOrder => int.MaxValue;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL ||
                report.summary.options.HasFlag(BuildOptions.BuildScriptsOnly)) return;

            string output = Path.Combine(report.summary.outputPath, "StreamingAssets", StreamedTextures.Folder);
            string source = Path.Combine(Application.streamingAssetsPath, StreamedTextures.Folder);
            var result = Deduplicate(source, output, File.ReadLines(ManifestPath));
            RepackBrotli(output, Application.streamingAssetsPath);
            Debug.Log($"WebGL HD textures: {result.aliasCount} aliases, {result.savedBytes:N0} bytes saved.");
        }

        internal static string RepackBrotli(string output) => RepackBrotli(output, null);

        private static string RepackBrotli(string output, string streamingSource)
        {
            string tools = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "WebGLSupport", "BuildTools");
            string decoder = Path.Combine(tools, "UnityLoader", "Brotli.js");
            string nodeRoot = Path.Combine(tools, "Emscripten", "node");
            string nodeName = Application.platform == RuntimePlatform.WindowsEditor ? "node.exe" : "node";
            string node = Directory.EnumerateFiles(nodeRoot, nodeName, SearchOption.AllDirectories).First();
            string script = Path.GetFullPath("Tools/repack_webgl_hd_textures.cjs");
            string mediaSource = streamingSource == null ? "" : $" \"{Path.GetFullPath(streamingSource)}\"";

            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = node,
                Arguments = $"\"{script}\" \"{Path.GetFullPath(output)}\" \"{decoder}\" \"{Path.GetFullPath(ManifestPath)}\"{mediaSource}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new BuildFailedException(stderr.GetAwaiter().GetResult());
            string summary = stdout.GetAwaiter().GetResult().Trim();
            Debug.Log("WebGL HD texture Brotli: " + summary);
            return summary;
        }

        internal static (int aliasCount, long savedBytes) Deduplicate(
            string source, string output, IEnumerable<string> manifest)
        {
            source = Path.GetFullPath(source);
            output = Path.GetFullPath(output);
            if (!Directory.Exists(output) || output.Equals(source, StringComparison.OrdinalIgnoreCase) ||
                output.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException($"Invalid WebGL HD texture output: {output}");

            var groups = new Dictionary<(int width, int height, bool mips, bool dxt1, string hash),
                List<(string path, long bytes)>>();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            using var sha = SHA256.Create();
            foreach (string line in manifest)
            {
                string[] fields = line.Split('\t');
                if (fields.Length < 7) continue;
                string path = fields[0];
                if (path.Split('/').Any(part => part.Length == 0 || part == "." || part == "..") ||
                    path.IndexOfAny(new[] { '\\', ':' }) >= 0 || !paths.Add(path))
                    throw new BuildFailedException($"Invalid HD texture path: {path}");

                var file = new FileInfo(Path.Combine(source, path + Extension));
                if (!file.Exists) continue;
                using var gzip = new GZipStream(file.OpenRead(), CompressionMode.Decompress);
                var key = (int.Parse(fields[1]), int.Parse(fields[2]), fields[3] == "1",
                    fields.Length > 7 && fields[7] == "1", Convert.ToBase64String(sha.ComputeHash(gzip)));
                if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new());
                group.Add((path, file.Length));
            }

            var aliases = new SortedDictionary<string, string>(StringComparer.Ordinal);
            long saved = 0;
            foreach (var group in groups.Values)
            {
                var entries = group.OrderBy(entry => entry.bytes).ThenBy(entry => entry.path, StringComparer.Ordinal);
                var canonical = entries.First();
                string destination = Path.Combine(output, canonical.path + Extension);
                // A reused output can contain a delta against the previous build's base.
                // Start the new compression pass from the current source bytes.
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(Path.Combine(source, canonical.path + Extension), destination, overwrite: true);
                foreach (var alias in entries.Skip(1))
                {
                    aliases.Add(alias.path, canonical.path);
                    saved += alias.bytes;
                }
            }

            var table = new StringBuilder(StreamedTextures.AliasHeader).Append('\n');
            foreach (var alias in aliases)
                table.Append(alias.Key).Append('\t').Append(alias.Value).Append('\n');
            string aliasPath = Path.Combine(output, StreamedTextures.AliasFile);
            File.WriteAllText(aliasPath, table.ToString(), new UTF8Encoding(false));
            foreach (string alias in aliases.Keys)
                File.Delete(Path.Combine(output, alias + Extension));
            return (aliases.Count, saved - new FileInfo(aliasPath).Length);
        }
    }
}
