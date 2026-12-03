# Building exteriors HD

The Redesigned exterior artwork follows the original captured facade, roof, window and ornament UV islands. `Tools/prepare_building_exteriors_hd.py` gathers 191 reference motifs from the minimum/maximum town captures and construction geometry. Imagegen repaints the reference grids; `Tools/install_building_exteriors_hd.py` registers each motif into the existing atlas layout and retains the native alpha mask and untouched regions.

`BuildingExteriorArtCatalog` maps the actual native Texture2D identities to separate HD resources. Equal page/CLUT filenames are not interchangeable between captures; SHA-256 identifies the corresponding artwork. `TownExteriorArtView` applies registered textures through indexed material property blocks, preserving shared materials, existing effects and the original Classic state. It refreshes on art-style events, with no per-frame work.

The adapter is configured after construction, facade repair, vegetation and moving doors have been created. It scans the controller's exterior hierarchy. Doors retain their original hinges, animations and native masks. Geometry, collision, town progression and gameplay are unchanged.

## Reproduction

1. Run the preparation tool with Pillow and NumPy available.
2. Generate the twelve reference grids and five-door sheet with imagegen, preserving cell registration.
3. Run the installer with Pillow and NumPy.
4. Run `Validation/BuildingExteriorsHD/Import.cs` through Unity Editor script eval outside Play Mode.
5. Run the isolated validation and GPU previews. Never call BuildTownMap in a test: its construction setup may touch player progression.

## Completed validation — 2026-12-01

- Twelve imagegen grids (191 motifs) and a five-door sheet produced 155 HD atlases, 282 source-identity bindings and 5,262 registered patches. Atlases are 1024 square; doors are 512×1024.
- `ArtExperiments/BuildingExteriorsHD/offline-result.json`: all native SHA-256 values unchanged, all original alpha masks exact at the new resolution, and every unpainted atlas region unchanged from nearest-neighbour native enlargement.
- `runtime-materials.json`: the three gameplay scenes use the same 125 retail town materials. Every actual native texture path is covered by the input inventory; the two materials additional to the prefab are covered too.
- `Validation/BuildingExteriorsHD/runtime-result.json`: all 282 catalog identities and 155 imported textures checked, including actual mip levels, sRGB, trilinear filtering, alpha coverage and anisotropy; four style switches preserve indexed/global property blocks and shared materials. Configure is idempotent and disabling restores native state. The fixture explicitly drives lifecycle methods in Edit Mode and cleans up in an isolated additive scene.
- `render-result.json` and `comparison.png`: ten GPU views, Classic/HD pairs of the town overview, Cherrl neighbourhood, monster shop, temple and windmills. Camera targets come from native door placements and existing windmill anchors. Every pair differs visibly through the actual material-property-block adapter.
- `construction-result.json` and `construction-comparison.png`: 24 GPU views across all twelve construction meshes, with 104 HD material-slot assignments. The fixture reconstructs the extracted mesh data directly, avoiding progression logic. It does not include the runtime Cherrl facade repair, swinging doors or procedural vegetation; those systems and their geometry were not changed.
- HD textures use mipmaps with alpha coverage (cutoff .01), trilinear filtering and anisotropy 4. The first no-mipmap comparison is retained as `construction-before-mips.png`. Original Classic imports are untouched. No moving-camera gameplay or WebGL build was run.
- Unity CLI 1.1.0 (confirmed current): recompile succeeded with zero errors. Final Console ground truth: zero errors, one pre-existing warning. Graphify updated to 30,741 nodes; twelve large JSON sources retained prior AST records after extraction warnings, including existing inventories. Runtime classes were indexed. `CODE_INDEX.md` regenerated.

No owner gameplay or saves were used. `GENERATION.md`, the reference grids, generated source images and installer manifest retain artwork provenance and reproducible registration.
