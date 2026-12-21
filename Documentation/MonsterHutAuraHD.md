# Monster Hut aura HD

The Redesigned stored familiar/egg effect is a translucent world-space cylinder with upward moving chromatic bands, soft upper fade and fine light filaments. It follows the owner's supplied original-game screenshot and motion description; it is a reconstruction, not extracted native effect data. Dimensions, colors and timing are inferred.

`TowerGameController.Summoning.AddStoredFamiliarLight` keeps the existing Classic billboard in its own child and configures `StoredFamiliarAura`. The HD cylinder stays upright while the Classic child faces the camera. The existing inverse parent scale handles small egg views. `AssetMode.Changed` switches the renderer and Classic fallback without rebuilding geometry. Animation runs entirely in `StoredFamiliarAura.shader`, with no per-frame C# allocations. Its material is referenced through `Resources/Reimagined/Town/MonsterHut/Aura.mat` to retain the shader in builds.

The blue bag effect is preserved separately in `ArtExperiments/FamiliarBagLightHD` and is not used here.

### 2026-12-19 — Native trace

The named script hook `scr_func_koya_tamago_pal_ld` (script 103, town table
`0x800D3CC8`, entry `0x800C0AC8`) calls
`store_record_value_and_table_lookup` in `src/town/menu/window.c:789`.
That function copies the target record's value and item-kind lookup into script
globals 0x12 and 0x13. It does not upload a texture or draw an aura. The name
alone therefore cannot establish the effect's rendering path.

The town overlay has a separate native shaded-ring renderer at
`0x800ABBF8` (`town/map/draw_shaded_quad_ring.c`). It uses
`update_projected_effect_points` at `0x800A8CA8` and
`queue_adjacent_shaded_quads` at `0x800AB788`. The latter emits
semi-transparent Gouraud G4 polygons with neutral edge color 0x383838.
The projected-point function computes independent sinusoidal RGB channels
from three phase values. `process_linked_record_values` at `0x800ABDC8`
calls the ring renderer. These routines are promising candidates for a
reconstruction, but a Hut object-to-renderer link has not been established.

Scanning `TOWN/TOWN.BIN` for the script entry pointer finds file offset
`0x56704`. The three ring routine pointers were absent as literal 32-bit
words. Next, trace the Hut's actual object initializer and callback in the
town overlay or capture the GPU ordering table in the Hut, then identify the
source record, extent and phases before replacing the Classic material.
Graphify could not run because its uv trampoline failed. No gameplay or
save was accessed in this trace.

### Classic reconstruction

`StoredFamiliarAura.cs` now builds a separate 16-sided, three-level mesh for
Classic, with two strips of triangles matching the native G4 layout. The
shader evaluates vertex RGB independently using sinusoidal phases, interpolates
the colors across the strips and quantizes to five-bit channels. Classic uses
additive blending to approximate the native semitransparency. The neutral
base (0x383838), black top and 0–64 channel range come from the native
functions identified above. The 16 sides, phase offsets, speed, dimensions
and Hut-to-ring linkage are inferred. Redesigned retains its previous mesh
and material. A native Hut draw capture is still needed to certify fidelity.

Validation: `Validation/HutAuraHD/Validate.cs` checks the real spawn route, mesh, three parent scales, twelve mode switches, shader errors and twelve GPU frames at deterministic times. All passed without Play Mode or save writes. Frames and `preview.gif` are in that directory. Original-game fidelity and timing cannot be certified without native effect data.

2026-11-30 adjustment: cylinder radius increased .55 to1world unit, matching the pale two-tile floor pad; total fragment alpha multiplied1.8 (80%stronger), including ribbons/filaments/base. Validation asserts2x2world bounds and reran3scales12swaps12renders successfully; compilation0errors0warnings.

2026-11-30 alignment adjustment: HD geometry is anchored independently at the floor height + .015 and no longer inherits the familiar's rotation. RGB is multiplied by1.3 and alpha by2.7 (50%above the previous1.8). Compilation passed with0errors/0warnings. Updated alignment/GPU fixture is pending: Editor still reported Play Mode after the owner's ready reply; older passing results predate this adjustment.
