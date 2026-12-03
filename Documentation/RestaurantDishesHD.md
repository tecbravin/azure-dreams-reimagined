# Restaurant dishes

Patty's 15 menu IDs now create sprite artwork instead of the primitive plate/food fallback when the art exists. Classic uses imported original pixels and Redesigned uses a painted HD counterpart. Both use the same canvas, pivot, occupied scale and table position through `TownObjectSpriteView`; the food root remains fixed while only its artwork faces the camera.

Original source: `../extracted_assets/spriters_resource/PlayStation - Azure Dreams - Miscellaneous - Restaurant Dishes.png`, 128×71, credited “Rip by Davias”, SHA256 `6763b1ecff473f83c2c2521f900077216a88a30587d5ec24332826c34b020698`. The similarly named 512×284 file already inside Assets is a painted interpretation and was **not** used as the source of Classic pixels.

`Tools/install_restaurant_dishes_hd.py` records source crop rectangles and hashes in `ArtExperiments/RestaurantDishesHD/native-manifest.json`. There are 12 native pictures for 15 orders: the four sushi orders share the source platter. Matching pictures to food names is visual inference, not a decoded retail VM picture-ID table; separate original sushi colour palettes have not been confirmed. The 15 names/prices remain those from `Town/Retail/restaurant_meals.json` (TOWN.BIN text offsets 0x569960–0x56C61A).

The HD art uses a three-quarter view, thicker porcelain rims, elevated food and contact shadows to suggest volume. It remains sprite art, not new physical dish meshes. Built-in imagegen sources and prompts are retained under `ArtExperiments/RestaurantDishesHD/` and `ArtExperiments/InteriorObjectsHD/PROMPTS.json`. The initial top-down experiment is retained but not installed.

`TowerGameController.RestaurantArt.cs` handles dish loading and the hunter's glass. NPC orders are three distinct random choices from the ten meals strictly below 300G. The existing Patty-alone event guard hides the dishes with the NPCs. Patty's actual order still uses the selected menu ID.

Validation: `Validation/RestaurantDishesHD/Validate.cs` checks all 15 IDs, 60 style selections, 30 cache reuses, invalid IDs, 3,000 NPC meal choices, distinct orders and all ten eligible meals. It restores Unity Random state and never enters Play Mode or writes PlayerPrefs. `Render.cs` also passed four GPU views: all 15 actual dish objects, both styles, two camera angles, table height .78. Preview: `Validation/RestaurantDishesHD/render.png`.
