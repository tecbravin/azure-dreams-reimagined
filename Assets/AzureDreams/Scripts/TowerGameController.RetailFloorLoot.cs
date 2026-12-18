using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Retail floor-loot rules that sit around the weighted table (dungeon/level/spawn.c):
    /// populate_floor_item_records' Pita counter and the first tower's gold budget.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // Setup global 0x209E: +0x33..0x36 per floor; once past 0x100 a 1-in-4 roll turns the next
        // generated item into a Pita (1/16 Big Pita) and keeps only the low nibble. Lives for one run
        // (not stored in checkpoints).
        private int _pitaFindCounter;

        private void ResetRetailFloorLoot() => _pitaFindCounter = 0;

        private void ApplyRetailPitaFind()
        {
            var items = _towerFloorLayout?.Dungeon?.FloorItems;
            if (items == null) return;
            _pitaFindCounter += 0x33 + (_towerRun.Rng.Next() & 3);
            if ((_towerRun.Rng.Next() & 3) != 0 || _pitaFindCounter < 0x101) return;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null || item.Kind is MonsterEgg.Kind or ItemSystem.Kind.Coin or QuestItemKind) continue;
                byte pita = (_towerRun.Rng.Next() & 0xF) == 0 ? ItemSystem.Id.BigPitaFruit : ItemSystem.Id.PitaFruit;
                items[i] = new DungeonItemEntry(pita, ItemSystem.Kind.Fruit, 0, 0);
                _pitaFindCounter &= 0xF;
                return;
            }
        }

        // generate_random_dungeon_item_drops, mode 0: 75 G below floor 12, 200 G on floors 12-21, 700 G from 22.
        private int FirstTowerGoldBudget => _floor < 12 ? 75 : _floor < 22 ? 200 : 700;
    }
}
