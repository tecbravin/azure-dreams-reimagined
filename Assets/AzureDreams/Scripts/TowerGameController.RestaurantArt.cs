using AzureDreamsReimagined.Rendering;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private GameObject CreateRestaurantDishArt(int dish, Vector3 position)
        {
            string resource = "Town/Restaurant/Dishes/Dish" + dish.ToString("D2");
            if (!AssetMode.Load<Texture2D>(resource)) return null;
            var root = new GameObject(RestaurantMeals[dish].English);
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            var art = new GameObject("Meal artwork");
            art.transform.SetParent(root.transform, false);
            art.AddComponent<SpriteRenderer>();
            art.AddComponent<TownObjectSpriteView>().Configure(resource, 64f, 48f, new Vector2(.5f, .1875f));
            art.AddComponent<CameraFacingSprite>();
            _generated.Add(root);
            return root;
        }

        private int RandomRestaurantPatronMeal(int first = -1, int second = -1)
        {
            // Cosmetic draw: only native menu prices strictly below 300 G, no repeats at one table setup.
            int eligible = 0;
            for (int i = 0; i < RestaurantMeals.Length; i++)
                if (RestaurantMeals[i].Gold < 300 && i != first && i != second) eligible++;
            if (eligible == 0) return 0;
            int selected = Random.Range(0, eligible);
            for (int i = 0; i < RestaurantMeals.Length; i++)
                if (RestaurantMeals[i].Gold < 300 && i != first && i != second && selected-- == 0) return i;
            return 0;
        }

        private void AddRestaurantHunterGlass(GameObject plate)
        {
            var glass = new GameObject("Hunter cup");
            glass.transform.SetParent(plate.transform, false);
            glass.transform.localPosition = new Vector3(.37f, 0f, .07f);
            glass.AddComponent<SpriteRenderer>();
            glass.AddComponent<TownObjectSpriteView>().Configure("Town/InteriorProps/Glass",128f,48f,new Vector2(.5f,.375f));
            glass.AddComponent<CameraFacingSprite>();
        }
    }
}
