# Monster Hut aura HD

The Redesigned stored familiar/egg effect is a translucent world-space cylinder with upward moving chromatic bands, soft upper fade and fine light filaments. It follows the owner's supplied original-game screenshot and motion description; it is a reconstruction, not extracted native effect data. Dimensions, colors and timing are inferred.

`TowerGameController.Summoning.AddStoredFamiliarLight` keeps the existing Classic billboard in its own child and configures `StoredFamiliarAura`. The HD cylinder stays upright while the Classic child faces the camera. The existing inverse parent scale handles small egg views. `AssetMode.Changed` switches the renderer and Classic fallback without rebuilding geometry. Animation runs entirely in `StoredFamiliarAura.shader`, with no per-frame C# allocations. Its material is referenced through `Resources/Reimagined/Town/MonsterHut/Aura.mat` to retain the shader in builds.

Classic remains as before; locating and correcting the authentic native Hut effect is still pending. The blue bag effect is preserved separately in `ArtExperiments/FamiliarBagLightHD` and is not used here.

Validation: `Validation/HutAuraHD/Validate.cs` checks the real spawn route, mesh, three parent scales, twelve mode switches, shader errors and twelve GPU frames at deterministic times. All passed without Play Mode or save writes. Frames and `preview.gif` are in that directory. Original-game fidelity and timing cannot be certified without native effect data.

2026-11-30 adjustment: cylinder radius increased .55 to1world unit, matching the pale two-tile floor pad; total fragment alpha multiplied1.8 (80%stronger), including ribbons/filaments/base. Validation asserts2x2world bounds and reran3scales12swaps12renders successfully; compilation0errors0warnings.

2026-11-30 alignment adjustment: HD geometry is anchored independently at the floor height + .015 and no longer inherits the familiar's rotation. RGB is multiplied by1.3 and alpha by2.7 (50%above the previous1.8). Compilation passed with0errors/0warnings. Updated alignment/GPU fixture is pending: Editor still reported Play Mode after the owner's ready reply; older passing results predate this adjustment.
