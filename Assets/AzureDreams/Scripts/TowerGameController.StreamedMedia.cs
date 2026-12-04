using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Sized for modern hardware: Reimagined portraits are ~1024x1536 (~6 MB decoded) and some
        // animate over 6 frames. The old 8 entries / 32 MB held about 5 of them, so an animated
        // portrait plus the other speaker evicted and re-downloaded frames mid-conversation.
        // Textures are nonReadable (GPU copy only), so this is mostly video memory.
        private const int PortraitCacheSize = 24;
        private const long ImageCacheBytes = 128L * 1024 * 1024;
        private long _streamedImageBytes;
        private readonly Dictionary<string, string> _resolvedImagePaths = new();
        private readonly Dictionary<string, Texture2D> _streamedPortraits = new();
        private readonly LinkedList<string> _portraitLru = new();
        private readonly Dictionary<string, float> _portraitRetryAfter = new();
        private readonly Dictionary<string, UnityWebRequest> _portraitRequests = new();
        private static Dictionary<string, string> _plainImageAliases;
        private static UnityWebRequest _plainImageAliasRequest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlainImageAliases()
        {
            _plainImageAliasRequest?.Dispose();
            _plainImageAliasRequest = null;
            _plainImageAliases = null;
        }

        private static bool IsAliasableImage(string path) =>
            path.EndsWith(".png", System.StringComparison.Ordinal) &&
            (path.StartsWith("Portraits/Dialogue/", System.StringComparison.Ordinal) ||
             path.StartsWith("Reimagined/Portraits/Dialogue/", System.StringComparison.Ordinal) ||
             path.StartsWith("Reimagined/GroundItems/", System.StringComparison.Ordinal));

        private static Dictionary<string, string> ReadPlainImageAliases(string text)
        {
            var result = new Dictionary<string, string>(System.StringComparer.Ordinal);
            using var reader = new StringReader(text);
            if (reader.ReadLine() != "# Media image aliases v1") return result;
            while (reader.ReadLine() is string line)
            {
                if (line.Length == 0) continue;
                string[] row = line.Split('\t');
                if (row.Length != 2 || !IsAliasableImage(row[0]) || !IsAliasableImage(row[1]) ||
                    !System.Array.TrueForAll(row, path => path.IndexOfAny(new[]{'\\', ':', '?', '#', '%'}) < 0 &&
                        !System.Array.Exists(path.Split('/'), part => part is "" or "." or "..")) ||
                    !result.TryAdd(row[0], row[1])) return new Dictionary<string, string>();
            }
            foreach (string target in result.Values)
                if (result.ContainsKey(target)) return new Dictionary<string, string>();
            return result;
        }

        // The table is generated from the final WebGL output. Local editor and desktop files
        // keep their logical paths. A missing table also permits serving an older full export.
        private static bool TryResolvePlainImage(string logical, out string file)
        {
            file = logical;
            if (Application.platform != RuntimePlatform.WebGLPlayer || !IsAliasableImage(logical)) return true;
            if (_plainImageAliases == null)
            {
                if (_plainImageAliasRequest == null)
                {
                    _plainImageAliasRequest = UnityWebRequest.Get(StreamedMediaUrl("image-aliases.txt"));
                    _plainImageAliasRequest.timeout = 10;
                    _plainImageAliasRequest.SendWebRequest();
                    return false;
                }
                if (!_plainImageAliasRequest.isDone) return false;
                using var request = _plainImageAliasRequest;
                _plainImageAliasRequest = null;
                _plainImageAliases = request.result == UnityWebRequest.Result.Success
                    ? ReadPlainImageAliases(request.downloadHandler.text)
                    : new Dictionary<string, string>();
            }
            if (_plainImageAliases.TryGetValue(logical, out string canonical)) file = canonical;
            return true;
        }

        private static string StreamedMediaUrl(string relativePath, bool fromStreamingAssetsRoot = false)
        {
            string root = Application.streamingAssetsPath.TrimEnd('/');
            string path = fromStreamingAssetsRoot ? relativePath : "Media/" + relativePath;
            if (root.Contains("://")) return root + "/" + path;
            return new System.Uri(Path.Combine(root, path)).AbsoluteUri;
        }

        private Texture2D StreamPortrait(string path) => string.IsNullOrEmpty(path) ? null : StreamImage("Portraits/" + path + ".png");

        private Texture2D StreamPortraitFrame(string path, int frame) =>
            frame == 0 ? StreamPortrait(path) :
                StreamPortrait(path.Replace("_frame0", "_frame" + frame)) ?? StreamPortrait(path);

        private Texture2D StreamImage(string path, bool exactPath = false)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string resolved = path;
            if (!exactPath && !_resolvedImagePaths.TryGetValue(path, out resolved))
                _resolvedImagePaths[path] = resolved = AssetMode.ResolveMedia(path);
            if (resolved == null) return null;
            // Reimagined portraits are also shipped as DXT5 blobs (HdArt/Media/..., Tools/build_streamed_media_art.py):
            // about a quarter of the video memory of RGBA32 + mips and no main-thread PNG decode. StreamedTextures owns
            // those textures; the PNG stays in StreamingAssets for the Gallery download and as the fallback.
            if (resolved.EndsWith(".png", System.StringComparison.Ordinal))
            {
                string blobKey = "Media/" + resolved.Substring(0, resolved.Length - 4);
                if (StreamedTextures.Handles(blobKey)) return StreamedTextures.Get(blobKey);
            }
            if (!TryResolvePlainImage(resolved, out resolved)) return null;
            if (_streamedPortraits.TryGetValue(resolved, out var portrait))
            {
                if (_portraitLru.Last?.Value != resolved)
                {
                    _portraitLru.Remove(resolved);
                    _portraitLru.AddLast(resolved);
                }
                return portrait;
            }

            if (_portraitRequests.Count < 2 && !_portraitRequests.ContainsKey(resolved) &&
                (!_portraitRetryAfter.TryGetValue(resolved, out float retry) || Time.unscaledTime >= retry))
            {
                // Plain bytes, decoded into a mip-mapped texture in LoadPortrait (UnityWebRequestTexture
                // cannot build mipmaps).
                var request = UnityWebRequest.Get(StreamedMediaUrl(resolved));
                request.timeout = 15;
                _portraitRequests.Add(resolved, request);
                StartCoroutine(LoadPortrait(resolved, request));
            }
            return null;
        }

        private IEnumerator LoadPortrait(string path, UnityWebRequest request)
        {
            yield return request.SendWebRequest();
            // Scene and style changes dispose requests when clearing the cache.
            if (!_portraitRequests.TryGetValue(path, out var active) || active != request) yield break;
            _portraitRequests.Remove(path);
            if (request.result == UnityWebRequest.Result.Success)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = path };
                if (!texture.LoadImage(request.downloadHandler.data, markNonReadable: true))
                {
                    Destroy(texture);
                    _portraitRetryAfter[path] = Time.unscaledTime + 20f;
                    Debug.LogWarning($"Image '{path}' could not be decoded.", this);
                    request.Dispose();
                    yield break;
                }
                // Classic portraits are small pixel art drawn enlarged: keep them crisp (Point).
                // Reimagined portraits are large paintings drawn smaller than their size: with Point
                // and no mipmaps their edges came out jagged, so smooth them with the mip chain.
                bool painting = Mathf.Max(texture.width, texture.height) >= LargeImageSize;
                texture.filterMode = painting ? FilterMode.Trilinear : FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                _streamedPortraits[path] = texture;
                _portraitLru.AddLast(path);
                _streamedImageBytes += TextureBytes(texture);
                _portraitRetryAfter.Remove(path);
                while (_portraitLru.Count > 1 &&
                    (_portraitLru.Count > PortraitCacheSize || _streamedImageBytes > ImageCacheBytes))
                {
                    string oldest = _portraitLru.First.Value;
                    _portraitLru.RemoveFirst();
                    var stale = _streamedPortraits[oldest];
                    _streamedImageBytes -= TextureBytes(stale);
                    Destroy(stale);
                    _streamedPortraits.Remove(oldest);
                }
            }
            else
            {
                _portraitRetryAfter[path] = Time.unscaledTime + 20f;
                Debug.LogWarning($"Image '{path}' could not load: {request.error}", this);
            }
            request.Dispose();
        }

        // Images at least this big are paintings (Reimagined), not enlarged pixel art (Classic).
        private const int LargeImageSize = 512;

        // RGBA32, plus a third for the mip chain.
        private static long TextureBytes(Texture2D texture) =>
            (long)texture.width * texture.height * 4 * (texture.mipmapCount > 1 ? 4 : 3) / 3;

        private void ReleaseStreamedPortraits()
        {
            foreach (var request in _portraitRequests.Values) { request.Abort(); request.Dispose(); }
            foreach (var texture in _streamedPortraits.Values) if (texture) Destroy(texture);
            _resolvedImagePaths.Clear();
            _portraitRequests.Clear();
            _streamedPortraits.Clear();
            _portraitLru.Clear();
            _portraitRetryAfter.Clear();
            _streamedImageBytes = 0;
        }

        // Cache generico (sem LRU) para texturas/sprites grandes usados raramente - tela de titulo,
        // prologo, icones de dialogo. Diferente de _streamedPortraits (que troca retrato a retrato e
        // pode descartar o mais antigo a qualquer momento), essas poucas imagens ficam na memoria ate
        // a cena/estilo mudar (ReleaseStreamedTextures), porque varias podem estar visiveis ao mesmo
        // tempo (ex.: tia + avo no flashback da chuva) e descartar uma no meio da cena a faria sumir.
        private readonly Dictionary<string, Texture2D> _streamedTextures = new();
        private sealed class MediaTextureRequest
        {
            public UnityWebRequest download;
        }

        private readonly Dictionary<string, MediaTextureRequest> _streamedTextureRequests = new();
        private readonly Dictionary<string, float> _streamedTextureRetryAfter = new();
        private readonly Dictionary<string, Sprite> _streamedSprites = new();

        private Texture2D StreamMediaTexture(string relativePath, FilterMode filterMode, TextureWrapMode wrapMode)
        {
            if (_streamedTextures.TryGetValue(relativePath, out var cached)) return cached;
            if (_streamedTextureRequests.ContainsKey(relativePath) ||
                (_streamedTextureRetryAfter.TryGetValue(relativePath, out float retry) && Time.unscaledTime < retry))
                return null;
            // Classic pode nao ter um correspondente para um arquivo so-Reimagined: mostra nada em vez
            // de pedir um caminho que nao existe.
            // Callers pass the stem ("Title/Newborn"); the files on disk are PNGs.
            string file = Path.HasExtension(relativePath) ? relativePath : relativePath + ".png";
            string resolved = AssetMode.ResolveMedia(file);
            if (resolved == null) return null;
            var pending = new MediaTextureRequest();
            _streamedTextureRequests.Add(relativePath, pending);
            StartCoroutine(LoadMediaTexture(relativePath, resolved, filterMode, wrapMode, pending));
            return null;
        }

        private IEnumerator LoadMediaTexture(string relativePath, string resolved, FilterMode filterMode,
            TextureWrapMode wrapMode, MediaTextureRequest pending)
        {
            string file;
            while (!TryResolvePlainImage(resolved, out file))
            {
                if (!_streamedTextureRequests.TryGetValue(relativePath, out var active) || active != pending) yield break;
                yield return null;
            }
            if (!_streamedTextureRequests.TryGetValue(relativePath, out var current) || current != pending) yield break;
            var request = pending.download = UnityWebRequestTexture.GetTexture(StreamedMediaUrl(file), nonReadable: true);
            request.timeout = 15;
            yield return request.SendWebRequest();
            if (!_streamedTextureRequests.TryGetValue(relativePath, out current) || current != pending) yield break;
            _streamedTextureRequests.Remove(relativePath);
            if (request.result == UnityWebRequest.Result.Success)
            {
                var texture = DownloadHandlerTexture.GetContent(request);
                texture.filterMode = filterMode;
                texture.wrapMode = wrapMode;
                _streamedTextures[relativePath] = texture;
                _streamedTextureRetryAfter.Remove(relativePath);
            }
            else
            {
                _streamedTextureRetryAfter[relativePath] = Time.unscaledTime + 20f;
                Debug.LogWarning($"Media texture '{relativePath}' could not load: {request.error}", this);
            }
            request.Dispose();
        }

        // pixelsPerUnit deve bater com o spritePixelsToUnits que o PNG original tinha configurado no
        // importer (conferido em cada .meta antes de mover o arquivo), senao o sprite aparece com a
        // escala errada em cena. pivot sempre 0.5/0.5 para esses arquivos (idem ao original).
        private Sprite StreamMediaSprite(string relativePath, float pixelsPerUnit, FilterMode filterMode = FilterMode.Point)
        {
            if (_streamedSprites.TryGetValue(relativePath, out var cachedSprite)) return cachedSprite;
            var texture = StreamMediaTexture(relativePath, filterMode, TextureWrapMode.Clamp);
            if (!texture) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                Vector2.one * 0.5f, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _streamedSprites[relativePath] = sprite;
            return sprite;
        }

        private void ReleaseStreamedTexture(string path)
        {
            if (_streamedTextureRequests.Remove(path, out var state) && state.download != null)
            {
                state.download.Abort();
                state.download.Dispose();
            }
            if (_streamedSprites.Remove(path, out var sprite) && sprite) Destroy(sprite);
            if (_streamedTextures.Remove(path, out var texture) && texture) Destroy(texture);
            _streamedTextureRetryAfter.Remove(path);
        }

        private void ReleaseStreamedTextureFolder(string prefix)
        {
            var paths = new HashSet<string>(_streamedTextures.Keys);
            paths.UnionWith(_streamedTextureRequests.Keys);
            paths.UnionWith(_streamedTextureRetryAfter.Keys);
            foreach (string path in paths)
                if (path.StartsWith(prefix, System.StringComparison.Ordinal)) ReleaseStreamedTexture(path);
        }

        private void ReleaseStreamedTextures() => ReleaseStreamedTextureFolder(string.Empty);
    }
}
