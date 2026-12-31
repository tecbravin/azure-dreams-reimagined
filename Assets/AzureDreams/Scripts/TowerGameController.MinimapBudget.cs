using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly HashSet<Vector2Int> _mapProcessedCells = new();
        private readonly Dictionary<Vector2Int, bool> _mapSight = new();
        private Vector2Int _mapSightOrigin, _mapDoorEdge, _mapDoorInward;
        private int _mapDoorWidth;
        private bool _mapDoorClosed, _mapSightValid;
        internal int MinimapTerrainSearches { get; private set; }
        internal int MinimapTextureUploads { get; private set; }
        internal int MinimapSightQueries { get; private set; }
        private static readonly ProfilerMarker MinimapTerrainMarker = new("Azure.Minimap.Terrain");
        private static readonly ProfilerMarker MinimapUploadMarker = new("Azure.Minimap.Upload");
        private static readonly ProfilerMarker MinimapSightMarker = new("Azure.Minimap.Sight");

        // Called by every controller mutation of the passage sets and terrain. Keep the
        // discovered pixels, but recompute the current cell even if Koh hasn't moved.
        private void InvalidateMinimapTopology()
        {
            _indexedDungeon = null;
            _exitsByRoom.Clear();
            _mapLastPlayerCell = null;
            _mapProcessedCells.Clear();
            _revealedMapRooms.Clear();
            _mapSightValid = false;
        }

        private bool AddTowerWall(Vector2Int cell)
        {
            if (!_walls.Add(cell)) return false;
            InvalidateMinimapTopology();
            return true;
        }
        private bool RemoveTowerWall(Vector2Int cell)
        {
            if (!_walls.Remove(cell)) return false;
            InvalidateMinimapTopology();
            return true;
        }
        private void ClearTowerWalls() { _walls.Clear(); InvalidateMinimapTopology(); }
        private void AddNpcCell(Vector2Int cell) { _npcCells.Add(cell); InvalidateMinimapTopology(); }
        private bool RemoveNpcCell(Vector2Int cell)
        {
            if (!_npcCells.Remove(cell)) return false;
            InvalidateMinimapTopology();
            return true;
        }
        private void ClearNpcCells() { _npcCells.Clear(); InvalidateMinimapTopology(); }

        private bool MinimapHasSight(Vector2Int destination)
        {
            bool closed = _innerTowerDoor && _innerTowerDoor.gameObject.activeInHierarchy &&
                _innerTowerDoor.OpenAmount < .98f;
            if (!_mapSightValid || _mapSightOrigin != _playerCell || _mapDoorClosed != closed ||
                _mapDoorEdge != _towerEntranceEdge || _mapDoorInward != _towerEntranceInward ||
                _mapDoorWidth != _towerEntranceWidth)
            {
                _mapSight.Clear();
                _mapSightOrigin = _playerCell;
                _mapDoorClosed = closed;
                _mapDoorEdge = _towerEntranceEdge;
                _mapDoorInward = _towerEntranceInward;
                _mapDoorWidth = _towerEntranceWidth;
                _mapSightValid = true;
            }
            if (_mapSight.TryGetValue(destination, out bool visible)) return visible;
            using var marker = MinimapSightMarker.Auto();
            MinimapSightQueries++;
            visible = FamiliarHasSight(_playerCell, destination);
            _mapSight[destination] = visible;
            return visible;
        }

        private bool RevealMinimapPixel(int index)
        {
            if (_mapPixels[index].a == MapFloorColor.a) return false;
            _mapPixels[index] = MapFloorColor;
            return true;
        }
    }
}
