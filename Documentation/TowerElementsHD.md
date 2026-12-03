# Tower elements HD

2026-12-01. Redesigned-only extension of `TowerSurfacesHD.md`.

The built-in imagegen tool produced four water/material patterns, seven registered texture sheets covering all 24 procedural themes and both fixed sets, a first-floor architectural detail sheet, and rock/ice materials. Sources, extracted references, exact prompts, backups, manifests and comparisons are in `ArtExperiments/TowerElementsHD/`. These are artistic restorations based on the extracted layouts, not newly extracted original graphics.

- Water: 26 matching `Resources/Reimagined/Tower/Retail/water_*.png` overlays at 256×256, versus native 32×32. Only the 15 themes drawn as wide caustic loops (t2, v00, v03, v06, v08-v12, v14-v19) use the generated sample; the other 11 (t1 clouds, v01/v04/v13/v23 dense ripples, v02/v05/v07/v20-v22 slanted waves) are seamless sharpened upscales of their own native frame since 2026-12-01, because the generated drawing did not match. Technical boundary blending makes opposite edges identical. The native two-pixel/30 Hz scrolling, opacity, UVs and existing water shader remain unchanged. The fixed Beldo set retains its existing non-scrolling behaviour.
- Atlas details: page 0x99 local U0–95/V0–127 restored across all palette entries in the 26 existing 2× HD atlases. This contains the native motifs used on blocks, ramps, corridors, doorway transitions and decorative surfaces. The first-floor brazier bowl uses this region too; it now has the native registered bowl pattern rather than a generic floor repaint. Page 0x98 U0–127/V0–127 is also restored for the first-floor `tiles_t2` architectural details. Existing HD pixels outside these patches, every alpha value, native geometry, UVs, combo tables and Classic PNGs are preserved.
- Volcano rock and Glacier ice wall: the original implementation uses a sphere and a blue cube, respectively. `TowerObstacleArtView` supplies a faceted boulder and beveled ice slab with painted 512px materials in Redesigned. It restores the exact original mesh/material/tint in Classic, reuses its generated visual assets across mode changes and destroys them with the object. No Update method, new physics collider or gameplay-rule change. Ice's HD mesh cancels the Koh-only +0.55 offset inherited from `CellPosition`, placing it on the ground without moving its root or changing Classic presentation.

`RetailWaterMaterial` uses Bilinear for HD and Point for the native strip. `RefreshRetailSurfaceStyle` refreshes water as well as atlas textures, retaining Repeat, material identity and scrolling offsets. `TowerObstacleSurface.shader` supports the existing tower light pools and a restrained ice sheen; it is included in shader warm-up.

Native evidence: `Tools/extract_tower_retail.py:water()` extracts VRAM U96–127/V64–95. `geometry_29` kinds5–106 use the restored page99 region for terrain/passages. `geometry_2b` kind111 samples page99/CLUT7140 U32–95/V64–127 and 70C0 U64–95/V128–159; kind81 samples the first-floor arch. Kind115's procedural natural foliage and separate root material remain in place. Trap icons already have HD overlays; existing flames, particle banks, backdrop effects and monster sheets are not regenerated here.

Reproduce: run `Tools/install_tower_surfaces_hd.py` first if rebuilding the older walls/floors, then `Tools/install_tower_elements_hd.py`. The latter preserves current non-patch HD pixels; its first-run backups are retained separately for comparison. It performs only crop/resample, native palette transfer, alpha registration and boundary blending on imagegen artwork. Do not use the older surface installer alone to rebuild this layered result.

Validation outside Play, without PlayerPrefs/save writes:

- Offline: 26 water seams on both axes, 26 original atlas/combo hashes, exact alpha and unchanged prior HD pixels outside the patches.
- `Validation/TowerSurfacesHD/Validate.cs`: 26 imports, 52 style loads, 26 native combo tables and normalized dimensions.
- `Validation/TowerElementsHD/Water.cs`: 104 style/material/offset checks, native 16-step UV loop, 0 bytes allocated over 256 update calls, eight GPU previews with the production water shader.
- `Geometry.cs`: twelve GPU previews using six native tiles and the production quad appender/retail shader: block, leafy doorway, elevated transition, corridor, brazier and arch.
- `Obstacles.cs`, `Spawn.cs` and `Render.cs`: primitive/Classic restoration, cache/lifecycle, actual ice factory and rock marker, HD feet at ground level, root/physics invariants and GPU views. Results and PNGs are alongside the snippets.

Full gameplay traversal and a WebGL build were not run. The generated materials are artistic interpretations; the underlying collision, generation probabilities, native timing and Classic resources were not replaced.
