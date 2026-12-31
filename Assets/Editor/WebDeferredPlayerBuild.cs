using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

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
        private const string IndexGuid = "01f87448bb254fa38974549dc6cdd309";
        private const string QuickBuildFolder = "Builds/WebGL/Quick";
        private const string ReleaseBuildFolder = "Builds/WebGL/Release";

        private sealed class StagedAsset
        {
            public string OriginalPath;
            public string StagedPath;
            public string PackedGeometry;
            public string GeometryGuid;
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
            Build(destination, detailed: true);
        }

        // Old copies of the main scene that only the Editor's numpad 5 menu can open.
        private static readonly string[] EditorOnlyScenes = { "Assets/AzureDreams/Scenes/Monsbaiya.unity", "Assets/AzureDreams/Scenes/MonsterTower.unity" };

        internal static string[] PlayerScenes() => EditorBuildSettings.scenes
            .Where(scene => scene.enabled && Array.IndexOf(EditorOnlyScenes, scene.path) < 0).Select(scene => scene.path).ToArray();

#if UNITY_WEBGL
        [MenuItem("Azure Dreams/WebGL/Unity Play/Quick Build")]
        public static void PlayQuickBuild() => BuildNamedPlayer(QuickBuildFolder,
            UnityEditor.WebGL.WasmCodeOptimization.BuildTimes, WebGLCompressionFormat.Gzip, "Quick");

        [MenuItem("Azure Dreams/WebGL/Unity Play/Release Build")]
        private static void ReleaseBuild() => BuildNamedPlayer(ReleaseBuildFolder,
            UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed, WebGLCompressionFormat.Gzip, "Release"); // Brotli: minutes for ~2% smaller data

        private static void BuildNamedPlayer(string relativeFolder, UnityEditor.WebGL.WasmCodeOptimization optimization,
            WebGLCompressionFormat compression, string label)
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
                BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Wait until the Editor is idle before starting a WebGL build.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                throw new InvalidOperationException("Switch to the Web build profile before starting this build.");

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot)) throw new InvalidOperationException("Could not determine project root.");
            string destination = Path.GetFullPath(Path.Combine(projectRoot, relativeFolder));
            string buildsRoot = Path.GetFullPath(Path.Combine(projectRoot, "Builds", "WebGL")) + Path.DirectorySeparatorChar;
            if (!destination.StartsWith(buildsRoot, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Build destination escaped the WebGL build directory.");

            var total = Stopwatch.StartNew();
            var oldOptimization = UnityEditor.WebGL.UserBuildSettings.codeOptimization;
            var oldCompression = PlayerSettings.WebGL.compressionFormat;
            bool oldFallback = PlayerSettings.WebGL.decompressionFallback;
            bool oldProgressive = PlayerSettings.WebGL.progressiveAssetLoading;
            string oldTemplate = PlayerSettings.WebGL.template;
            bool oldHashedNames = PlayerSettings.WebGL.nameFilesAsHashes;
            var oldExceptions = PlayerSettings.WebGL.exceptionSupport;
            var oldSymbols = PlayerSettings.WebGL.debugSymbolMode;
            WebStreamedTextureDeduplication.SmallestDownload = relativeFolder != QuickBuildFolder;
            try
            {
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = optimization;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.decompressionFallback = true;
                // Unity Play needs the traditional single data payload, even on Unity 6.6.
                PlayerSettings.WebGL.progressiveAssetLoading = false;
                PlayerSettings.WebGL.template = "APPLICATION:Default";
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                // The project keeps the crash diagnostics of 2026-12-04 (stack traces, embedded symbols): they slow the
                // link, the download and the game. Every exception is still caught, only without its stack trace.
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
                PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                bool reused = false;
                var report = relativeFolder == QuickBuildFolder
                    ? QuickPlayer(destination, out reused) : BuildScenes(destination, true, true);
                if (reused)
                {
                    SelectPlayOutput(destination);
                    Debug.Log($"[WebGL Quick] Reusing verified player at {destination}");
                    return;
                }
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"{label} build returned {report.summary.result} with {report.summary.totalErrors} errors.");
                if (relativeFolder != QuickBuildFolder) VerifyPlayBundle(destination);
                SelectPlayOutput(destination);
                Debug.Log($"[WebGL {label}] Build ready at {destination}");
            }
            finally
            {
                WebStreamedTextureDeduplication.SmallestDownload = false;
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = oldOptimization;
                PlayerSettings.WebGL.compressionFormat = oldCompression;
                PlayerSettings.WebGL.decompressionFallback = oldFallback;
                PlayerSettings.WebGL.progressiveAssetLoading = oldProgressive;
                PlayerSettings.WebGL.template = oldTemplate;
                PlayerSettings.WebGL.nameFilesAsHashes = oldHashedNames;
                PlayerSettings.WebGL.exceptionSupport = oldExceptions;
                PlayerSettings.WebGL.debugSymbolMode = oldSymbols;
                // The build wrote its temporary values to ProjectSettings.asset, which also signs the Quick cache.
                AssetDatabase.SaveAssets();
                Debug.Log($"[WebGL {label}] Total {total.Elapsed.TotalSeconds:F2}s");
            }
        }


        // Unity Play signs its addresses again on every visit, so the browser never recognised a file it already had:
        // 280 MB were downloaded each time. The loader keeps them under a name made from this stamp of the whole player;
        // another stamp throws the old copies away. A loader still stamped with zeros keeps nothing.
        private const string KeepScript = "Tools/webgl/keep_between_visits.js";
        private static readonly System.Text.RegularExpressions.Regex KeepStamp = new("(?<=stamp=\")[0-9a-f]{32}(?=\",name=\"AzureDreams-)");
        private static readonly System.Text.RegularExpressions.Regex KeepPlace =
            new(@"return new Promise\(function\(\w+,\w+\)\{var \w+;(\w+)\.SystemInfo\.hasWeb");

        private static void KeepBetweenVisits(string root)
        {
            foreach (string loader in Directory.GetFiles(Path.Combine(root, "Build"), "*.loader.js"))
            {
                string code = File.ReadAllText(loader);
                if (KeepStamp.IsMatch(code)) continue;
                var place = KeepPlace.Matches(code);
                if (place.Count != 1)
                {
                    Debug.LogWarning("[WebGL build] Unity's loader changed: Unity Play will download the whole game on every visit.");
                    continue;
                }
                string script = File.ReadAllText(KeepScript).Trim().Replace("(M);", "(" + place[0].Groups[1].Value + ");");
                File.WriteAllText(loader, code.Insert(place[0].Index, script), new System.Text.UTF8Encoding(false));
            }
        }

        private static void StampPlayer(string root)
        {
            var player = new DirectoryInfo(Path.Combine(root, "Build")).GetFiles()
                .Where(file => !file.Name.EndsWith(".loader.js", StringComparison.Ordinal))
                .Concat(new DirectoryInfo(Path.Combine(root, "StreamingAssets")).GetFiles("*", SearchOption.AllDirectories));
            string stamp = Measure("Stamp player", () => FilesKey(player));
            foreach (string loader in Directory.GetFiles(Path.Combine(root, "Build"), "*.loader.js"))
            {
                string code = File.ReadAllText(loader), stamped = KeepStamp.Replace(code, stamp);
                if (stamped != code) File.WriteAllText(loader, stamped, new System.Text.UTF8Encoding(false));
            }
        }

        private static void SelectPlayOutput(string destination)
        {
            StampPlayer(destination);
            EditorUserBuildSettings.SetBuildLocation(BuildTarget.WebGL, destination);
            // An already open Publish window retains its own selection. Never advance its workflow.
            if (Application.isBatchMode) return;
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().FullName != "UnityEditor.WebGL.UnityPlay.UnityPlayUploadWindow") continue;
                try
                {
                    if (SyncPlayWindow(window, destination)) continue;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Unity Play] {ex.GetBaseException().Message}");
                }
                Debug.LogWarning($"[Unity Play] Confira a pasta antes de publicar: {destination}");
            }
        }

        private static bool SyncPlayWindow(EditorWindow window, string destination)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var type = window.GetType();
            var state = type.GetField("m_PublishingState", flags);
            var path = state?.FieldType.GetField("buildOutputPath", flags);
            var step = state?.FieldType.GetField("step", flags);
            var current = state?.GetValue(window);
            if (current == null || path == null) return false;
            bool Matches(object value) => path.GetValue(value) is string selected &&
                !string.IsNullOrEmpty(selected) && Path.GetFullPath(selected) == destination;
            if (Matches(current)) return true;
            if (step?.GetValue(current)?.ToString() != "Start") return false;
            var select = type.GetMethod("SelectCurrentBuild", flags, null, new[] { typeof(string) }, null);
            if (select == null) return false;
            select.Invoke(window, new object[] { destination });
            window.Repaint();
            return Matches(state.GetValue(window));
        }

        private const string PlayValidator = "Tools/validate_unity_play.cjs";

        private static string QuickReceipt(string destination)
        {
            string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Path.Combine(BuildCacheRelativePath, $"quick-v9-{Hash128.Compute(root)}.txt");
        }

        // Quick is the only owner of this receipt. Never reuse it after a failed build.
        private static BuildReport QuickPlayer(string destination, out bool reused)
        {
            reused = false;
            Measure("Quick asset refresh", () => AssetDatabase.Refresh());
            if (EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Finish compiling scripts before running Quick Build.");
            var options = new BuildPlayerOptions
            {
                scenes = PlayerScenes(),
                locationPathName = destination, target = BuildTarget.WebGL, targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.DetailedBuildReport
            };
            if (options.scenes.Length == 0) throw new InvalidOperationException("No enabled WebGL scenes.");
            Directory.CreateDirectory(BuildCacheRelativePath);
            string receipt = QuickReceipt(destination);
            string previous = File.Exists(receipt) ? File.ReadAllText(receipt) : "";
            string bundles = BundleDirectory();
            string streamRoot = Path.Combine(destination, "StreamingAssets");
            // Only file I/O runs off the editor thread. Join before staging or writing any output.
            var prior = previous.Split(new[] { '\n' }, 5);
            bool valid = prior.Length == 5 && prior.Take(4).All(k => k.Length == 32 && k.All(Uri.IsHexDigit));
            var targets = new Dictionary<string, string>(StringComparer.Ordinal);
            var sources = new Dictionary<string, string>(StringComparer.Ordinal);
            var scan = valid && HasQuickFiles(destination)
                ? System.Threading.Tasks.Task.Run(() => Measure("Quick streaming output scan (parallel)", () => ScanOutput(streamRoot, targets))) : null;
            string settings, before, inputs;
            var scriptsList = new List<FileInfo>();
            var media = new List<string>();
            string hdKey = null, imageKey = null;
            try
            {
                settings = Measure("Quick settings", BuildSettingsKey);
                inputs = Measure("Quick input signature", () =>
                    CollectQuickInputs(options, settings, scriptsList, media, out hdKey, out imageKey));
            }
            finally { before = scan?.GetAwaiter().GetResult(); }
            bool eligible = before != null && prior[4].StartsWith(inputs + "\n", StringComparison.Ordinal);
            var keys = Measure("Quick signatures (parallel)", () => ReadSignatures(
                () => FilesKey(scriptsList),
                () => ScanFiles(media.Select(path => new FileInfo(path)), sources),
                () => eligible ? ExportPrefix(inputs, destination, before, prior[4]) : null));
            string scriptsKey = keys[0], mediaKey = keys[1];
            string validator = FileHash(PlayValidator);
            string mediaHeader = mediaKey + "\n" + hdKey + "\n" + imageKey + "\n";
            string header = mediaHeader + validator + "\n";
            bool streamsChanged = valid && !previous.StartsWith(mediaHeader, StringComparison.Ordinal);
            bool Refresh(string prefix) => Measure("Quick media refresh", () => TryRefreshMedia(media, streamRoot, receipt, mediaKey, prefix, scriptsKey,
                header, prior[0] != mediaKey, prior[1] != hdKey, prior[2] != imageKey, sources, targets));
            string reason = !valid ? "receipt absent or malformed" :
                before == null ? "player or aliases absent" : "inputs or settings changed";
            string originalBundles = null;
            if (eligible)
            {
                // A signed export is independent of the temporary bundle workspace.
                // Scripts-only still needs the exact original manifest and products.
                string prefix = keys[2];
                reason = "output changed or invalid receipt";
                var action = QuickAction(prior[4], prefix, scriptsKey);
                if (action == QuickMode.Reuse)
                {
                    // Recheck the existing player when only the acceptance rules changed.
                    if (prior[3] != validator)
                    {
                        VerifyPlayBundle(destination);
                        if (!streamsChanged) File.WriteAllText(receipt, header + prior[4]);
                    }
                    if (!streamsChanged || Refresh(prefix))
                    {
                        reused = true;
                        return null;
                    }
                    reason = "media refresh failed";
                    action = QuickMode.Full;
                }
                originalBundles = prefix.Split('\n')[3];
                if (action == QuickMode.Full) before = null;
                else if (BundleProducts(bundles) != originalBundles)
                {
                    reason = "scripts changed and bundle workspace unavailable or changed";
                    before = null;
                }
                else
                {
                    // Unsupported means the append query is inconclusive. Verify the actual build below.
                    var append = BuildPipeline.BuildCanBeAppended(BuildTarget.WebGL, destination);
                    if (append == CanAppendBuild.No) { reason = "Unity cannot append"; before = null; }
                    Debug.Log($"[WebGL Quick] Append query {append}, requesting {(before == null ? "full" : "scripts only")}.");
                }
            }
            else before = null;
            File.Delete(receipt);
            string after = null;
            BuildReport report = null;
            if (before != null)
            {
                var scripts = options;
                scripts.options |= BuildOptions.BuildScriptsOnly;
                scripts.assetBundleManifestPath = Path.Combine(bundles, "AssetBundles.manifest");
                try
                {
                    report = Measure("Quick scripts only", () => BuildQuickScripts(scripts, streamRoot));
                    if (report != null && report.summary.result == BuildResult.Cancelled) return report;
                    string failure = report == null ? "no report" :
                        report.summary.result != BuildResult.Succeeded ? report.summary.result.ToString() :
                        !report.summary.options.HasFlag(BuildOptions.BuildScriptsOnly) ? "flag not retained" :
                        !HasQuickFiles(destination) || (after = VerifiedStreamKey(destination, null)) == null
                            ? "invalid player files" :
                        after != before ? "StreamingAssets changed" :
                        BundleProducts(bundles) != originalBundles ? "bundle products changed" : null;
                    if (failure != null)
                    {
                        reason = failure;
                        Debug.LogWarning($"[WebGL Quick] Scripts-only rejected ({failure}), retrying full build.");
                        report = null;
                    }
                    else if (streamsChanged)
                    {
                        // The scripts pass must preserve streams and bundles. Sign the new player only after refresh.
                        string updated = QuickPrefixWithProducts(inputs, destination, after, originalBundles);
                        reason = "post-script media refresh failed";
                        if (Refresh(updated))
                        {
                            LogBuildReport(report);
                            return report;
                        }
                        report = null;
                    }
                }
                catch (Exception error) when (error is ArgumentException || error is InvalidOperationException ||
                    error is UnityEditor.Build.BuildFailedException)
                {
                    reason = error.Message;
                    Debug.LogWarning("Retrying full Quick build: " + error.Message);
                    report = null;
                }
            }
            if (report == null)
            {
                Debug.Log("[WebGL Quick] Full build required - " + reason);
                before = after = null;
                report = BuildDeferred(options, settings);
            }
            else
            {
                Debug.Log("[WebGL Quick] Scripts-only build verified.");
                LogBuildReport(report);
            }
            if (report.summary.result == BuildResult.Succeeded)
            {
                if (after == null)
                {
                    if (!HasQuickFiles(destination)) throw new IOException("Missing Quick streaming aliases.");
                    targets.Clear();
                    after = VerifiedStreamKey(destination, targets)
                        ?? throw new InvalidDataException("Invalid Unity Play payload. See file diagnostic above.");
                    VerifyMedia(media, streamRoot, sources, targets);
                }
                // A successful scripts pass already matched the pre-build products byte for byte.
                string products = before != null
                    ? originalBundles : BundleProducts(bundles);
                File.WriteAllText(receipt, header + QuickPrefixWithProducts(inputs, destination, after, products) + scriptsKey);
            }
            return report;
        }

        private const string StreamSource = "Assets/StreamingAssets/";

        private static bool IsLooseMedia(string path)
        {
            if (!path.StartsWith(StreamSource, StringComparison.Ordinal)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" ||
                   ext == ".ogg" || ext == ".mp3" || ext == ".mp4" || ext == ".wav" || ext == ".webm";
        }

        private static string MediaTarget(string root, string source) =>
            Path.Combine(root, source.Substring(StreamSource.Length));

        // Qualify each full export before allowing direct replacement on later runs.
        private static void VerifyMedia(List<string> media, string root,
            Dictionary<string, string> sources, Dictionary<string, string> targets)
        {
            foreach (string source in media)
            {
                string target = Path.GetFullPath(MediaTarget(root, source));
                if (!sources.TryGetValue(Path.GetFullPath(source), out string expected))
                    throw new InvalidDataException($"Missing Quick media source in snapshot: {source}");
                if (!targets.TryGetValue(target, out string actual))
                    throw new InvalidDataException($"Missing Quick media output: {target}");
                if (expected != actual)
                    throw new InvalidDataException($"Quick media content mismatch: {target} (source: {source})");
            }
        }

        private static (int count, long bytes) TemporaryStreamSize(string root)
        {
            int count = 0;
            long bytes = 0;
            foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories))
            {
                count++;
                bytes += file.Length;
            }
            return (count, bytes);
        }

        private static BuildReport BuildQuickScripts(BuildPlayerOptions scripts, string streamRoot)
        {
            // Unity recopies raw StreamingAssets even for scripts-only builds. Keep the verified
            // packed tree (including WebPacks) outside the player while Unity writes its output.
            string saved = scripts.locationPathName + ".streams-" + Guid.NewGuid().ToString("N");
            string raw = saved + ".raw";
            Directory.Move(streamRoot, saved);
            try
            {
                return BuildPipeline.BuildPlayer(scripts);
            }
            finally
            {
                if (Directory.Exists(streamRoot)) Directory.Move(streamRoot, raw);
                Directory.Move(saved, streamRoot);
                if (!Directory.Exists(raw)) Debug.Log("[WebGL Quick] No temporary StreamingAssets produced.");
                else
                {
                    try
                    {
                        var timer = Stopwatch.StartNew();
                        var stats = TemporaryStreamSize(raw);
                        double scanMs = timer.Elapsed.TotalMilliseconds;
                        timer.Restart();
                        Directory.Delete(raw, true);
                        Debug.Log($"[WebGL Quick] Temporary StreamingAssets: {stats.count} files, " +
                            $"{stats.bytes} bytes, inventory {scanMs:F0} ms, cleanup {timer.Elapsed.TotalMilliseconds:F0} ms.");
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        Debug.LogWarning($"[WebGL Quick] Could not clean temporary output {raw}: {e.Message}");
                    }
                }
            }
        }

        private static bool TryRefreshMedia(List<string> media, string root, string receipt,
            string mediaKey, string prefix, string scriptsKey, string header,
            bool looseChanged, bool hdChanged, bool imagesChanged,
            Dictionary<string, string> sources, Dictionary<string, string> targets)
        {
            var staged = new List<(string temp, string target)>();
            try
            {
                if (looseChanged)
                {
                    foreach (string source in media)
                    {
                        string target = MediaTarget(root, source);
                        if (!File.Exists(target)) return false;
                        if (!sources.TryGetValue(Path.GetFullPath(source), out string expected) ||
                            !targets.TryGetValue(Path.GetFullPath(target), out string current)) return false;
                        if (expected == current) continue;
                        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        staged.Add((temp, target));
                        File.Copy(source, temp);
                        var copy = new FileInfo(temp);
                        if ((copy.Length <= HashBlockSize ? FileHash(temp) : LargeFileHash(copy)) != expected) return false;
                    }
                }
                File.Delete(receipt);
                if (hdChanged || imagesChanged)
                    WebStreamedTextureDeduplication.RefreshArt(root, hdChanged);
                foreach (var pair in staged) File.Replace(pair.temp, pair.target, null);
                string[] parts = prefix.Split('\n');
                targets.Clear();
                if (looseChanged)
                {
                    var keys = ReadSignatures(() => ScanOutput(root, targets),
                        () => FilesKey(media.Select(p => new FileInfo(p))));
                    if (keys[1] != mediaKey) return false;
                    VerifyMedia(media, root, sources, targets);
                    parts[1] = keys[0];
                }
                else parts[1] = ScanOutput(root, targets);
                File.WriteAllText(receipt, header + string.Join("\n", parts) + scriptsKey);
                Debug.Log($"[WebGL Quick] Updated streams (loose: {staged.Count}, HD: {hdChanged}, PNG: {imagesChanged}) after validating the player.");
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException ||
                e is InvalidDataException || e is UnityEditor.Build.BuildFailedException || e is System.ComponentModel.Win32Exception)
            {
                Debug.LogWarning("Retrying full Quick build after media update: " + e.Message);
                return false;
            }
            finally
            {
                foreach (var pair in staged) File.Delete(pair.temp);
            }
        }

        private const string LoaderBody = ".then(function(e){return i=e.parsedBody";
        private const string NativeInflate = "/*azure-native-gzip*/";

        /// <summary>
        /// Unity Play does not send Content-Encoding, so Unity's loader unzips the player in JavaScript (about half of
        /// the start-up time). Browsers with DecompressionStream do it natively; any failure keeps Unity's own path.
        /// </summary>
        private static void UseNativeGzip(string root)
        {
            foreach (string loader in Directory.GetFiles(Path.Combine(root, "Build"), "*.loader.js"))
            {
                string code = File.ReadAllText(loader);
                if (code.Contains(NativeInflate)) continue;
                int at = code.IndexOf(LoaderBody, StringComparison.Ordinal);
                if (at < 0 || code.IndexOf(LoaderBody, at + 1, StringComparison.Ordinal) >= 0)
                {
                    Debug.LogWarning("[WebGL build] Unity's loader changed: start-up keeps the slower JavaScript gzip.");
                    continue;
                }
                const string step = ".then(function(r){" + NativeInflate + "var a=r&&r.parsedBody,p=0;" +
                    "if(!a||a[0]!==31||a[1]!==139||typeof DecompressionStream===\"undefined\")return r;" +
                    "try{return new Response(new ReadableStream({pull:function(c){if(p>=a.length)c.close();" +
                    "else{c.enqueue(a.subarray(p,p+1048576));p+=1048576}}}).pipeThrough(new DecompressionStream(\"gzip\")))" +
                    ".arrayBuffer().then(function(b){return{parsedBody:new Uint8Array(b)}},function(){return r})}catch(x){return r}})";
                File.WriteAllText(loader, code.Insert(at, step), new System.Text.UTF8Encoding(false));
            }
        }

        private static void VerifyPlayBundle(string root)
        {
            if (!HasPlayBundle(root))
                throw new InvalidDataException("Unity Play validation failed. Check the preceding file diagnostic.");
        }

        private static bool HasPlayBundle(string root)
        {
            UseNativeGzip(root);
            KeepBetweenVisits(root);
            return Measure("Verify Unity Play payload", () =>
            {
                var info = new ProcessStartInfo
                {
                    FileName = WebStreamedTextureDeduplication.WebNode(),
                    Arguments = $"\"{Path.GetFullPath(PlayValidator)}\" \"{Path.GetFullPath(root)}\"",
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
                };
                using var process = Process.Start(info);
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (!string.IsNullOrWhiteSpace(error)) Debug.LogWarning("[Unity Play] " + error.Trim());
                return process.ExitCode == 0;
            });
        }

        private static bool HasQuickFiles(string root) =>
            File.Exists(Path.Combine(root, "index.html")) &&
            Directory.Exists(Path.Combine(root, "Build")) &&
            File.Exists(Path.Combine(root, "StreamingAssets", "HdArt", "aliases.txt"));

        private enum QuickMode { Full, ScriptsOnly, Reuse }

        private static QuickMode QuickAction(string previous, string prefix, string scriptsKey)
        {
            if (previous.Length != prefix.Length + 32 || prefix.Contains("missing") ||
                !previous.StartsWith(prefix, StringComparison.Ordinal) ||
                !previous.Skip(prefix.Length).All(Uri.IsHexDigit))
                return QuickMode.Full;
            return previous == prefix + scriptsKey ? QuickMode.Reuse : QuickMode.ScriptsOnly;
        }

        private static string ExportPrefix(string inputs, string root, string streamKey, string previous)
        {
            var fields = previous.Split('\n');
            string products = fields.Length == 5 && fields[3].Length == 32 && fields[3].All(Uri.IsHexDigit)
                ? fields[3] : "missing";
            return QuickPrefixWithProducts(inputs, root, streamKey, products);
        }

        private static string QuickPrefixWithProducts(string inputs, string root, string streamKey, string products)
        {
            var directory = new DirectoryInfo(root);
            // Publish copies this file after the build. Only the exact root copy is incidental.
            var projectVersion = new FileInfo("ProjectSettings/ProjectVersion.txt");
            bool IsPublishCopy(FileInfo file) =>
                file.Name == "ProjectVersion.txt" && projectVersion.Exists &&
                file.Length == projectVersion.Length &&
                File.ReadAllBytes(file.FullName).SequenceEqual(File.ReadAllBytes(projectVersion.FullName));
            var other = directory.GetFiles().Where(file => !IsPublishCopy(file)).Concat(directory.GetDirectories()
                .Where(d => d.Name != "StreamingAssets")
                .SelectMany(d => d.GetFiles("*", SearchOption.AllDirectories))).ToArray();
            // The stamp is written after this signature: the loader counts without it.
            static bool IsLoader(FileInfo file) => file.Name.EndsWith(".loader.js", StringComparison.Ordinal);
            string loaders = string.Concat(other.Where(IsLoader).Select(file => KeepStamp.Replace(File.ReadAllText(file.FullName), "")));
            string player = Hash128.Compute(FilesKey(other.Where(file => !IsLoader(file))) + loaders).ToString();
            return string.Join("\n", inputs, streamKey, player, products, "");
        }

        private static string PlayerInputs(BuildPlayerOptions options, string settings)
            => CollectQuickInputs(options, settings, new List<FileInfo>(), new List<string>(), out _, out _);

        private static bool IsPackedImage(string path) =>
            path.EndsWith(".png", StringComparison.Ordinal) &&
            (path.StartsWith(StreamSource + "Media/Portraits/Dialogue/", StringComparison.Ordinal) ||
             path.StartsWith(StreamSource + "Media/Reimagined/Portraits/Dialogue/", StringComparison.Ordinal) ||
             path.StartsWith(StreamSource + "Media/Reimagined/GroundItems/", StringComparison.Ordinal) ||
             path.StartsWith(StreamSource + "Monsters/Community/", StringComparison.Ordinal));

        // Only these standalone notes are excluded. Keep dependency hashes on all player assets.
        private static bool IsBuildNote(string path) => path is
            "Assets/Tests/AssetIntegrationVerificationReport.md" or
            "Assets/Tests/ManualAssetVerificationChecklist.md" or
            "Assets/AzureDreams/Sprites/DungeonCreatures/README.md" or
            "Assets/AzureDreams/ASSET_MANIFEST.md" or
            "Assets/AzureDreams/Animations/README.md" or
            "Assets/AzureDreams/TOWN_PORT_STATUS.md" or
            "Assets/AzureDreams/Shaders/PS1Enhancements.md";

        private static string CollectQuickInputs(BuildPlayerOptions options, string settings,
            List<FileInfo> scripts, List<string> media, out string hdKey, out string imageKey)
        {
            var hd = new System.Text.StringBuilder();
            var images = new System.Text.StringBuilder();
            var metadata = new List<FileInfo>();
            var key = new System.Text.StringBuilder(settings).AppendLine(options.locationPathName)
                .AppendLine(options.options.ToString()).AppendLine(options.subtarget.ToString())
                .AppendLine(UnityEditor.WebGL.UserBuildSettings.codeOptimization.ToString())
                .AppendLine(PlayerSettings.WebGL.decompressionFallback.ToString())
                .AppendLine(PlayerSettings.WebGL.nameFilesAsHashes.ToString())
                .AppendLine(PlayerSettings.WebGL.exceptionSupport.ToString())
                .AppendLine(PlayerSettings.WebGL.debugSymbolMode.ToString())
                .AppendLine(string.Join("\n", options.scenes));
            var paths = AssetDatabase.GetAllAssetPaths()
                .Where(x => x.StartsWith("Assets/", StringComparison.Ordinal) && !IsBuildNote(x) && !AssetDatabase.IsValidFolder(x))
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            // Batch the reads, but append hashes in their original receipt positions.
            var looseHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            ScanFiles(paths.Where(x => IsLooseMedia(x) && !IsPackedImage(x))
                .Select(x => new FileInfo(x + ".meta")), looseHashes);
            foreach (string file in paths)
            {
                key.AppendLine(file);
                // Code changes may reuse player data, but script identities and field layouts must match.
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    scripts.Add(new FileInfo(file));
                    key.AppendLine(AssetDatabase.AssetPathToGUID(file));
                }
                else if (IsPackedImage(file) || (file.StartsWith(StreamSource + "HdArt/", StringComparison.Ordinal) &&
                         file.EndsWith(".dxt5z", StringComparison.Ordinal)))
                {
                    // Keep topology and import settings in the full-build key. Only content can change independently.
                    metadata.Add(new FileInfo(file + ".meta"));
                    var group = IsPackedImage(file) ? images : hd;
                    var hash = AssetDatabase.GetAssetDependencyHash(file);
                    group.AppendLine(file).AppendLine(hash.isValid ? hash.ToString() : FileHash(file));
                }
                else if (IsLooseMedia(file))
                {
                    media.Add(file);
                    key.AppendLine(looseHashes[Path.GetFullPath(file + ".meta")]);
                }
                else key.AppendLine(AssetDatabase.GetAssetDependencyHash(file).ToString());
            }
            hdKey = Hash128.Compute(hd.ToString()).ToString();
            imageKey = Hash128.Compute(images.ToString()).ToString();
            key.AppendLine(ScanOrderedFiles(metadata, null, true));
            foreach (string file in Directory.GetFiles("Tools", "*.cjs")
                         .Where(path => Path.GetFileName(path) != Path.GetFileName(PlayValidator))
                         .Concat(new[] {"Tools/webgl_hd_texture_worker.js", KeepScript})
                         .OrderBy(x => x, StringComparer.Ordinal))
                key.AppendLine(file).AppendLine(FileHash(file));
            return Hash128.Compute(key.ToString()).ToString();
        }
