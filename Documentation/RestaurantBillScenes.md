# Restaurant unpaid-meal escort

The owner reported the earlier dishwashing escort crossed the kitchen partition. `TowerGameController.RestaurantBillScenes.cs` formerly walked from x18,z15.5 straight to x30,z15.5 and then x30,z13. The captured restaurant's divider has a solid upper span x26..27,z12.25..19, so that route crossed the wall. Its doorway is z10.75..12.25.

`RestaurantDishDoorRoute` now takes Koh around the dining table through x24.5,z15.5, turns to z11.5 and crosses the doorway at its center, reaching x27.5,z11.5 before approaching Coppe. Patty follows the same corridor; her final standing point (29,11.5) stays separate from Koh (30,12) and Coppe (31,12). Koh faces +Z toward the captured worktop x29..32,z13..14. The scene does not identify a separate sink fixture, so the standing point is inferred from the counter, not extracted native choreography.

On arrival, Patty says: "Father. He hasn't got enough money to pay." / "Pai, ele não tem dinheiro para pagar." Dismissing that page starts `PlayRestaurantPattyReturn`, reversing the doorway route and restoring Patty's exact starting position and direction. Only then does the continuation show Coppe's dishwashing dialogue. Both the failed payment and the explicit insufficient-money choice use this sequence. Debt settlement still occurs at the existing end of the washing dialogue. Running away remains a separate exit sequence.

Movement and return lock game input with `_restaurantMealAnimating`, released in `finally`; dialogue uses the existing story prompt. No scene, prefab, collision geometry or save format changes.

Validation uses inactive isolated Editor objects only. See `Validation/RestaurantBillScenes/Route.cs` and its result file for trajectory collision probes, arrival-before-dialogue and return-before-continuation checks. No owner gameplay or saves are driven.
