using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void SetupRestaurantPatronMeals()
        {
            if (StoryRoom != RestaurantRoom || PattyAloneInRestaurant) return;
            int dar = RandomRestaurantPatronMeal();
            int bet = RandomRestaurantPatronMeal(dar);
            int hunter = RandomRestaurantPatronMeal(dar, bet);
            PlaceRestaurantPatronMeal("dar", dar);
            PlaceRestaurantPatronMeal("bet", bet);
            var hunterPlate = PlaceRestaurantPatronMeal("restaurant_hunter", hunter);
            if (!hunterPlate) return;
            AddRestaurantHunterGlass(hunterPlate);
        }

        private GameObject PlaceRestaurantPatronMeal(string id, int dish)
        {
            var patron = FindStoryActor(id);
            if (!patron || !patron.gameObject.activeInHierarchy) return null;
            // Same captured table top and seat-to-plate spacing as Koh's meal.
            var position = patron.transform.position;
            return CreateRestaurantDish(dish, new Vector3(position.x + .05f, .78f, 13.5f));
        }
    }
}
