# Redesigned vegetation and town props

Reimagined uses painted rosette leaves, 33 rounded shrubs, 23 layered plants
and 24 trees with solid three-dimensional trunks, roots, branches and clustered
crowns. The original positions, nominal heights and green palette are retained.
The source town's collision remains authoritative. Classic retains its captured
geometry and materials.

`Tools/build_town_vegetation.py` extracts placements from the captured OBJ into
`Resources/Reimagined/Town/Vegetation/placements.json`. It groups the quarter-tile
canopy tiers by their narrow top tiles and associates trunks at their original
centers. Two trunk-only objects without this canopy are preserved. On town load,
`BuildNaturalTownVegetation` removes only the replaced foliage/trunk faces from
a runtime mesh copy and builds the new plant meshes. Building lots already
replaced by construction are skipped. Source meshes and prefabs are untouched.

The rosette, bush and layered plant images are transparent painted textures.
Rosettes use their original atlas UV rectangle; solid crowns use leaf patterns
without alpha cards. `TownNaturalTreeMesh` builds geometry only at load time.
Materials and meshes use the existing construction-resource cleanup list.

Eight farm windmills, at X 44.5/51.5/78.5/85.5 and Z 90.5/96.5, gain four timber
framed canvas sails. Their hubs face +Z. `TownWindmillRotor` rotates about that
axis at 22 degrees per second: viewed from the +Z front, the top blade moves
toward screen-right, clockwise. It uses time-based rotation and allocates
nothing in Update. The source mill buildings and quest flags are unchanged.

The guild sign has procedural timber grain, splits, worn edges, fine surface
grain and smooth weather stains on its panel. Original dimensions, collider and
interaction remain unchanged. `TownNaturalSurface` supports URP and Built-in;
materials are owned by the town scene, never written into shared source assets.

Validation: Unity compiled the final C# changes without errors or warnings.
Both surface shaders rendered without shader compilation errors. Isolated
preview scenes verified all 80 plant meshes and eight rotor assemblies, checked
the rotor component's angular update at the current frame delta, and confirmed
Classic spawns no replacements and retains its original mesh. Vegetation,
windmill and sign renders were visually reviewed. No active gameplay scene was
saved during validation.
