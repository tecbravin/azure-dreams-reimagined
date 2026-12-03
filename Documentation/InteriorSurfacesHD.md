# Interior floors, walls and detail objects HD

The Redesigned captured-room loader uses the same registered overlay path as the furniture restoration: `Reimagined/Town/InteriorObjects/<room>/<native texture name>`. Classic keeps the captured source texture. No scene mesh, UV, collider, resident position or save data is changed by this art installation.

`ArtExperiments/InteriorSurfacesHD/interior-floor-wall-uv-catalog.json` inventories the geometry of all 42 rooms. Floor/wall references are selected from actual horizontal ground faces and large vertical faces, excluding the common exterior paving pages 10/13; Fortune House's raised floors at heights 2 and 4 are included. The selection contains 293 distinct native colour-index tile layouts. Matching index topology permits palette variants to use the same painted reference while retaining their own colours. Flat unused cells are left alone.

The 19 generated reference sheets each contain up to sixteen isolated UV tiles. `Tools/install_interior_details_hd.py` crops those sheets, registers every patch, transfers CLUT colour differences, restores native alpha and preserves existing HD pixels outside the patches. Runtime atlases are 1024×1024 (native 256×256). Backups and a per-output source hash/tile manifest are retained in `ArtExperiments/InteriorDetailsHD/`. Do not rerun the older furniture-only installer over these outputs; if rebuilding everything, run the furniture installer first and this detail installer last.

Specific object references were verified against captured triangles:

- Monster shop cages: page 6 CLUT 29327, UV rectangle x64..96/y96..128, used by both 2×2 enclosures. Original openings and alpha remain registered.
- Fortune Teller table cloth: page 150 CLUT 28992, red fabric x96..128/y0..64; the actual tabletop samples the lower part of this area. The crystal ball is a separate item and is unchanged.
- Jorda altar surface: page 21 CLUT 28739, x64..96/y224..256, warm ivory stone; surrounding trim keeps its authored layout.
- Temple 2 pillar bands/shafts: page 22 reference CLUTs 29130, 29133 and 29131; all eight native pillar palette slots 33..40 are explicitly covered, including palette-collapse cases which do not retain an identical colour-index signature.
- Interior planters: blue/white ceramic side from library page 21 CLUT 28865, native motif registered to its actual source path in `pillars-planter-refs.json`; matching restaurant variants retain their own palettes. Foliage is separate.
- Theatre stage: confirmed by `TheaterStageCentre=(26.5,1,14.5)` and actual horizontal faces at y=1. Waxed hardwood replaces seven stage UV islands (surface slots 3,8,15,16,17,18,33), including the large floor area x19..33/z9..19. Earlier high-Y candidates proved to be furniture details and were restored; they are not the stage. See `theater-stage-confirmed.json`. Existing geometry and heights stay intact.

All new raster artwork was made with the built-in imagegen tool. Exact prompts are in `ArtExperiments/InteriorDetailsHD/PROMPTS.json`; reference sheets, generated originals and native source paths are retained. Painted highlights suggest wax and material relief; they do not add a mirror/reflection system.

Editor validation snippets and reports live under `Validation/InteriorDetailsHD/`: import settings, all-room mode/geometry checks, full-room GPU previews, UV object closeups and isolated stage comparisons. They prohibit Play Mode and use art-style selection with persistence disabled.


## Completed validation (2026-12-01)

- 1,331 installed atlases across 42 rooms; 13,575 registered patches. Native SHA256 and alpha verified for every output.
- 1,511 material/style checks, 1,354 HD assignments, no missing overlays among 510 selected interior floor slots and 170 wall slots. Geometry and UV hashes unchanged.
- One deliberately dark arcade backing uses only three colours in its two native UV cells; it retains its original pixels. Common exterior paving pages and unused cells are outside this interior restoration.
- 2,662 Standalone/WebGL platform import checks: RGBA32, bilinear, clamp, no mipmaps, 1024px; shader has no errors.
- 84 full-room GPU renders, 28 object UV closeups (seven references × two styles × two angles), and 14 confirmed stage GPU comparisons.
- Unity compilation up to date, zero errors. Current Console zero errors and one existing warning. No Play Mode, PlayerPrefs or save writes.

Reports and previews: `Validation/InteriorDetailsHD/`; source/generation prompts and backup manifests: `ArtExperiments/InteriorDetailsHD/` and `ArtExperiments/InteriorSurfacesHD/`. This batch changes art assets and installation/validation tools; the existing runtime overlay loader is reused without a new C# gameplay class.
