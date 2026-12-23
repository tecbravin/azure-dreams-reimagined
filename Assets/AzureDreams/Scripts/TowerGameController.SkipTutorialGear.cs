using UnityEngine;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void PlaceSkippedTutorialStarterGear()
        {
            // The no-tutorial route starts in the regular first-floor entrance room.
            // Keep the lesson's basic loadout available even when that lesson is skipped.
            if (_floor != 1 || SeedSurvival || _tutorialRun || !_starterJoinedThisRun || _towerFloorLayout?.Dungeon == null ||
                _towerItemTraps == null) return;

            var dungeon = _towerFloorLayout.Dungeon;
            var arrivalCell = _towerEntranceEdge + _towerEntranceInward * 3;
            int roomIndex = -1;
            int closestRoomDistance = int.MaxValue;
            for (int i = 0; i < dungeon.RoomCount; i++)
            {
                var room = dungeon.Rooms[i];
                int dx = arrivalCell.x < room.X ? room.X - arrivalCell.x :
                    arrivalCell.x >= room.X + room.Width ? arrivalCell.x - (room.X + room.Width - 1) : 0;
                int dy = arrivalCell.y < room.Y ? room.Y - arrivalCell.y :
                    arrivalCell.y >= room.Y + room.Height ? arrivalCell.y - (room.Y + room.Height - 1) : 0;
                int distance = dx + dy;
                if (distance >= closestRoomDistance) continue;
                closestRoomDistance = distance;
                roomIndex = i;
            }
            if (roomIndex < 0) return;

            var layoutRoom = dungeon.Rooms[roomIndex];
            var entryRoom = new RectInt(layoutRoom.X, layoutRoom.Y, layoutRoom.Width, layoutRoom.Height);
            PlaceStarterItem(SeedStarterItem(0) ?? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Sword, 2, roll: 184), entryRoom, arrivalCell);
            if (SeedStarterItem(2) is { } ball) PlaceStarterItem(ball, entryRoom, arrivalCell);
            PlaceStarterItem(SeedStarterItem(1) ?? TowerItemTrapManager.CreateTowerEquipment(AzureDreams.Core.ItemSystem.Kind.Shield, 4, roll: 184), entryRoom, arrivalCell);
            // The same Medicinal Herb and Pulunpa egg as on the tutorial floor (PlaceTutorialContents).
            PlaceStarterItem(AzureDreams.Core.ItemSystem.CreateFloorItem(1, AzureDreams.Core.ItemSystem.Kind.Herb, 20), entryRoom, arrivalCell);
            PlaceStarterItem(SeedStarterItem(3) ?? MonsterEgg.Encode((byte)AzureDreams.Core.MonsterSpecies.PULUNPA, color: 5, identified: false, heat: 80), entryRoom, arrivalCell);
        }

        private void PlaceStarterItem(AzureDreams.Core.DungeonItemEntry fresh, RectInt room, Vector2Int arrivalCell)
        {
            var dungeon = _towerFloorLayout.Dungeon;
            AzureDreams.Core.DungeonItemEntry existing = null;
            Vector2Int existingCell = default;

            // Reuse a generated copy if one exists elsewhere, preserving its modifier
            // and flags rather than creating a duplicate or replacing its record.
            for (int y = 0; y < _towerFloorLayout.SideLength; y++)
            for (int x = 0; x < _towerFloorLayout.SideLength; x++)
            {
                var cell = new Vector2Int(x, y);
                var item = _towerItemTraps.GetItemAt(cell);
                if (item == null || item.Kind != fresh.Kind || item.Subtype != fresh.Subtype) continue;
                if (room.Contains(cell)) return;
                if (existing != null) continue;
                existing = item;
                existingCell = cell;
            }

            Vector2Int target = default;
            int nearestDistance = int.MaxValue;
            bool hasTarget = false;
            for (int y = room.y; y < room.y + room.height; y++)
            for (int x = room.x; x < room.x + room.width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (dungeon.Grid[y, x] != CoreDungeon.TileType.Floor ||
                    cell == _towerFloorLayout.StairsDownCell || cell == _towerFloorLayout.StairsUpCell ||
                    (_familiar && cell == _familiarCell) ||
                    (dungeon.GetFlags(x, y) & (ushort)(CoreDungeon.TileFlag.HasItem | CoreDungeon.TileFlag.HasTrap |
                        CoreDungeon.TileFlag.HasActor | CoreDungeon.TileFlag.Blocked | CoreDungeon.TileFlag.Door)) != 0 ||
                    HasFixedRoomTrap(cell)) continue;

                int distance = Mathf.Abs(cell.x - arrivalCell.x) + Mathf.Abs(cell.y - arrivalCell.y);
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                target = cell;
                hasTarget = true;
            }
            if (!hasTarget) return;

            if (existing != null) existing = _towerItemTraps.TakeItem(existingCell);
            var starterItem = existing ?? fresh;
            if (!_towerItemTraps.TryPlaceItem(target, starterItem) && existing != null)
                _towerItemTraps.TryPlaceItem(existingCell, existing);
        }

        private bool HasFixedRoomTrap(Vector2Int cell)
        {
            var traps = _towerFloorLayout.Retail?.RoomTraps;
            if (traps == null) return false;
            foreach (var trap in traps)
                if (trap.Cell == cell) return true;
            return false;
        }
    }
}
