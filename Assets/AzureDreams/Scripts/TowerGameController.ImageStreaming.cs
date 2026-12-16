using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Unity.Profiling;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private sealed class PortraitLeaseOwner : ScriptableObject { }
        private PortraitLeaseOwner _portraitLeaseOwner;
        private readonly Dictionary<string, float> _hdPortraitUsed = new();
        private readonly Dictionary<string, string> _portraitFamilyKeys = new();
        private readonly Dictionary<string, float> _portraitFamilyUsed = new();
        private readonly List<string> _expiredPortraitKeys = new();
        private float _nextPortraitLeaseCheck;
        private const float PortraitLeaseGrace = 8f;
        private readonly Dictionary<string, string> _imageBlobKeys = new();
        private readonly Dictionary<string, string> _portraitFileKeys = new();
        private readonly Dictionary<(string path, int frame), string> _portraitFrameKeys = new();
        private readonly Dictionary<string, LinkedListNode<string>> _portraitNodes = new();
        private static readonly ProfilerMarker PlainImageMarker = new("Azure.Streaming.PlainImage");

        private sealed class PlainImageJob
        {
            internal string path;
            internal UnityWebRequest request;
            internal float lastUsed;
        }
        private readonly Dictionary<string, PlainImageJob> _plainImageJobs = new();
        internal int PlainImagesDecoded { get; private set; }

        private Texture2D LeasedPortrait(string key)
        {
            if (!_portraitLeaseOwner)
            {
                _portraitLeaseOwner = ScriptableObject.CreateInstance<PortraitLeaseOwner>();
                _portraitLeaseOwner.hideFlags = HideFlags.HideAndDontSave;
            }
            _hdPortraitUsed[key] = Time.unscaledTime;
            if (!_portraitFamilyKeys.TryGetValue(key, out string family))
            {
                int frame = key.LastIndexOf("_frame", System.StringComparison.Ordinal);
                _portraitFamilyKeys[key] = family = frame >= 0 ? key.Substring(0, frame) : key;
            }
            _portraitFamilyUsed[family] = Time.unscaledTime;
            return StreamedTextures.GetForOwner(key, _portraitLeaseOwner);
        }

        private void TickImageStreaming()
        {
            if (Time.unscaledTime >= _nextPortraitLeaseCheck)
            {
                _nextPortraitLeaseCheck = Time.unscaledTime + .5f;
                _expiredPortraitKeys.Clear();
                foreach (var pair in _hdPortraitUsed)
                    if (Time.unscaledTime - pair.Value > PortraitLeaseGrace &&
                        (!_portraitFamilyKeys.TryGetValue(pair.Key, out string family) ||
                         !_portraitFamilyUsed.TryGetValue(family, out float used) || Time.unscaledTime - used > PortraitLeaseGrace))
                        _expiredPortraitKeys.Add(pair.Key);
                foreach (string key in _expiredPortraitKeys)
                {
                    StreamedTextures.ReleaseOwnerPath(key, _portraitLeaseOwner);
                    _hdPortraitUsed.Remove(key);
                }
                _expiredPortraitKeys.Clear();
            }
            PumpPlainImages();
        }

        private void TouchPortrait(string path)
        {
            if (!_portraitNodes.TryGetValue(path, out var node))
            {
                node = _portraitLru.Find(path) ?? _portraitLru.AddLast(path);
                _portraitNodes[path] = node;
            }
            if (_portraitLru.Last == node) return;
            _portraitLru.Remove(node); _portraitLru.AddLast(node);
        }

        private void QueuePlainImage(string path, UnityWebRequest request = null)
        {
            if (_plainImageJobs.TryGetValue(path, out var job)) { job.lastUsed = Time.unscaledTime; return; }
            _plainImageJobs.Add(path, new PlainImageJob { path = path, request = request, lastUsed = Time.unscaledTime });
        }

        private void PumpPlainImages()
        {
            if (_applicationUnfocused) return;
            PlainImageJob selected = null;
            foreach (var pair in _plainImageJobs)
                if (selected == null || pair.Value.lastUsed > selected.lastUsed) selected = pair.Value;
            if (selected == null) return;
            if (Time.unscaledTime - selected.lastUsed > PortraitLeaseGrace)
            { FinishPlainImage(selected); return; }
            // Reserve conservatively before copying a completed HTTP payload or reading
            // embedded bytes. The resident footprint is reported after decode/eviction.
            if (!StreamedTextures.TryClaimPlainImageWork(32L << 20)) return;
            using var marker = PlainImageMarker.Auto();
            try
            {
                byte[] bytes = selected.request != null ? selected.request.downloadHandler.data : ReadBaseGamePngBytes(selected.path);
                if (bytes != null && DecodeAndCachePortrait(selected.path, bytes)) PlainImagesDecoded++;
                else _portraitRetryAfter[selected.path] = Time.unscaledTime + 20f;
            }
            catch (System.Exception exception)
            {
                _portraitRetryAfter[selected.path] = Time.unscaledTime + 20f;
                Debug.LogWarning($"Image '{selected.path}' could not be decoded: {exception.Message}", this);
            }
            finally { FinishPlainImage(selected); }
        }

        private void FinishPlainImage(PlainImageJob job)
        {
            _plainImageJobs.Remove(job.path);
            if (job.request == null) return;
            if (_portraitRequests.TryGetValue(job.path, out var active) && active == job.request) _portraitRequests.Remove(job.path);
            job.request.Dispose();
        }

        private void ReleasePortraitLeases()
        {
            if (_portraitLeaseOwner)
            {
                StreamedTextures.ReleaseOwner(_portraitLeaseOwner);
                if (Application.isPlaying) Destroy(_portraitLeaseOwner); else DestroyImmediate(_portraitLeaseOwner);
            }
            _portraitLeaseOwner = null; _hdPortraitUsed.Clear();
            _portraitFamilyKeys.Clear(); _portraitFamilyUsed.Clear();
            StreamedTextures.SetPlainImageFootprint(this, 0);
        }
    }
}
