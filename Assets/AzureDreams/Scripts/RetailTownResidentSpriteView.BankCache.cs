using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class RetailTownResidentSpriteView
    {
        // Bank data (clips/sequences/frame measurements) is immutable after parsing.
        // Sprites, renderer state, and animation ticks stay owned by each view.
        private sealed class CachedResidentBank
        {
            internal WeakReference<TextAsset> Source;
            internal Bank Data;
            internal int Revision;
            internal int EstimatedBytes;
            internal LinkedListNode<int> Node;
        }

        private const int ResidentBankCacheMaxEntries = 96;
        private const int ResidentBankCacheMaxBytes = 2 * 1024 * 1024;
        private static readonly Dictionary<int, CachedResidentBank> ResidentBankCache = new();
        private static readonly LinkedList<int> ResidentBankLru = new();
        private static int _residentBankCacheBytes;
        private static int _residentBankRevision;
#if UNITY_EDITOR
        private static bool _residentBankEditorHooked;
#endif

        private static Bank GetSharedResidentBank(TextAsset source)
        {
            if (!source) return null;
            EnsureResidentBankEditorHook();

            // Unity 6.6 marks GetInstanceID obsolete (CS0619); the stable entity
            // id hash remains collision-safe because entries also compare the
            // weakly referenced TextAsset by managed object identity.
            int instanceId = source.GetEntityId().GetHashCode();
            if (ResidentBankCache.TryGetValue(instanceId, out var cached))
            {
                bool sameSource = cached.Source != null && cached.Source.TryGetTarget(out var target) &&
                    ReferenceEquals(target, source);
                if (sameSource && cached.Revision == _residentBankRevision)
                {
                    ResidentBankLru.Remove(cached.Node);
                    ResidentBankLru.AddFirst(cached.Node);
                    return cached.Data;
                }
                RemoveResidentBankCacheEntry(instanceId, cached);
            }

            Bank parsed;
            try
            {
                // Access TextAsset.text once on cache miss only. The source string is
                // discarded after parsing; the cache retains only immutable bank data.
                parsed = JsonUtility.FromJson<Bank>(source.text);
            }
            catch (Exception)
            {
                return null;
            }
            if (!ValidResidentBankSchema(parsed)) return null;

            int estimatedBytes = EstimateResidentBankBytes(parsed);
            if (estimatedBytes > ResidentBankCacheMaxBytes) return parsed;
            var entry = new CachedResidentBank
            {
                Source = new WeakReference<TextAsset>(source),
                Data = parsed,
                Revision = _residentBankRevision,
                EstimatedBytes = estimatedBytes,
            };
            entry.Node = ResidentBankLru.AddFirst(instanceId);
            ResidentBankCache[instanceId] = entry;
            _residentBankCacheBytes += estimatedBytes;
            TrimResidentBankCache();
            return parsed;
        }

        private static bool ValidResidentBankSchema(Bank bank)
        {
            if (bank == null || bank.cellSize <= 0 || bank.columns <= 0 || bank.frameCount <= 0 ||
                bank.ticksPerSecond <= 0 || bank.clips == null || bank.clips.Length == 0)
                return false;
            foreach (var clip in bank.clips)
            {
                if (clip == null || clip.directions == null ||
                    (clip.directions.Length != 4 && clip.directions.Length != 8)) return false;
                foreach (var sequence in clip.directions)
                {
                    if (sequence == null || sequence.frames == null || sequence.ticks == null ||
                        sequence.frames.Length == 0 || sequence.frames.Length != sequence.ticks.Length)
                        return false;
                    for (int i = 0; i < sequence.frames.Length; i++)
                        if (sequence.frames[i] < 0 || sequence.frames[i] >= bank.frameCount || sequence.ticks[i] <= 0)
                            return false;
                }
            }
            return true;
        }

        private static int EstimateResidentBankBytes(Bank bank)
        {
            long bytes = 256L + (bank.frameOpaqueTopPixels?.Length ?? 0) * sizeof(int) +
                ((bank.frameScales?.Length ?? 0) + (bank.frameWidthScales?.Length ?? 0)) * sizeof(float) +
                (bank.framePivots?.Length ?? 0) * 16L;
            foreach (var clip in bank.clips)
            {
                bytes += 96L + (clip.key?.Length ?? 0) * sizeof(char);
                foreach (var sequence in clip.directions)
                    bytes += 64L + sequence.frames.Length * sizeof(int) + sequence.ticks.Length * sizeof(int);
            }
            return (int)Math.Min(int.MaxValue, bytes);
        }

        private static void TrimResidentBankCache()
        {
            while (ResidentBankCache.Count > ResidentBankCacheMaxEntries ||
                   _residentBankCacheBytes > ResidentBankCacheMaxBytes)
            {
                var last = ResidentBankLru.Last;
                if (last == null) break;
                if (ResidentBankCache.TryGetValue(last.Value, out var entry))
                    RemoveResidentBankCacheEntry(last.Value, entry);
                else
                    ResidentBankLru.RemoveLast();
            }
        }

        private static void RemoveResidentBankCacheEntry(int instanceId, CachedResidentBank entry)
        {
            ResidentBankCache.Remove(instanceId);
            if (entry?.Node != null) ResidentBankLru.Remove(entry.Node);
            if (entry != null) _residentBankCacheBytes = Math.Max(0, _residentBankCacheBytes - entry.EstimatedBytes);
        }

        /// <summary>Explicit reset for editor hot reload and offline cache validation.</summary>
        internal static void ClearSharedResidentBankCache()
        {
            ResidentBankCache.Clear();
            ResidentBankLru.Clear();
            _residentBankCacheBytes = 0;
            unchecked { _residentBankRevision++; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetResidentBankCacheOnSubsystemRegistration() => ClearSharedResidentBankCache();

        internal static int SharedResidentBankCacheCount => ResidentBankCache.Count;
        internal static int SharedResidentBankCacheBytes => _residentBankCacheBytes;

        private static void EnsureResidentBankEditorHook()
        {
#if UNITY_EDITOR
            if (_residentBankEditorHooked) return;
            _residentBankEditorHooked = true;
            UnityEditor.EditorApplication.projectChanged += ClearSharedResidentBankCache;
#endif
        }
    }
}
