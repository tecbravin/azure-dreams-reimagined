using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const float TownCollisionBucketSize = 4f;
        private readonly Dictionary<Vector2Int, List<NPCController>> _townCollisionBuckets = new();
        private readonly Stack<List<NPCController>> _townCollisionListPool = new();
        private readonly List<NPCController> _townCollisionFallback = new();
        private int _townCollisionBatchDepth;
        private sealed class TownNpcCollisionEntry
        {
            internal Rect bounds;
            internal bool fallback;
            internal int seen;
        }
        private readonly Dictionary<NPCController, TownNpcCollisionEntry> _townCollisionEntries = new();
        private readonly List<NPCController> _townCollisionStale = new();
        private int _townCollisionSync;
        internal int TownNpcBoundsChecks { get; private set; }
        internal int TownNpcBucketUpdates { get; private set; }
        internal int TownNpcBucketUpdatesSkipped { get; private set; }
        private static readonly ProfilerMarker TownCollisionBuildMarker = new("Azure.Town.CollisionSnapshot");
        private static readonly ProfilerMarker TownCollisionQueryMarker = new("Azure.Town.CollisionQuery");

        private readonly struct TownCollisionBatch : IDisposable
        {
            private readonly TowerGameController _owner;
            internal TownCollisionBatch(TowerGameController owner) { _owner = owner; }
            public void Dispose() { _owner._townCollisionBatchDepth--; }
        }

        private TownCollisionBatch BeginTownCollisionBatch()
        {
            // Snapshot is scoped to one synchronous player movement call, never cached
            // across NPC updates, coroutine resumes, teleports or list mutations.
            if (_townCollisionBatchDepth == 0) RebuildTownCollisionSnapshot();
            _townCollisionBatchDepth++;
            return new TownCollisionBatch(this);
        }

        private void RebuildTownCollisionSnapshot()
        {
            using var marker = TownCollisionBuildMarker.Auto();
            // Direct story/push transform writes must be visible in this same call.
            // Compare current bounds, but retain bucket membership for unchanged NPCs.
            _townCollisionSync++;
            foreach (var npc in _townPeople) SyncTownCollisionCandidate(npc);
            _townCollisionStale.Clear();
            foreach (var pair in _townCollisionEntries)
                if (pair.Value.seen != _townCollisionSync) _townCollisionStale.Add(pair.Key);
            foreach (var npc in _townCollisionStale)
            {
                RemoveTownCollisionCandidate(npc, _townCollisionEntries[npc]);
                _townCollisionEntries.Remove(npc);
            }
            _townCollisionStale.Clear();
            SyncTownDoorCollisionIndex();
        }

        private void ClearTownCollisionSnapshot()
        {
            foreach (var list in _townCollisionBuckets.Values) { list.Clear(); _townCollisionListPool.Push(list); }
            _townCollisionBuckets.Clear(); _townCollisionFallback.Clear();
            _townCollisionEntries.Clear(); _townCollisionStale.Clear();
            ClearTownDoorCollisionIndex();
        }

        private void SyncTownCollisionCandidate(NPCController npc)
        {
            if (!npc || !npc.isActiveAndEnabled) return;
            TownNpcBoundsChecks++;
            bool fallback = !npc.TryTownCollisionBounds(out var bounds) || bounds.width > 64f || bounds.height > 64f;
            if (!_townCollisionEntries.TryGetValue(npc, out var entry))
            {
                entry = new TownNpcCollisionEntry();
                _townCollisionEntries.Add(npc, entry);
            }
            else
            {
                entry.seen = _townCollisionSync;
                if (entry.fallback == fallback && entry.bounds.Equals(bounds))
                { TownNpcBucketUpdatesSkipped++; return; }
                RemoveTownCollisionCandidate(npc, entry);
            }
            entry.bounds = bounds; entry.fallback = fallback; entry.seen = _townCollisionSync;
            TownNpcBucketUpdates++;
            if (fallback) { _townCollisionFallback.Add(npc); return; }
            int x0 = TownCollisionBucket(bounds.xMin), x1 = TownCollisionBucket(bounds.xMax);
            int z0 = TownCollisionBucket(bounds.yMin), z1 = TownCollisionBucket(bounds.yMax);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, z);
                    if (!_townCollisionBuckets.TryGetValue(key, out var list))
                    {
                        list = _townCollisionListPool.Count > 0 ? _townCollisionListPool.Pop() : new List<NPCController>(8);
                        _townCollisionBuckets.Add(key, list);
                    }
                    list.Add(npc);
                }
        }

        private void RemoveTownCollisionCandidate(NPCController npc, TownNpcCollisionEntry entry)
        {
            if (entry.fallback) { _townCollisionFallback.Remove(npc); return; }
            var bounds = entry.bounds;
            int x0 = TownCollisionBucket(bounds.xMin), x1 = TownCollisionBucket(bounds.xMax);
            int z0 = TownCollisionBucket(bounds.yMin), z1 = TownCollisionBucket(bounds.yMax);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, z);
                    if (!_townCollisionBuckets.TryGetValue(key, out var list)) continue;
                    list.Remove(npc);
                    if (list.Count != 0) continue;
                    _townCollisionBuckets.Remove(key);
                    list.Clear(); _townCollisionListPool.Push(list);
                }
        }

        private static int TownCollisionBucket(float coordinate) => Mathf.FloorToInt(coordinate / TownCollisionBucketSize);

        private bool TownPeopleBlock(Vector3 position, float radius, Transform ignored, Transform ignoredPartner)
        {
            using var marker = TownCollisionQueryMarker.Auto();
            // Story/NPC queries can occur immediately after directly changing transforms.
            // Outside the synchronous player batch, preserve the live linear query.
            if (_townCollisionBatchDepth == 0 || radius < 0f || radius > 16f)
                return TownPeopleListBlocks(_townPeople, position, radius, ignored, ignoredPartner);
            if (TownPeopleListBlocks(_townCollisionFallback, position, radius, ignored, ignoredPartner)) return true;
            int x0 = TownCollisionBucket(position.x - radius), x1 = TownCollisionBucket(position.x + radius);
            int z0 = TownCollisionBucket(position.z - radius), z1 = TownCollisionBucket(position.z + radius);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (_townCollisionBuckets.TryGetValue(new Vector2Int(x, z), out var list) &&
                        TownPeopleListBlocks(list, position, radius, ignored, ignoredPartner)) return true;
            return false;
        }

        private static bool TownPeopleListBlocks(List<NPCController> people, Vector3 position, float radius,
            Transform ignored, Transform ignoredPartner)
        {
            foreach (var npc in people)
                if (npc && npc.isActiveAndEnabled && npc.transform != ignored && npc.transform != ignoredPartner &&
                    npc.BlocksTownMovement(position, radius)) return true;
            return false;
        }

        private const float TownBuildingBucketSize = 8f;
        private readonly Dictionary<Vector2Int, List<Rect>> _townBuildingBuckets = new();
        private readonly List<Rect> _largeTownBuildings = new();
        private bool _townBuildingIndexDirty = true;

        private void AddTownBuilding(Rect footprint)
        {
            _townBuildings.Add(footprint);
            _townBuildingIndexDirty = true;
        }

        private void AddTownBuildings(IEnumerable<Rect> footprints)
        {
            _townBuildings.AddRange(footprints);
            _townBuildingIndexDirty = true;
        }

        private void RemoveTownBuilding(Rect footprint)
        {
            if (_townBuildings.Remove(footprint)) _townBuildingIndexDirty = true;
        }

        private void ClearTownBuildings()
        {
            _townBuildings.Clear();
            _townPlanters.Clear();
            _townBuildingBuckets.Clear();
            _largeTownBuildings.Clear();
            _townBuildingIndexDirty = true;
        }

        private static int TownBuildingBucket(float coordinate) =>
            Mathf.FloorToInt(coordinate / TownBuildingBucketSize);

        private void RebuildTownBuildingIndex()
        {
            _townBuildingBuckets.Clear();
            _largeTownBuildings.Clear();
            foreach (var footprint in _townBuildings)
            {
                if (footprint.width < 0f || footprint.height < 0f ||
                    footprint.width > 64f || footprint.height > 64f)
                {
                    _largeTownBuildings.Add(footprint);
                    continue;
                }
                int minX = TownBuildingBucket(footprint.xMin), maxX = TownBuildingBucket(footprint.xMax);
                int minZ = TownBuildingBucket(footprint.yMin), maxZ = TownBuildingBucket(footprint.yMax);
                for (int z = minZ; z <= maxZ; z++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        var key = new Vector2Int(x, z);
                        if (!_townBuildingBuckets.TryGetValue(key, out var bucket))
                            _townBuildingBuckets.Add(key, bucket = new List<Rect>());
                        bucket.Add(footprint);
                    }
            }
            _townBuildingIndexDirty = false;
        }

        private bool TownBuildingsBlock(Vector3 position, float radius, float feetHeight)
        {
            if (!(radius >= 0f && radius <= 16f))
                return TownBuildingListBlocks(_townBuildings, position, radius, feetHeight);
            if (_townBuildingIndexDirty) RebuildTownBuildingIndex();
            if (TownBuildingListBlocks(_largeTownBuildings, position, radius, feetHeight)) return true;

            int minX = TownBuildingBucket(position.x - radius), maxX = TownBuildingBucket(position.x + radius);
            int minZ = TownBuildingBucket(position.z - radius), maxZ = TownBuildingBucket(position.z + radius);
            for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                    if (_townBuildingBuckets.TryGetValue(new Vector2Int(x, z), out var bucket) &&
                        TownBuildingListBlocks(bucket, position, radius, feetHeight)) return true;
            return false;
        }

        private bool TownBuildingListBlocks(List<Rect> footprints, Vector3 position, float radius, float feetHeight)
        {
            foreach (var rectangle in footprints)
            {
                if (_townLowColliders.TryGetValue(rectangle, out float lowTop) && feetHeight + TownGroundTolerance >= lowTop) continue;
                if (position.x > rectangle.xMin - radius && position.x < rectangle.xMax + radius &&
                    position.z > rectangle.yMin - radius && position.z < rectangle.yMax + radius)
                    return float.IsNegativeInfinity(HomeRoofGround(position));
            }
            return false;
        }

        private bool TownWallCellsBlock(Vector3 position, float radius)
        {
            // _walls is already a spatial hash. No rebuild/versioning needed when a
            // wall is created/destroyed; retain the exact strict boundary comparison.
            float reach = .5f + radius;
            if (reach <= 0f) return false;
            if (reach > 16f)
            {
                foreach (var cell in _walls)
                    if (Mathf.Abs(position.x - cell.x) < reach && Mathf.Abs(position.z - cell.y) < reach) return true;
                return false;
            }
            for (int z = Mathf.CeilToInt(position.z - reach); z <= Mathf.FloorToInt(position.z + reach); z++)
                for (int x = Mathf.CeilToInt(position.x - reach); x <= Mathf.FloorToInt(position.x + reach); x++)
                    if (Mathf.Abs(position.x - x) < reach && Mathf.Abs(position.z - z) < reach &&
                        _walls.Contains(new Vector2Int(x, z))) return true;
            return false;
        }
    }
}
