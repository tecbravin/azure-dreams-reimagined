# Monster sprites from the retail ROM

Run from the project root with Python and Pillow installed:

```powershell
python Tools/extract_monster_sprites.py '../Azure Dreams.bin' --install
```

The extractor reads `DUNGEON/DUNGEON.BIN` directly from the raw disc image and verifies its SHA-256 before exporting. The default destination is `../extracted_assets/rom_monster_sprites`: 46 species, 7,602 unique pose chains, PNG sheets, per-species animation commands/ticks, a manifest and a contact sheet. Dynamic source canvases preserve the bounds of local sprite parts. Parts referencing shared VRAM are recorded as omitted; these sheets do not reconstruct shared spell effects.

`--install` also rebuilds 39 indexed runtime action atlases using the existing action profiles. These use five direction rows, twenty action columns (twenty-one for Viper and Zu), and 128px cells with 16px padding around the former 96px canvas. The runtime compensates the pivot so padding does not change monster scale or ground alignment. The existing profiles sample poses and supply fallbacks for unsupported actions; the complete source timing remains in the exported JSON.

Runtime atlases in `Resources/Monsters/RetailActions` take priority over community fallback sheets, including streamed community animations. This corrects incomplete fallback actions for Arachne, Kraken, Weadog and other regular monsters. Existing specialized players for Kewne, Frog, Flame, Pulunpa, Troll, Noise and Cyclone remain in use. Indexed atlases require linear, uncompressed RGBA32 import, point filtering and no alpha color dilation.

Validation: Unity compilation passed. An isolated preview exercised the actual fallback entry point for all 39 native atlases, checked 3,910 sprite rectangles and padded pivots, and selected idle/walk/attack/magic/sleep in four directions without exceptions or save writes. Source-part bounds auditing found a maximum 7px overflow in the former canvas; the new 16px padding covers every audited action pose.
