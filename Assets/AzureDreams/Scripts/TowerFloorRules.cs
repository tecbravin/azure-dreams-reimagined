namespace AzureDreamsReimagined
{
    public static class TowerFloorRules
    {
        internal const int BeldoFloor = 40;
        internal const int GuyFloor = 140; // 100th of the second tower: Guy alone in his arena
        public static bool AllowsRandomMonsters(int floor) => floor > 0 && floor != 2 && floor != BeldoFloor && floor != GuyFloor;
    }
}
