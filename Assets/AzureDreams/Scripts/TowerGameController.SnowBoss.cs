using AzureDreams.Core;
using UnityEngine;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static readonly BossEncounter RedSnowman = new()
        {
            Floor = 90, Species = MonsterSpecies.SNOWMAN,
            Palette = MonsterPaletteVariant.Fire, HdPalette = "white_red", ExtraHealth = 60
        };

        private ActorRecord _snowBlue, _snowRed;
        private bool _jumpBlue, _jumpRed;
        private int _snowDefeats;

        private bool PlanSnowman(CreatureState creature, bool seesKoh, Vector2Int koh)
        {
            var actor = creature.Actor;
            bool blue = actor == _snowBlue;
            if (!blue && actor != _snowRed) return false;
            int turn = _completedTowerTurns - _floorBossTurnStart + 1;
            if (turn % (blue ? 4 : 5) == 0 && ActorRoomAt(creature.Cell) >= 0)
            {
                if (blue) _jumpBlue = true;
                else _jumpRed = true;
                return true;
            }
            if (!seesKoh) return false;
            var from = creature.Cell;
            int distance = SpeciesDistance(from, koh);
            if (distance < 2 || distance > 8) return false;
            var direction = HeadingStep(RoundedHeading(from, koh).Heading);
            if (IsAligned(from, koh) && IceBoulderPathClear(from, koh) && RollActorRange(4) == 0)
                return QueueIceBoulder(actor, creature.View, from, direction);
            return distance == 2 && RollActorRange(4) == 0 &&
                TryQueueSpeciesObstacle(actor, creature.View, from, direction);
        }

        // Choose after ordinary moves, so the second landing sees the first.
        private bool FindSnowTile(Vector2Int from, out Vector2Int selected)
        {
            selected = default;
            int index = ActorRoomAt(from);
            if (index < 0) return false;
            var dungeon = _towerFloorLayout.Dungeon;
            var room = dungeon.Rooms[index];
            int count = 0;
            for (int y = room.Y; y < room.Y + room.Height; y++)
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (cell == from || cell == _towerFloorLayout.StairsDownCell ||
                    (dungeon.GetFlags(x, y) & (ushort)CoreDungeon.TileFlag.HasItem) != 0 ||
                    dungeon.Grid[y, x] != CoreDungeon.TileType.Floor ||
                    (_blueCollarAlly != null && cell == _blueCollarAlly.Cell) ||
                    !IsOpenSpeciesTile(cell)) continue;
                if (RollSpawnRange(++count) == 0) selected = cell;
            }
            return count > 0;
        }

        private bool JumpSnowman(ActorRecord actor)
        {
            int index = CreatureIndexOf(actor);
            if (index < 0 || actor.Hp == 0) return false;
            var creature = _creatures[index];
            if (!FindSnowTile(creature.Cell, out var landing)) return false;
            SetActorCell(actor, landing);
            creature.Cell = landing;
            _creatures[index] = creature;
            if (SeesMonsterFight(landing)) PlayRetailSound(RetailSfx.Jump, at: CellPosition(landing));
            return true;
        }
    }
}