#endif

        private static IEnumerable<FileInfo> PackageInputs()
        {
            var root = new DirectoryInfo("Packages");
            foreach (var file in root.GetFiles()) yield return file;
            foreach (var package in root.GetDirectories())
            {
                bool filtered = package.Name == "com.unity.inputsystem" || package.Name == "com.unity.pipeline";
                foreach (var file in package.GetFiles()) yield return file;
                foreach (var folder in package.GetDirectories())
                {
                    if (filtered && (folder.Name == "Documentation~" || folder.Name == "Samples~")) continue;
                    foreach (var file in folder.GetFiles("*", SearchOption.AllDirectories)) yield return file;
                }
            }
        }

        private static string BuildSettingsKey()
        {
            var key = new System.Text.StringBuilder(Application.unityVersion)
                .AppendLine(typeof(WebDeferredPlayerBuild).Module.ModuleVersionId.ToString())
                .AppendLine(EditorUserBuildSettings.webGLBuildSubtarget.ToString())
                .AppendLine(PlayerSettings.WebGL.compressionFormat.ToString())
                .AppendLine(PlayerSettings.WebGL.template)
                .AppendLine(PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.WebGL));
            key.AppendLine(ScanOrderedFiles(PackageInputs(), null, true));
            foreach (string file in Directory.GetFiles("ProjectSettings", "*", SearchOption.AllDirectories)
                         .Where(x => x.Replace('\\', '/') != "ProjectSettings/ProjectSettings.asset.before-diag")
                         .OrderBy(x => x, StringComparer.Ordinal))
                key.AppendLine(file).AppendLine(FileHash(file));
            key.Append(ScriptLayout());
            return Hash128.Compute(key.ToString()).ToString();
        }

        // Only reflection metadata is immutable for the lifetime of these assemblies.
        private static HashSet<System.Reflection.Assembly> layoutAssemblies;
        private static string cachedLayout;

        private static string ScriptLayout()
        {
            var assemblies = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
                .Where(a => a.GetName().Name.StartsWith("AzureDreams.", StringComparison.Ordinal)).ToHashSet();
            if (layoutAssemblies != null && layoutAssemblies.SetEquals(assemblies)) return cachedLayout;

            var key = new System.Text.StringBuilder();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var type in TypeCache.GetTypesDerivedFrom<object>()
                         .Where(t => assemblies.Contains(t.Assembly))
                         .OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)) continue;
                key.AppendLine(type.AssemblyQualifiedName).AppendLine(type.BaseType?.FullName);
                foreach (var field in type.GetFields(flags))
                    key.AppendLine(field.ToString()).AppendLine(field.Attributes.ToString())
                        .AppendLine(string.Join(",", field.CustomAttributes.Select(a => a.ToString())));
            }
            cachedLayout = key.ToString();
            layoutAssemblies = assemblies.Any(a => a.IsDynamic) ? null : assemblies;
            return cachedLayout;
        }

        private static string FileHash(string path) => Hash128.Compute(File.ReadAllBytes(path)).ToString();

