# Restaurant wall collision

Interior_0e_restaurant.unity already contains side-wall footprints at x9 andx34 and partialrearwall atz9. The front wall was absent and rear spans at windows were open. TowerGameController.RestaurantCollision.cs registers continuousrearwallx9..34,z8.98..9.02 and twofrontspansx9..17/18..34,z18.98..19.02 afterroom.CollisionFootprints inAdoptInterior. One-cell openingx17..18 aligns with entry/exitmat17.5,18.5 and stayswide enoughforKohcollisionradius.30. Existing sidewallsandfurniture/divider retained.

These footprints use the same kinematic movement collision as other interior walls (TownPositionOpen/MoveInTown substeps); adding a PhysXCollider alone would not block this controller. Collision appliesbothClassic/Reimagined. No scene/prefab/material changes. TestsinValidation/RestaurantCollision/Validate.cs useinactiveisolatedcontroller, noPlay/saves.

Editor validation passed97wallprobes/20doorpathprobes withradius.30,3spans andwrongroomguard. This exercises the same footprint expansion rule used by movement; did not run gameplay or a full door transition. Compile0errors0warnings/currentConsole0errors0warnings.
