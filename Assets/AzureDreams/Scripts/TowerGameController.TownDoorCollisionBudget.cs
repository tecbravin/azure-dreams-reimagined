using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static readonly ProfilerMarker TownDoorQueryMarker = new("Azure.Town.DoorQuery");
        private struct TownDoorCollisionEntry { internal Rect bounds; internal int seen; }
        private readonly Dictionary<TownHouseDoor, TownDoorCollisionEntry> _townDoorEntries = new();
        private readonly Dictionary<Vector2Int, List<TownHouseDoor>> _townDoorBuckets = new();
        private readonly Stack<List<TownHouseDoor>> _townDoorListPool = new();
        private readonly List<TownHouseDoor> _townDoorStale = new();
        private readonly List<TownHouseDoor> _townDoorFallback = new();
        internal int TownDoorBucketUpdates { get; private set; }
        internal int TownDoorNarrowTests { get; private set; }

        private void SyncTownDoorCollisionIndex()
        {
            foreach (var door in _townFacadeDoors)
            {
                if (!door) continue;
                var bounds = door.FacadeCollisionBounds;
                bool found = _townDoorEntries.TryGetValue(door, out var entry);
                if (!found || !entry.bounds.Equals(bounds))
                {
                    if (found) ChangeTownDoorBuckets(door, entry.bounds, false);
                    ChangeTownDoorBuckets(door, bounds, true);
                    TownDoorBucketUpdates++;
                }
                _townDoorEntries[door] = new TownDoorCollisionEntry { bounds = bounds, seen = _townCollisionSync };
            }
            _townDoorStale.Clear();
            foreach (var pair in _townDoorEntries)
                if (pair.Value.seen != _townCollisionSync) _townDoorStale.Add(pair.Key);
            foreach (var door in _townDoorStale)
            {
                ChangeTownDoorBuckets(door, _townDoorEntries[door].bounds, false);
                _townDoorEntries.Remove(door);
            }
            _townDoorStale.Clear();
        }

        private void ChangeTownDoorBuckets(TownHouseDoor door, Rect bounds, bool add)
        {
            // Malformed/huge geometry remains in the precise linear path.
            if (!IndexableTownDoor(bounds))
            {
                if (add) _townDoorFallback.Add(door); else _townDoorFallback.Remove(door);
                return;
            }
            int x0 = TownCollisionBucket(bounds.xMin), x1 = TownCollisionBucket(bounds.xMax);
            int z0 = TownCollisionBucket(bounds.yMin), z1 = TownCollisionBucket(bounds.yMax);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, z);
                    if (!_townDoorBuckets.TryGetValue(key, out var list))
                    {
                        if (!add) continue;
                        list = _townDoorListPool.Count > 0 ? _townDoorListPool.Pop() : new List<TownHouseDoor>(2);
                        _townDoorBuckets.Add(key, list);
                    }
                    if (add) list.Add(door);
                    else
                    {
                        list.Remove(door);
                        if (list.Count != 0) continue;
                        _townDoorBuckets.Remove(key); _townDoorListPool.Push(list);
                    }
                }
        }

        private static bool IndexableTownDoor(Rect bounds) =>
            bounds.width >= 0f && bounds.width <= 64f && bounds.height >= 0f && bounds.height <= 64f &&
            !float.IsInfinity(bounds.xMin) && !float.IsInfinity(bounds.xMax) &&
            !float.IsInfinity(bounds.yMin) && !float.IsInfinity(bounds.yMax) &&
            !float.IsNaN(bounds.xMin) && !float.IsNaN(bounds.xMax) &&
            !float.IsNaN(bounds.yMin) && !float.IsNaN(bounds.yMax);

        private bool TownDoorsBlock(Vector3 point, float radius)
        {
            using var marker = TownDoorQueryMarker.Auto();
            if (_townCollisionBatchDepth == 0 || !(radius >= 0f && radius <= 16f))
            {
                foreach (var door in _townFacadeDoors)
                    if (door && door.BlocksFacade(point, radius)) return true;
                return false;
            }
            foreach (var door in _townDoorFallback)
                if (door && door.BlocksFacade(point, radius)) return true;
            int x0 = TownCollisionBucket(point.x - radius), x1 = TownCollisionBucket(point.x + radius);
            int z0 = TownCollisionBucket(point.z - radius), z1 = TownCollisionBucket(point.z + radius);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (_townDoorBuckets.TryGetValue(new Vector2Int(x, z), out var list))
                        foreach (var door in list)
                        {
                            TownDoorNarrowTests++;
                            // Passability stays live while the leaf opens/closes.
                            if (door && door.BlocksFacade(point, radius)) return true;
                        }
            return false;
        }

        private void ClearTownDoorCollisionIndex()
        {
            foreach (var list in _townDoorBuckets.Values) { list.Clear(); _townDoorListPool.Push(list); }
            _townDoorBuckets.Clear(); _townDoorEntries.Clear(); _townDoorStale.Clear(); _townDoorFallback.Clear();
        }
    }
}