#if UNITY_WEBGL // the player checks above exist only on the Web platform
        // Join even on validation failure before a retry can replace the player.
        private static string VerifiedStreamKey(string destination, Dictionary<string, string> targets)
        {
            string root = Path.Combine(destination, "StreamingAssets");
            var scan = System.Threading.Tasks.Task.Run(() =>
                Measure("Sign StreamingAssets (parallel)", () => ScanOutput(root, targets)));
            bool valid;
            string key;
            try { valid = HasPlayBundle(destination); }
            finally { key = scan.GetAwaiter().GetResult(); }
            return valid ? key : null;
        }
#endif

        private const int HashBlockSize = 4 * 1024 * 1024;

        // Shared pools on some Editor runtimes discard arrays larger than 1 MiB.
        private static readonly System.Buffers.ArrayPool<byte> HashBuffers =
            System.Buffers.ArrayPool<byte>.Create(HashBlockSize, 2);

        private static string LargeFileHash(FileInfo file)
        {
            byte[] buffer = HashBuffers.Rent(HashBlockSize);
            try
            {
                using var stream = file.OpenRead();
                var hash = new Hash128();
                while (stream.Position < stream.Length)
                {
                    int size = (int)Math.Min(HashBlockSize, stream.Length - stream.Position);
                    int offset = 0;
                    while (offset < size)
                    {
                        int read = stream.Read(buffer, offset, size - offset);
                        if (read == 0) throw new EndOfStreamException(file.FullName);
                        offset += read;
                    }
                    hash.Append(buffer, 0, size);
                }
                return hash.ToString();
            }
            finally { HashBuffers.Return(buffer); }
        }

        private static string ScanOutput(string directory, Dictionary<string, string> hashes)
            => ScanFiles(new DirectoryInfo(directory).GetFiles("*", SearchOption.AllDirectories), hashes);

        // Independent file reads only. Join every reader, even on failure, before changing the output.
        private static string[] ReadSignatures(params Func<string>[] readers)
        {
            var tasks = readers.Select(read => System.Threading.Tasks.Task.Run(read)).ToArray();
            return System.Threading.Tasks.Task.WhenAll(tasks).GetAwaiter().GetResult();
        }

        private static string FilesKey(IEnumerable<FileInfo> files) => ScanFiles(files, null);

        private static string ScanFiles(IEnumerable<FileInfo> files, Dictionary<string, string> snapshot)
            => ScanOrderedFiles(files, snapshot, false);

        private static string ScanOrderedFiles(IEnumerable<FileInfo> files, Dictionary<string, string> snapshot,
            bool allowWideBatch)
        {
            var ordered = files.OrderBy(f => f.FullName, StringComparer.Ordinal).ToArray();
            var hashes = new string[ordered.Length];
            var large = new List<int>();
            int aboveOneMiB = 0;
            for (int i = 0; i < ordered.Length; i++)
            {
                long length = ordered[i].Length;
                if (length > 1024 * 1024) aboveOneMiB++;
                if (length > HashBlockSize) large.Add(i);
            }
            // Only widen large batches of small package or metadata files.
            int limit = allowWideBatch && ordered.Length >= 1024 && aboveOneMiB <= 2 ? 8 : 4;
            int workers = Math.Min(limit, Environment.ProcessorCount);
            var parallel = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers };
            int next = -1;
            System.Threading.Tasks.Parallel.For(0, Math.Min(workers, ordered.Length), parallel, worker =>
            {
                // One worker streams the large files while the others handle small ones.
                if (worker == 0)
                    foreach (int index in large)
                        hashes[index] = LargeFileHash(ordered[index]);
                byte[] scratch = null;
                System.Buffers.ArrayPool<byte> owner = null;
                try
                {
                    int i;
                    while ((i = System.Threading.Interlocked.Increment(ref next)) < ordered.Length)
                    {
                        var file = ordered[i];
                        if (file.Length > HashBlockSize) continue;
                        int length = (int)file.Length;
                        if (scratch == null || scratch.Length < length)
                        {
                            var pool = length > 1024 * 1024 ? HashBuffers : System.Buffers.ArrayPool<byte>.Shared;
                            var larger = pool.Rent(Math.Max(4096, length));
                            if (scratch != null) owner.Return(scratch);
                            owner = pool;
                            scratch = larger;
                        }
                        using var stream = file.OpenRead();
                        int offset = 0;
                        while (offset < length)
                        {
                            int read = stream.Read(scratch, offset, length - offset);
                            if (read == 0) throw new EndOfStreamException(file.FullName);
                            offset += read;
                        }
                        if (stream.Length != length) throw new IOException("File changed during scan: " + file.FullName);
                        hashes[i] = Hash128.Compute(scratch, 0, length).ToString();
                    }
                }
                finally
                {
                    if (scratch != null) owner.Return(scratch);
                }
            });
            var key = new System.Text.StringBuilder();
            for (int i = 0; i < ordered.Length; i++)
            {
                var file = ordered[i];
                if (snapshot != null) snapshot.Add(file.FullName, hashes[i]);
                key.AppendLine(file.FullName).AppendLine(file.Length.ToString()).AppendLine(hashes[i]);
            }
            return Hash128.Compute(key.ToString()).ToString();
        }

        private static string BundleDirectory() => Path.GetFullPath(Path.Combine(BuildCacheRelativePath,
            "Incremental", Application.unityVersion + "-WebGL-ChunkBasedCompression-v1", "AssetBundles"));

        private static string BundleProducts(string root)
        {
            var files = new[] { "AssetBundles.manifest", "deferred-resource-packs.json" }.Concat(WebDeferredResourcePacks.AllPacks);
            var products = files.Select(name => new FileInfo(Path.Combine(root, name))).ToArray();
            return products.All(file => file.Exists && file.Length > 0) ? FilesKey(products) : "missing";
        }

        private static string BundleMissReason(string directory, string stamp, string inputs)
        {
            if (!File.Exists(stamp)) return "no cache receipt";
            string previous = File.ReadAllText(stamp);
            if (!previous.StartsWith(inputs + "\n", StringComparison.Ordinal))
                return "dependencies or settings changed";
            string products = BundleProducts(directory);
            return products != "missing" && previous == inputs + "\n" + products
                ? null : "missing or modified products";
        }

        private static bool PrepareBundles(string directory, string settings)
        {
            string stamp = Path.Combine(Path.GetDirectoryName(directory), "bundles-v2.txt");
            string inputs = null;
            string reason = "uncached build";
            WebStreamedTextureDeduplication.Preflight(() =>
            {
                if (settings == null) return;
                inputs = settings + WebDeferredResourcePacks.DependencyKey();
                reason = BundleMissReason(directory, stamp, inputs);
            });
            // No writes to bundles or staging until the HD checker has succeeded.
            if (reason == null)
            {
                Debug.Log("[WebGL build] Reusing verified bundles from " + directory);
                return true;
            }
            Debug.Log("[WebGL build] Rebuilding bundles - " + reason);
            File.Delete(stamp);
            Measure("Build resource bundles", () => WebDeferredResourcePacks.BuildBundles(directory));
            if (inputs != null)
            {
                string products = BundleProducts(directory);
                if (products == "missing") throw new IOException("Incomplete WebGL bundle output.");
                File.WriteAllText(stamp, inputs + "\n" + products);
            }
            return false;
        }


        /// <summary>Builds the enabled WebGL scenes into a player folder.</summary>
        public static BuildReport Build(string destination, bool detailed = false) =>
            BuildScenes(destination, detailed, false);

        private static BuildReport BuildScenes(string destination, bool detailed, bool release)
        {
            if (string.IsNullOrWhiteSpace(destination))
                throw new ArgumentException("A WebGL build destination is required.", nameof(destination));

            string[] scenes = PlayerScenes();
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled scenes are configured for the player build.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.GetFullPath(destination),
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = detailed ? BuildOptions.DetailedBuildReport : BuildOptions.None
            };
            if (!release) return Build(options);
            Debug.Log("[WebGL Release] Full player requested, checking cached resource bundles.");
            return BuildDeferred(options, Measure("Release settings", BuildSettingsKey), true);
        }

        /// <summary>
        /// Builds the provided WebGL player options with Resources-backed packs removed from
        /// the generated player data. This method never publishes or deploys the result.
        /// </summary>
        internal static BuildReport Build(BuildPlayerOptions options) => BuildDeferred(options, null);

        private static BuildReport BuildDeferred(BuildPlayerOptions options, string settings, bool release = false)
        {
            if (options.target != BuildTarget.WebGL)
                throw new ArgumentException("Deferred resource packs are currently configured for WebGL builds only.", nameof(options));
            if (string.IsNullOrWhiteSpace(options.locationPathName))
                throw new ArgumentException("BuildPlayerOptions.locationPathName is required.", nameof(options));
            if (Active) throw new InvalidOperationException("A deferred WebGL build is already active.");

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot)) throw new InvalidOperationException("Could not determine project root.");
            string indexFullPath = Path.GetFullPath(Path.Combine(projectRoot, DeferredIndexDiskPath));
            string bundleOutput = release
                ? Path.Combine(Path.GetDirectoryName(BundleDirectory()), "Release", "AssetBundles")
                : BundleDirectory();
            Directory.CreateDirectory(bundleOutput);

            var stagedAssets = new List<StagedAsset>();
            bool indexCreated = false;
            BuildReport report = null;
            Exception buildException = null;
            string originalManifestPath = options.assetBundleManifestPath;
            StagedRoot = "Assets/AzureDreams/WebPackStaging-" + Guid.NewGuid().ToString("N");

            try
            {
                Measure("Web HD preflight and resource bundles", () => PrepareBundles(bundleOutput, settings));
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
                string owner = AssetDatabase.GUIDToAssetPath(IndexGuid);
                if (!string.IsNullOrEmpty(owner) && owner != DeferredIndexAssetPath)
                    throw new IOException("Reserved WebGL index GUID is already in use by " + owner);
                File.WriteAllText(indexFullPath + ".meta", "fileFormatVersion: 2\nguid: " + IndexGuid +
                    "\nTextScriptImporter:\n  externalObjects: {}\n");
                // Import the index with the staged sources in one synchronous refresh.

                if (Directory.Exists(StagedRoot))
                    throw new IOException("Resources staging path already exists: " + StagedRoot);
                Directory.CreateDirectory(StagedRoot);
                Measure("Stage resources and refresh", () => MoveResourceSources(stagedAssets, generatedIndexPath));

                options.assetBundleManifestPath = bundleManifestPath;
                if (AssetDatabase.AssetPathToGUID(DeferredIndexAssetPath) != IndexGuid ||
                    !AssetDatabase.LoadMainAssetAtPath(DeferredIndexAssetPath))
                    throw new InvalidOperationException("Staging refresh did not import the WebGL resource index.");
                Active = true;
                var playerOptions = options;
                report = Measure("Build WebGL player", () => BuildPipeline.BuildPlayer(playerOptions));
                Active = false;
                if (report == null) throw new InvalidOperationException("Unity returned no BuildReport for the WebGL player build.");

                LogBuildReport(report);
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
                Exception restoreException = Measure("Restore resources and refresh", () => RestoreResourceSources(stagedAssets));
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

        private static T Measure<T>(string phase, Func<T> action)
        {
            var timer = Stopwatch.StartNew();
            try { return action(); }
            finally { Debug.Log($"[WebGL build] {phase}: {timer.Elapsed.TotalSeconds:F2}s"); }
        }

        private static void Measure(string phase, Action action)
        {
            Measure(phase, () => { action(); return true; });
        }

        private static void LogBuildReport(BuildReport report)
        {
            Debug.Log($"[WebGL build] {report.summary.result}: {report.summary.totalTime.TotalSeconds:F2}s, {report.summary.totalSize} bytes");
            var summary = new System.Text.StringBuilder();
            foreach (var step in report.steps)
                if (step.duration.TotalMilliseconds >= 100)
                    summary.AppendLine($"depth={step.depth} {step.name}: {step.duration.TotalSeconds:F2}s");
            Debug.Log("[WebGL build steps >= 100 ms]\n" + summary);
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

            // Freeze leaf groups before moving them. A moved child must not make its parent eligible.
            foreach (string source in StageUnits(sourcePaths).ToArray())
            {
                string destination = StagedRoot + "/" + source[ResourceRoot.Length..];
                MoveAssetFiles(source, destination);
                stagedAssets.Add(new StagedAsset { OriginalPath = source, StagedPath = destination });
            }
            StageGeometry(stagedAssets, ResourceRoot + "Town/Interiors", StagedRoot);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var staged in stagedAssets)
                if (staged.PackedGeometry != null &&
                    (!AssetDatabase.LoadAssetAtPath<TextAsset>(staged.PackedGeometry) ||
                     AssetDatabase.AssetPathToGUID(staged.PackedGeometry) != staged.GeometryGuid))
                    throw new IOException("Interior reference changed: " + staged.PackedGeometry);
        }

        // Keep the original file and meta together outside Unity import until the build finally restores them.
        private static void StageGeometry(List<StagedAsset> stagedAssets, string root, string staging)
        {
            foreach (string file in Directory.GetFiles(root, "geometry.json", SearchOption.AllDirectories))
            {
                string source = file.Replace('\\', '/');
                string packed = Path.ChangeExtension(source, ".bytes");
                if (File.Exists(packed) || File.Exists(packed + ".meta"))
                    throw new IOException("Refusing to replace " + packed);
                byte[] data = TownInteriorScene.PackGeometry(File.ReadAllText(source));
                var item = new StagedAsset { OriginalPath = source, GeometryGuid = AssetDatabase.AssetPathToGUID(source),
                    StagedPath = staging + "/Geometry~" + source[root.Length..], PackedGeometry = packed };
                MoveAssetFiles(source, item.StagedPath);
                stagedAssets.Add(item);
                File.WriteAllBytes(packed, data);
                File.Copy(item.StagedPath + ".meta", packed + ".meta");
            }
        }

        private static IEnumerable<string> StageUnits(IEnumerable<string> sources)
        {
            foreach (var group in sources.GroupBy(p => Path.GetDirectoryName(p).Replace('\\', '/')))
            {
                string folder = group.Key;
                var expected = new HashSet<string>(group.SelectMany(p => new[] {p, p + ".meta"}), StringComparer.Ordinal);
                if (expected.Count > 2 && folder + "/" != ResourceRoot && File.Exists(folder + ".meta") &&
                    (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0 &&
                    expected.SetEquals(Directory.EnumerateFileSystemEntries(folder).Select(p => p.Replace('\\', '/'))) &&
                    expected.All(p => (File.GetAttributes(p) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0))
                    yield return folder;
                else foreach (string file in group) yield return file;
            }
        }

        private static void MoveAssetFiles(string source, string destination)
        {
            string sourceMeta = source + ".meta";
            bool folder = Directory.Exists(source);
            if ((!folder && !File.Exists(source)) || !File.Exists(sourceMeta))
                throw new IOException("Deferred resource or its meta is missing: " + source);

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            if (folder) Directory.Move(source, destination);
            else File.Move(source, destination);
            try
            {
                File.Move(sourceMeta, destination + ".meta");
            }
            catch
            {
                if (folder) Directory.Move(destination, source);
                else File.Move(destination, source);
                throw;
            }
        }

        private static Exception RestoreResourceSources(List<StagedAsset> stagedAssets)
        {
            var errors = new List<Exception>();
            for (int index = stagedAssets.Count - 1; index >= 0; index--)
            {
                var staged = stagedAssets[index];
                try
                {
                    if (staged.PackedGeometry != null)
                    {
                        File.Delete(staged.PackedGeometry);
                        File.Delete(staged.PackedGeometry + ".meta");
                    }
                    MoveAssetFiles(staged.StagedPath, staged.OriginalPath);
                }
                catch (Exception error) { errors.Add(error); }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return errors.Count == 0 ? null : new AggregateException(errors);
        }

        private static void CopyPacksToBuildOutput(string bundleOutput, string playerDestination)
        {
            string targetRoot = Path.Combine(Path.GetFullPath(playerDestination), "StreamingAssets", "WebPacks");
            Directory.CreateDirectory(targetRoot);
            foreach (string pack in WebDeferredResourcePacks.AllPacks)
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
