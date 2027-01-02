using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Items left lying on the ground in town when Koh changes scene are not lost: they go into a pool of at most
    /// <see cref="TownLostItemPoolMax"/> items (oldest dropped first) and reappear one at a time, each time Koh breaks a
    /// pot in town (thrown at a wall or run over with the Aura Bike). The pool lives as long as the controller (this play
    /// session); it is not written to the save file.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int TownLostItemPoolMax = 80;
        private readonly LinkedList<DungeonItemEntry> _townLostItemPool = new();

        /// <summary>Called when the scene is torn down: every item still on the town ground goes into the pool.</summary>
        private void PoolTownDroppedItems()
        {
            foreach (var drop in _townDroppedItems.Values) AddToTownLostItemPool(drop.item);
            foreach (var stack in _townItemStacks.Values)
                foreach (var entry in stack) AddToTownLostItemPool(entry.item);
        }

        private void AddToTownLostItemPool(DungeonItemEntry item)
        {
            if (item == null) return;
            _townLostItemPool.AddLast(item);
            while (_townLostItemPool.Count > TownLostItemPoolMax) _townLostItemPool.RemoveFirst();
        }

        /// <summary>A pot broke at <paramref name="position"/>: the next pooled item (if any) appears on the ground there.</summary>
        private void ReleasePooledTownItem(Vector3 position)
        {
            if (_area != Area.Town || _townLostItemPool.Count == 0) return;
            var item = _townLostItemPool.First.Value;
            _townLostItemPool.RemoveFirst();
            var cell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
            if (_walls.Contains(cell) || !PlaceInventoryItem(cell, item))
                _townLostItemPool.AddFirst(item); // nowhere to put it here: keep it for the next pot
        }
    }
}
