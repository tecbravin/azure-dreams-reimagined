using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Interior_0e_restaurant.unity: side walls x9/34, rear wall z9,
        // exit mat (17.5,18.5). Fill omitted front/rear spans while retaining
        // the one-cell front doorway; window gaps are not walkable exits.
        private static readonly Rect[] RestaurantEntranceWall =
        {
            Rect.MinMaxRect(9f, 8.98f, 34f, 9.02f),
            Rect.MinMaxRect(9f, 18.98f, 17f, 19.02f),
            Rect.MinMaxRect(18f, 18.98f, 34f, 19.02f),
        };

        private void AddRestaurantEntranceWallCollision(TownInteriorScene room)
        {
            if (!room || room.interiorId != "Interior_0e_restaurant") return;
            _townBuildings.AddRange(RestaurantEntranceWall);
        }
    }
}
