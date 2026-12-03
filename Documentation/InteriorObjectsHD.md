# Interior furniture and small props HD

Redesigned uses 777 registered texture overlays across the 42 captured interior scenes. Wooden chair backs, bed/cushion fragments, cabinet panels, bookshelves, crockery shelves, tables, lamp housings and decorative trim receive painted detail wherever their original texture islands match a verified reference. Cabinet doors have recessed panels, darker inner corners and raised mouldings; `InteriorObjectSurface` adds restrained relief lighting on the existing 3D surfaces. This improves apparent depth without changing room geometry or collision.

`TownInteriorScene.HdObjects.cs` resolves `Town/InteriorObjects/<interiorId>/<native texture name>` through `AssetMode.Load`. Only surfaces with an overlay use the relief shader. Classic restores the captured texture, shader and texture properties; selected home wallpaper remains applied. Shared source materials are never edited.

`Tools/install_interior_objects_hd.py` matches exact 32px native colour-index topology, transfers palette differences, and preserves native alpha. Unmatched cells retain their original pixels. The catalog is the actual 1,510 texture references in `ArtExperiments/InteriorObjectsHD/scene-textures.json`, rather than every unused capture. The manifest records every changed cell. This is a registered restoration, not a claim that every interior texel or separately purchased animated furnishing has been redrawn.

Bottle, Glass, TableProp and SmallCloth have separate HD artwork under `Resources/Reimagined/Town/InteriorProps/`, each capped at 2048px with its native occupied bounds preserved. `TownObjectSpriteView` caches both art styles, preserves world size/pivot, responds to style changes and owns its generated sprites. Existing original prop files are unchanged.

Art was generated with the built-in imagegen tool. Sources, references and exact prompts are in `ArtExperiments/InteriorObjectsHD/` (`PROMPTS.json`). Python performs registration, crop, resampling, palette transfer and alpha restoration only.

## Validation

- `Validation/InteriorObjectsHD/Validate.cs`: 777 overlay links, 42 rooms, 6,044 style/material checks, four refreshes, missing-art fallback and 1,510 unchanged serialized source slots.
- `RenderRooms.cs`: eight complete room renders and eight furniture closeups across both styles; library, house, blacksmith and restaurant. No Play Mode or save writes.
- `Validation/RestaurantDishesHD/Validate.cs`: 16 additional small-prop style/size checks.
- `AlphaClip.cs`: real mixed-alpha atlas rendered with 13,196 backing pixels visible through the cutout and 22,503 opaque furniture pixels; current shader has no errors.

Full-room previews are `Validation/InteriorObjectsHD/rooms-full-geometry.png`; closeups are `rooms-furniture-closeup.png`. Separate purchased home-goods atlases use their existing native pipeline and are outside this captured-room restoration.
