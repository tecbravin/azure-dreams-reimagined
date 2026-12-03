# Town ground detail

Reimagined adds world-space surface detail to the captured town terrain atlas
(`page_13_clut_*`). Grass has irregular blades, root shadows and broad color
variation; paving has individual limestone cobbles, shallow bevels and worn
joints; soil retains its original shapes with fine grit and small pebbles.

`TowerGameController.RetailTown.ApplyTownGroundDetail` enables the shader property
on terrain material slots with property blocks when the town is built. Constructed
lots enable the same property on their owned terrain materials. Classic leaves
the property at zero. Original textures and saved assets are unchanged.

`TownGroundDetail.cginc` is shared by the Built-in and URP passes in
`TownCaptured.shader`. It restricts detail to nearly horizontal surfaces between
-0.14 and 0.42 world units so buildings, walls, roofs and water retain their
existing appearance. Fine detail fades with the pixel footprint to reduce distant
shimmer. The effect creates no geometry and has no per-frame C# work.

Validation: C# compiled in the connected Editor; the active shader rendered
without shader errors. Close and wide views were inspected using an isolated
preview scene with the actual captured town prefab and its scene-assigned
materials. Performance and target-platform builds have not been benchmarked.
