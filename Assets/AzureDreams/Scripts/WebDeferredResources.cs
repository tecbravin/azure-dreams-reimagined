using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace AzureDreamsReimagined
{
    internal static class WebDeferredResources
    {
        internal const string IndexResource = "WebDeferredResourceIndex";
        internal const string Folder = "WebPacks";
        internal const string Shared = "boot_shared";
        internal const string Tower = "tower";

        [Serializable] internal sealed class Index { public Entry[] entries; public Pack[] packs; }
        [Serializable] internal sealed class Pack { public string name, hash; }
        [Serializable] internal sealed class Entry
        {
            public string logicalPath, address, pack;
            public string[] loadableTypes;
        }

        private static readonly Dictionary<string, List<Entry>> Entries = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, AssetBundle> Bundles = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, UnityWebRequest> Requests = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, Hash128> Hashes = new(StringComparer.Ordinal);
#if UNITY_WEBGL && !UNITY_EDITOR
        private static bool _initialized;
#endif
        internal static bool Enabled
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!_initialized)
                {
                    _initialized = true;
                    var text = Resources.Load<TextAsset>(IndexResource);
                    if (text)
                    {
                        var index = JsonUtility.FromJson<Index>(text.text);
                        foreach (var entry in index.entries)
                        {
                            if (!Entries.TryGetValue(entry.logicalPath, out var choices))
                                Entries[entry.logicalPath] = choices = new List<Entry>();
                            choices.Add(entry);
                        }
                        foreach (var pack in index.packs) Hashes.Add(pack.name, Hash128.Parse(pack.hash));
                        Resources.UnloadAsset(text);
                    }
                }
#endif
                return Entries.Count != 0;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (var request in Requests.Values) request.Dispose();
            Requests.Clear();
            Bundles.Clear();
            Entries.Clear();
            Hashes.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
            _initialized = false;
#endif
        }

        internal static bool Ready(string pack) => !Enabled || Bundles.ContainsKey(pack);

        internal static IEnumerator LoadPack(string pack, bool background = false)
        {
            if (Ready(pack)) yield break;
            if (!Requests.TryGetValue(pack, out var request))
            {
                string url = Application.streamingAssetsPath.TrimEnd('/') + "/" + Folder + "/" + pack;
                request = Hashes.TryGetValue(pack, out var hash)
                    ? UnityWebRequestAssetBundle.GetAssetBundle(url, hash)
                    : UnityWebRequestAssetBundle.GetAssetBundle(url);
                request.timeout = 90;
                Requests.Add(pack, request);
                var operation = request.SendWebRequest();
                if (background) operation.priority = -1;
            }
            while (Requests.TryGetValue(pack, out var current) && current == request && !request.isDone)
                yield return null;
            if (!Requests.TryGetValue(pack, out var finished) || finished != request) yield break;
            Requests.Remove(pack);
            using (request)
            {
                var bundle = request.result == UnityWebRequest.Result.Success
                    ? DownloadHandlerAssetBundle.GetContent(request)
                    : null;
                if (bundle) Bundles.Add(pack, bundle);
                else Debug.LogWarning($"Web resource pack '{pack}' could not load: {request.error}");
            }
        }

        private static bool Find<T>(string path, out AssetBundle bundle, out string address) where T : Object
        {
            if (Enabled && Entries.TryGetValue(path, out var entries))
            {
                string type = typeof(T).FullName;
                foreach (var entry in entries)
                {
                    if (Array.IndexOf(entry.loadableTypes, type) < 0) continue;
                    address = entry.address;
                    return Bundles.TryGetValue(entry.pack, out bundle);
                }
            }
            bundle = null;
            address = null;
            return false;
        }

        internal static T Load<T>(string path) where T : Object
        {
            if (!Find<T>(path, out var bundle, out string address)) return null;
            var asset = bundle.LoadAsset<T>(address);
            if (asset || typeof(T) != typeof(Sprite)) return asset;
            var sprites = bundle.LoadAssetWithSubAssets<T>(address);
            return sprites.Length == 0 ? null : sprites[0];
        }

        internal static Object Load(string path, Type type)
        {
            if (!Enabled || !Entries.TryGetValue(path, out var entries)) return null;
            foreach (var entry in entries)
                if (Array.IndexOf(entry.loadableTypes, type.FullName) >= 0 && Bundles.TryGetValue(entry.pack, out var bundle))
                    return bundle.LoadAsset(entry.address, type);
            return null;
        }

        internal static AssetBundleRequest LoadAsync<T>(string path) where T : Object =>
            Find<T>(path, out var bundle, out string address) ? bundle.LoadAssetAsync<T>(address) : null;
    }
}
