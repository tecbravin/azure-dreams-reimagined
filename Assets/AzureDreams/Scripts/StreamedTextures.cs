using System;
using System.Collections.Generic;
using System.IO;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.IO.Compression;
#endif
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Large Reimagined textures (HD monster atlases + variant masks, interior objects, building
    /// exteriors) live in StreamingAssets/HdArt as gzip-compressed DXT5 mip chains instead of in
    /// Resources, so the WebGL build does not have to download and unpack ~1 GB before the game starts.
    /// Tools/build_streamed_hd_art.py writes the blobs and Resources/Reimagined/hd_streamed.txt, the
    /// manifest of every streamed path (path, width, height, mips, filter, wrap, linear).
    ///
    /// <see cref="AssetMode.Load{T}"/> routes manifest paths here. On WebGL (or with the PlayerPrefs
    /// int "ad_stream_async" = 1) a miss returns null and starts a background download; the caller keeps
    /// its Classic/native art until <see cref="Ready"/> fires. Elsewhere the blob is read from disk
    /// synchronously. <see cref="Prefetch(string)"/> downloads blobs ahead of time and keeps the
    /// compressed bytes, so a later Get can decode without another download.
    ///
    /// Textures are never unloaded while the budget holds. Past it, <see cref="BeginGeneration"/>
    /// (called when an area is torn down) destroys textures that were not requested in the previous
    /// area. Resources.UnloadUnusedAssets must not be relied on: textures bound only through
    /// MaterialPropertyBlocks are not counted as referenced.
    /// </summary>
    public static class StreamedTextures
    {
        public const string Folder = "HdArt";
        public const string AliasFile = "aliases.txt";
        public const string AliasHeader = "# HdArt aliases v1";
        private const string Extension = ".dxt5z";
        private const string ManifestResource = "Reimagined/hd_streamed";
        private const int MaxDownloads = 2;
        private const long PrefetchByteBudget = 32L << 20;
        private const float RetryDelay = 20f;

        private sealed class Info
        {
            internal int width, height, levels;
            internal FilterMode filter;
            internal TextureWrapMode wrap;
            internal bool mips, linear, dxt1; // dxt1: fully opaque texture stored as DXT1 (8 bytes/block), manifest column 8 = "1"
            internal long rawBytes;
        }

        private sealed class Entry
        {
            internal Texture2D texture;
            internal long bytes;
            internal int generation;
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update() => Pump();
        }

        private static Dictionary<string, Info> _manifest;
        private static readonly Dictionary<string, Entry> Loaded = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, byte[]> Prefetched = new(StringComparer.Ordinal);
        private static readonly LinkedList<string> PrefetchOrder = new();
        private static readonly List<string> Pending = new();
        private static string _backgroundPending;
        // Queue and cache keys identify the texture instance. Waiters keep the logical paths
        // used by rooms, portraits and other Ready subscribers.
        private static readonly Dictionary<string, HashSet<string>> Wanted = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, UnityWebRequest> Inflight = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> RetryAfter = new(StringComparer.Ordinal);
        private static readonly Queue<(string path, byte[] blob)> DecodeQueue = new();
        private static readonly List<string> Scratch = new();
        private static readonly HashSet<string> Decoding = new(StringComparer.Ordinal);
#if UNITY_WEBGL && !UNITY_EDITOR
        private static string _brotliPath;
        private static float _brotliDeadline;

        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AzureHdBrotliStart(string url, byte[] input, int length, int expected);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AzureHdBrotliStatus();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AzureHdBrotliTake([System.Runtime.InteropServices.Out] byte[] output, int length);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AzureHdBrotliCancel();
#endif
        private static long _loadedBytes, _prefetchedBytes;
        private static Vector3 _focus;
        private static bool _hasFocus, _moving;
        private static float _focusUpdated, _nextUploadAt, _uploadDeferredAt = -1f;
        private static readonly Dictionary<string, Bounds> Locations = new(StringComparer.Ordinal);

        // Updated by the controller; speculative downloads never create GPU textures.
        internal static void SetFocus(Vector3 position, bool moving, bool outdoors)
        {
            _focus = position; _moving = moving; _hasFocus = outdoors;
            _focusUpdated = Time.unscaledTime;
        }

        internal static bool NearFocus(Bounds bounds, float radius) =>
            _hasFocus && Time.unscaledTime - _focusUpdated < 2f && bounds.SqrDistance(_focus) <= radius * radius;

        internal static void RegisterLocation(string path, Bounds bounds)
        {
            if (!Handles(path)) return;
            string key = CacheKey(path);
            if (Locations.TryGetValue(key, out var existing)) { existing.Encapsulate(bounds); bounds = existing; }
            Locations[key] = bounds;
        }

        private static bool MovementActive => _moving && Time.unscaledTime - _focusUpdated < 2f;
        private static int _generation;
        private static Runner _runner;
        private static bool? _supported;
        private static Dictionary<string, string> _aliases;
        private static Dictionary<string, string> _sharedKeys;
        private static UnityWebRequest _aliasRequest;
        private static float _aliasRetryAt;

        /// <summary>Raised on the main thread after a requested texture finished decoding.</summary>
        public static event Action<string> Ready;

        // Paths whose consumers re-read their art through AssetMode.ArtChanged once a blob has arrived (async mode only).
        private const string ResidentPrefix = "Town/Residents/";
        private static readonly string[] ArtRefreshPrefixes =
            { ResidentPrefix, "Town/Minigames/", "Town/AuraBike/", "Town/Restaurant/", "Town/InteriorProps/" };
        public static bool IsArtRefreshPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            foreach (string prefix in ArtRefreshPrefixes) if (path.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>True while anything is queued, downloading or waiting to be decoded.</summary>
        public static bool IsBusy => Pending.Count > 0 || Inflight.Count > 0 || Decoding.Count > 0;

        public static bool Async => Application.platform == RuntimePlatform.WebGLPlayer ||
                                     PlayerPrefs.GetInt("ad_stream_async", 0) == 1;

        private static long Budget => MobileProfile.Active ? 256L << 20 :
            Application.platform == RuntimePlatform.WebGLPlayer ? 320L << 20 : 3072L << 20;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            _manifest = null;
            Loaded.Clear();
            Prefetched.Clear();
            PrefetchOrder.Clear();
            Pending.Clear();
            _backgroundPending = null;
            Wanted.Clear();
            foreach (var request in Inflight.Values) request.Dispose();
            Inflight.Clear();
            RetryAfter.Clear();
            DecodeQueue.Clear();
            Decoding.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath != null) AzureHdBrotliCancel();
            _brotliPath = null;
#endif
            _loadedBytes = _prefetchedBytes = 0;
            _generation = 0;
            Locations.Clear();
            _hasFocus = _moving = false;
            _nextUploadAt = 0f;
            _uploadDeferredAt = -1f;
            _runner = null;
            _supported = null;
            _aliases = null;
            _sharedKeys = null;
            _aliasRequest?.Dispose();
            _aliasRequest = null;
            _aliasRetryAt = 0;
            _softJob = null;
            _softJobPath = null;
            Ready = null;
        }

        // GPUs without S3TC (most phones in a browser) get the same blobs decoded in software
        // (DxtSoftwareDecoder), so the Redesigned art no longer falls back to Classic there.
        private static bool Supported => _supported ??= true;

        private static void EnsureManifest()
        {
            if (_manifest != null) return;
            _manifest = new Dictionary<string, Info>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>(ManifestResource);
            if (!asset) return;
            foreach (string raw in asset.text.Split('\n'))
            {
                string[] f = raw.TrimEnd('\r').Split('\t');
                if (f.Length < 7) continue;
                var info = new Info
                {
                    width = int.Parse(f[1]), height = int.Parse(f[2]), mips = f[3] == "1",
                    filter = (FilterMode)int.Parse(f[4]),
                    wrap = f[5] == "0" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                    linear = f[6] == "1",
                    dxt1 = f.Length > 7 && f[7] == "1"
                };
                SetMipLayout(info);
                _manifest[f[0]] = info;
            }
            Resources.UnloadAsset(asset);
        }

        private static void SetMipLayout(Info info)
        {
            info.rawBytes = 0;
            info.levels = info.mips ? Mathf.FloorToInt(Mathf.Log(Mathf.Max(info.width, info.height), 2f) + 1e-4f) + 1 : 1;
            for (int level = 0; level < info.levels; level++)
            {
                int w = Mathf.Max(1, info.width >> level), h = Mathf.Max(1, info.height >> level);
                info.rawBytes += (long)((w + 3) / 4) * ((h + 3) / 4) * (info.dxt1 ? 8 : 16);
            }
        }

        /// <summary>True when the path (relative to Resources/Reimagined, no extension) is streamed.</summary>
        public static bool Handles(string path)
        {
            if (string.IsNullOrEmpty(path) || !Supported) return false;
            EnsureManifest();
            return _manifest.ContainsKey(path);
        }

        public static bool IsLoaded(string path) => path != null && Loaded.TryGetValue(CacheKey(path), out var e) && e.texture;

        /// <summary>The decoded texture, or null while it is still downloading (a request is started).</summary>
        public static Texture2D Get(string path)
        {
            if (!Handles(path)) return null;
            string key = CacheKey(path);
            if (Loaded.TryGetValue(key, out var entry))
            {
                if (entry.texture)
                {
                    entry.generation = _generation;
                    return entry.texture;
                }
                _loadedBytes -= entry.bytes;
                Loaded.Remove(key);
            }
            byte[] blob;
            if (Prefetched.TryGetValue(key, out blob))
            {
                DropPrefetched(key);
#if !UNITY_WEBGL || UNITY_EDITOR
                if (!Async && !NeedsWorker(blob)) return DecodeTexture(key, blob);
#endif
                AddWaiter(key, path);
                EnqueueDecode(key, blob);
                return null;
            }
            if (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry) return null;
            if (!Async)
            {
                try { blob = File.ReadAllBytes(FilePath(BlobPath(key))); }
                catch (Exception exception)
                {
                    RetryAfter[key] = Time.unscaledTime + RetryDelay;
                    Debug.LogWarning($"Streamed texture '{path}' could not be read: {exception.Message}");
                    return null;
                }
                return DecodeTexture(key, blob);
            }
            Request(path, urgent: true);
            return null;
        }

        /// <summary>Downloads a blob in the background (WebGL / async mode only) so a later Get is instant.</summary>
        public static void Prefetch(string path)
        {
            if (!Async || !Handles(path)) return;
            string key = CacheKey(path);
            if (Loaded.ContainsKey(key) || Prefetched.ContainsKey(key)) return;
            Request(path, urgent: false);
        }

        /// <summary>Admits one speculative download when ordinary streaming is idle.</summary>
        public static bool TryPrefetchInBackground(string path)
        {
            // Phones: no speculative background downloads (mobile data); art loads when a room needs it.
            if (!Async || !Handles(path) || MobileProfile.Active) return true;
            string key = CacheKey(path);
            if (HasRequestOrBlob(key)) return true;
            if (IsBusy || _backgroundPending != null || MovementActive && Time.unscaledDeltaTime > .025f) return false;
            _backgroundPending = path;
            EnsureRunner();
            return true;
        }

        private static bool HasRequestOrBlob(string key) =>
            Loaded.ContainsKey(key) || Prefetched.ContainsKey(key) ||
            Inflight.ContainsKey(key) || Decoding.Contains(key) || Pending.Contains(key) ||
            (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry);

        /// <summary>Move the destination's pending blobs ahead of any previous room's requests.</summary>
        public static void PrioritizeRoom(string roomPrefix, string activityPrefix)
        {
            if (!Async || !Supported) return;
            EnsureManifest();
            var roomKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in _manifest.Keys)
            {
                if (!path.StartsWith(roomPrefix, StringComparison.Ordinal) &&
                    (activityPrefix == null || !path.StartsWith(activityPrefix, StringComparison.Ordinal))) continue;
                Prefetch(path);
                roomKeys.Add(CacheKey(path));
            }
            var promoted = Pending.FindAll(roomKeys.Contains);
            Pending.RemoveAll(roomKeys.Contains);
            Pending.InsertRange(0, promoted);
        }

        /// <summary>Appends every streamed path that starts with the prefix (for throttled background prefetching).</summary>
        public static void CollectPaths(string prefix, List<string> into)
        {
            if (!Async || !Supported) return;
            EnsureManifest();
            foreach (string path in _manifest.Keys)
                if (path.StartsWith(prefix, StringComparison.Ordinal)) into.Add(path);
        }

        /// <summary>Called when an area is torn down; frees textures not used in the area that just ended.</summary>
        public static void BeginGeneration()
        {
            _generation++;
            Locations.Clear();
            if (_loadedBytes <= Budget) return;
            Scratch.Clear();
            foreach (var pair in Loaded)
                if (pair.Value.generation < _generation - 1) Scratch.Add(pair.Key);
            Scratch.Sort((a, b) => Loaded[a].generation.CompareTo(Loaded[b].generation));
            foreach (string path in Scratch)
            {
                if (_loadedBytes <= Budget) break;
                var entry = Loaded[path];
                if (entry.texture) Object.Destroy(entry.texture);
                _loadedBytes -= entry.bytes;
                Loaded.Remove(path);
            }
            Scratch.Clear();
        }

        // These keys are owned by a cutscene. A shared decoded texture is retained for its other callers.
        internal static void ReleaseExclusive(string path)
        {
            if (!Handles(path)) return;
            string key = CacheKey(path);
            if (key != path || (_sharedKeys != null && _sharedKeys.ContainsValue(key))) return;
            if (Loaded.Remove(key, out var entry))
            {
                _loadedBytes -= entry.bytes;
                if (entry.texture) Object.Destroy(entry.texture);
            }
            DropPrefetched(key);
            if (_backgroundPending == path) _backgroundPending = null;
            Pending.Remove(key);
            Wanted.Remove(key);
            RetryAfter.Remove(key);
            if (Inflight.Remove(key, out var request))
            {
                request.Abort();
                request.Dispose();
            }
            if (!Decoding.Remove(key)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath == key)
            {
                AzureHdBrotliCancel();
                _brotliPath = null;
            }
#endif
            int count = DecodeQueue.Count;
            for (int i = 0; i < count; i++)
            {
                var queued = DecodeQueue.Dequeue();
                if (queued.path != key) DecodeQueue.Enqueue(queued);
            }
        }

        private static string FilePath(string path) =>
            Path.Combine(Application.streamingAssetsPath, Folder, path + Extension);

        private static string BlobPath(string path) =>
            _aliases != null && _aliases.TryGetValue(path, out string canonical) ? canonical : path;

        private static string CacheKey(string path) =>
            _sharedKeys != null && _sharedKeys.TryGetValue(path, out string canonical) ? canonical : path;

        private static bool CanShareTexture(string path, string canonical, Info info, Info target)
        {
            if (info.width != target.width || info.height != target.height || info.mips != target.mips ||
                info.dxt1 != target.dxt1 || info.linear != target.linear || info.filter != target.filter ||
                info.wrap != target.wrap || path.StartsWith("Monsters/", StringComparison.Ordinal) !=
                canonical.StartsWith("Monsters/", StringComparison.Ordinal)) return false;

            // Resident sprite views use the texture name to select their animation bank on a style change.
            bool resident = path.StartsWith(ResidentPrefix, StringComparison.Ordinal);
            return resident == canonical.StartsWith(ResidentPrefix, StringComparison.Ordinal) &&
                (!resident || path.AsSpan(path.LastIndexOf('/') + 1).SequenceEqual(
                    canonical.AsSpan(canonical.LastIndexOf('/') + 1)));
        }

        private static string Url(string file)
        {
            string root = Application.streamingAssetsPath.TrimEnd('/');
            string relative = Folder + "/" + file;
            return root.Contains("://") ? root + "/" + relative : new Uri(Path.Combine(root, relative)).AbsoluteUri;
        }

        private static bool EnsureAliases()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || _aliases != null) return true;
            if (_aliasRequest == null)
            {
                if (Time.unscaledTime < _aliasRetryAt) return false;
                _aliasRequest = UnityWebRequest.Get(Url(AliasFile));
                _aliasRequest.timeout = 20;
                _aliasRequest.SendWebRequest();
                return false;
            }
            if (!_aliasRequest.isDone) return false;

            using var request = _aliasRequest;
            _aliasRequest = null;
            if (request.result == UnityWebRequest.Result.Success && TryReadAliases(request.downloadHandler.text))
                return true;

            Debug.LogWarning($"HD texture aliases could not load: {request.error ?? "invalid table"}");
            _aliasRetryAt = Time.unscaledTime + RetryDelay;
            return false;
        }

        private static bool TryReadAliases(string text)
        {
            string[] lines = text.Split('\n');
            if (lines[0].TrimEnd('\r') != AliasHeader) return false;
            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            var reduced = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] fields = line.Split('\t');
                if (fields.Length == 3 && fields[1] == "@size" && fields[2] == "512")
                {
                    if (!_manifest.TryGetValue(fields[0], out var info) || !CanReduce(info) ||
                        !reduced.Add(fields[0])) return false;
                    continue;
                }
                if (fields.Length != 2 || !_manifest.ContainsKey(fields[0]) ||
                    !_manifest.ContainsKey(fields[1]) || !aliases.TryAdd(fields[0], fields[1]))
                    return false;
            }
            foreach (var alias in aliases)
            {
                if (aliases.ContainsKey(alias.Value) || reduced.Contains(alias.Key)) return false;
                if (reduced.Contains(alias.Value) && !CanReduce(_manifest[alias.Key])) return false;
            }

            foreach (string path in reduced) Reduce(_manifest[path]);
            foreach (var alias in aliases)
                if (reduced.Contains(alias.Value)) Reduce(_manifest[alias.Key]);

            _aliases = aliases;
            _sharedKeys = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (path, canonical) in aliases)
                if (CanShareTexture(path, canonical, _manifest[path], _manifest[canonical]))
                    _sharedKeys.Add(path, canonical);

            // Requests can arrive while the WebGL alias table is downloading. Keep their
            // existing priority order while merging requests that now share an instance.
            var pending = Pending.ToArray();
            var waiters = new List<HashSet<string>>(Wanted.Values);
            Pending.Clear();
            Wanted.Clear();
            var queued = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in pending)
            {
                string key = CacheKey(path);
                if (queued.Add(key)) Pending.Add(key);
            }
            foreach (var paths in waiters)
                foreach (string path in paths) AddWaiter(CacheKey(path), path);
            return true;
        }

        private static bool CanReduce(Info info) =>
            info.width == 1024 && info.height == 1024 && info.mips && info.dxt1 &&
            info.filter == FilterMode.Trilinear;

        private static void Reduce(Info info)
        {
            info.width = info.height = 512;
            SetMipLayout(info);
        }

        private static void AddWaiter(string key, string path)
        {
            if (!Wanted.TryGetValue(key, out var paths))
                Wanted.Add(key, paths = new HashSet<string>(StringComparer.Ordinal));
            paths.Add(path);
        }

        private static void Request(string path, bool urgent)
        {
            string key = CacheKey(path);
            if (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry) return;
            if (_backgroundPending != null && CacheKey(_backgroundPending) == key)
                _backgroundPending = null;
            if (urgent) AddWaiter(key, path);
            if (Decoding.Contains(key) || Inflight.ContainsKey(key)) return;
            int index = Pending.IndexOf(key);
            if (index >= 0)
            {
                if (urgent && index > 0) { Pending.RemoveAt(index); Pending.Insert(0, key); }
                return;
            }
            if (urgent) Pending.Insert(0, key); else Pending.Add(key);
            EnsureRunner();
        }

        private static void EnsureRunner()
        {
            if (_runner) return;
            var go = new GameObject("Streamed textures") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        private static void Pump()
        {
            bool copiedDownload = false;
            if ((Pending.Count > 0 || _backgroundPending != null) && !EnsureAliases()) return;
            while (Inflight.Count < MaxDownloads && Pending.Count > 0 && Decoding.Count < 2)
            {
                int selected = NextPendingIndex();
                string path = Pending[selected];
                Pending.RemoveAt(selected);
                StartDownload(path);
            }
            if (_backgroundPending != null && !IsBusy)
            {
                string key = CacheKey(_backgroundPending);
                _backgroundPending = null;
                if (!HasRequestOrBlob(key)) StartDownload(key, background: true);
            }
            if (Inflight.Count > 0)
            {
                Scratch.Clear();
                foreach (var pair in Inflight) if (pair.Value.isDone) Scratch.Add(pair.Key);
                foreach (string path in Scratch)
                {
                    var request = Inflight[path];
                    Inflight.Remove(path);
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        byte[] blob = request.downloadHandler.data;
                        if (Wanted.ContainsKey(path)) EnqueueDecode(path, blob);
                        else StorePrefetched(path, blob);
                    }
                    else
                    {
                        Wanted.Remove(path);
                        RetryAfter[path] = Time.unscaledTime + RetryDelay;
                        Debug.LogWarning($"Streamed texture '{path}' could not load: {request.error}");
                    }
                    request.Dispose();
                    copiedDownload = true;
                    break; // One completed download/copy per frame; leave other handlers intact.
                }
                Scratch.Clear();
            }
            if (!copiedDownload) PumpDecode(); // Do not copy a completed HTTP payload and upload another atlas in the same frame.
        }

        private static int NextPendingIndex()
        {
            int selected = 0;
            float best = float.MaxValue;
            for (int i = 0; i < Pending.Count; i++)
            {
                string key = Pending[i];
                float rank = Wanted.ContainsKey(key) ? 0f : 1000000f;
                if (_hasFocus && Locations.TryGetValue(key, out var bounds)) rank += Mathf.Min(999999f, bounds.SqrDistance(_focus));
                if (rank >= best) continue;
                best = rank; selected = i;
            }
            return selected;
        }

        private static void StartDownload(string key, bool background = false)
        {
            var request = UnityWebRequest.Get(Url(BlobPath(key) + Extension));
            request.timeout = 90;
            var operation = request.SendWebRequest();
            if (background) operation.priority = -1;
            Inflight[key] = request;
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static bool NeedsWorker(byte[] blob) =>
            blob.Length > 4 && blob[0] == 'A' && blob[1] == 'D' && ((blob[2] == 'B' && blob[3] == 'R') || (blob[2] == 'D' && blob[3] == 'X'));
#endif

        private static void EnqueueDecode(string path, byte[] blob)
        {
            if (!Decoding.Add(path)) return;
            DecodeQueue.Enqueue((path, blob));
            EnsureRunner();
        }

        private static void PumpDecode()
        {
            // Worker completion still allocates/copies/uploads on the main thread. Spread that work
            // while walking, without indefinitely delaying an asset that is already needed on screen.
            if (Time.unscaledTime < _nextUploadAt) return;
            if (MovementActive && Time.unscaledDeltaTime > .025f)
            {
                if (_uploadDeferredAt < 0f) _uploadDeferredAt = Time.unscaledTime;
                if (Time.unscaledTime - _uploadDeferredAt < .5f) return;
            }
            _uploadDeferredAt = -1f;
            if (StepSoftDecode()) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath != null)
            {
                int status = AzureHdBrotliStatus();
                if (status == 0 && Time.unscaledTime < _brotliDeadline) return;
                string finished = _brotliPath;
                _brotliPath = null;
                Texture2D texture = null;
                if (status == 1)
                {
                    var raw = new byte[_manifest[finished].rawBytes];
                    if (AzureHdBrotliTake(raw, raw.Length) == 1) texture = DecodeTexture(finished, raw, isRaw: true, sliced: true);
                    else DecodeFailed(finished, "HD texture worker returned an unexpected result");
                }
                else
                {
                    AzureHdBrotliCancel();
                    DecodeFailed(finished, "HD texture worker failed or timed out");
                }
                if (_softJobPath != finished) FinishDecode(finished, texture);
                _nextUploadAt = Time.unscaledTime + (MovementActive ? .2f : .016f);
                return;
            }
#endif
            if (DecodeQueue.Count == 0) return;
            var (path, blob) = DecodeQueue.Dequeue();
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser worker handles both gzip and the newer encodings. IL2CPP's native
            // GZipStream can trap when a gzip blob reaches it in a release WebGL player.
            _brotliPath = path;
            _brotliDeadline = Time.unscaledTime + 30f;
            AzureHdBrotliStart(Url("brotli-worker.js"), blob, blob.Length, (int)_manifest[path].rawBytes);
#else
            var decoded = DecodeTexture(path, blob, isRaw: false, sliced: true);
            if (_softJobPath != path) FinishDecode(path, decoded);
            _nextUploadAt = Time.unscaledTime + (MovementActive ? .2f : .016f);
#endif
        }

        private static void FinishDecode(string path, Texture2D texture)
        {
            Decoding.Remove(path);
            if (!Wanted.Remove(path, out var paths) || !texture) return;
            foreach (string logicalPath in paths)
            {
                Ready?.Invoke(logicalPath);
            }
        }

        private static void DecodeFailed(string path, string reason)
        {
            RetryAfter[path] = Time.unscaledTime + RetryDelay;
            Debug.LogWarning($"Streamed texture '{path}' could not be decoded: {reason}");
        }

        private static Texture2D DecodeTexture(string path, byte[] blob) => DecodeTexture(path, blob, isRaw: false);

        private static Texture2D DecodeTexture(string path, byte[] blob, bool isRaw, bool sliced = false)
        {
            if (!_manifest.TryGetValue(path, out var info)) return null;
            try
            {
                var raw = blob;
                if (!isRaw)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    DecodeFailed(path, "Compressed texture data must be decoded by the browser worker");
                    return null;
#else
                    raw = new byte[info.rawBytes];
                    using var gzip = new GZipStream(new MemoryStream(blob), CompressionMode.Decompress);
                    int offset = 0;
                    while (offset < raw.Length)
                    {
                        int read = gzip.Read(raw, offset, raw.Length - offset);
                        if (read <= 0) break;
                        offset += read;
                    }
                    if (offset != raw.Length) throw new InvalidDataException($"expected {raw.Length} bytes, got {offset}");
#endif
                }
                if (raw.Length != info.rawBytes) throw new InvalidDataException($"expected {info.rawBytes} bytes, got {raw.Length}");
                bool native = DxtSoftwareDecoder.NativeSupport;
                if (!native && sliced)
                {
                    // Phones: decode over several frames (PumpDecode steps it), register when done.
                    _softJob = new DxtSoftwareDecoder.Job(raw, info.width, info.height, info.levels, info.dxt1, info.linear);
                    _softJobPath = path;
                    return null;
                }
                var texture = native
                    ? new Texture2D(info.width, info.height, info.dxt1 ? TextureFormat.DXT1 : TextureFormat.DXT5, info.mips, info.linear)
                    : DxtSoftwareDecoder.Decode(raw, info.width, info.height, info.levels, info.dxt1, info.linear);
                if (native) texture.LoadRawTextureData(raw);
                return Register(path, info, texture, native);
            }
            catch (Exception exception)
            {
                DecodeFailed(path, exception.Message);
                return null;
            }
        }

        // Software decode in progress (phones), stepped by PumpDecode within a per-frame time budget.
        private static DxtSoftwareDecoder.Job _softJob;
        private static string _softJobPath;
        private const double SoftDecodeBudgetMs = 6.0;

        /// <summary>Steps the sliced decode; true while it still owns the frame's upload slot.</summary>
        private static bool StepSoftDecode()
        {
            if (_softJob == null) return false;
            string path = _softJobPath;
            Texture2D texture = null;
            try
            {
                if (!_softJob.Step(SoftDecodeBudgetMs)) return true;
                texture = Register(path, _manifest[path], _softJob.Texture, native: false);
            }
            catch (Exception exception)
            {
                if (_softJob.Texture) UnityEngine.Object.Destroy(_softJob.Texture);
                DecodeFailed(path, exception.Message);
            }
            _softJob = null;
            _softJobPath = null;
            FinishDecode(path, texture);
            return true;
        }

        private static Texture2D Register(string path, Info info, Texture2D texture, bool native)
        {
            {
                // An ExecuteAlways preview can bind this texture while Unity opens a build scene.
                texture.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                // Resident banks keep the plain bank name so name-based checks (HasHdResidentArt, atlas reuse) still match.
                texture.name = path.StartsWith(ResidentPrefix, StringComparison.Ordinal) ? path.Substring(path.LastIndexOf('/') + 1) : Folder + "/" + path;
                texture.filterMode = info.filter;
                texture.wrapMode = info.wrap;
                // Monster atlases are minified on screen; trilinear mips softened them. Bias toward the sharper level.
                texture.mipMapBias = path.StartsWith("Monsters/", StringComparison.Ordinal) ? -0.75f : 0f;
                texture.Apply(false, true);
                // Software-decoded RGBA32 costs 4x DXT5 (8x DXT1): count what the GPU really holds.
                long bytes = native ? info.rawBytes : info.rawBytes * (info.dxt1 ? 8 : 4);
                Loaded[path] = new Entry { texture = texture, bytes = bytes, generation = _generation };
                _loadedBytes += bytes;
                return texture;
            }
        }

        private static void StorePrefetched(string path, byte[] blob)
        {
            if (Loaded.ContainsKey(path) || Prefetched.ContainsKey(path)) return;
            if (blob.Length > PrefetchByteBudget) return;
            Prefetched[path] = blob;
            PrefetchOrder.AddLast(path);
            _prefetchedBytes += blob.Length;
            while (_prefetchedBytes > PrefetchByteBudget && PrefetchOrder.Count > 1)
                DropPrefetched(PrefetchOrder.First.Value);
        }

        private static void DropPrefetched(string path)
        {
            if (!Prefetched.TryGetValue(path, out var blob)) return;
            _prefetchedBytes -= blob.Length;
            Prefetched.Remove(path);
            PrefetchOrder.Remove(path);
        }
    }
}
