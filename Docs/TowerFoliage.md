Redesigned replaces the five stacked foliage cards of resource 0x2B tile 115
with curved, folded broad leaves and slender stems. Their olive green palette,
vein detail and asymmetric silhouette complement the project's town vegetation.
All plants are combined into one floor-owned mesh and share one material.
There is no per-frame foliage script, texture lookup or allocation.

The replacement applies only to `tiles_t2` in Redesigned. Classic retains the
original atlas and geometry. The skipped faces are TPAGE 0x99 / CLUT 0x70C0;
the tile's base face, TPAGE 0x99 / CLUT 0x7140, retains its geometry and collider
but uses procedural dark soil, branching roots and recessed edge shading. Tile kinds, heights,
pathfinding flags and placements are unchanged. The generated mesh follows the
same cleanup as other retail floor surfaces. Missing shaders retain retail art.

First-floor layouts 3/6/7/8 contain 4/33/111/27 plants respectively. Each plant
uses 588 vertices and 648 triangles. The dedicated opaque, double-sided shader
supports URP and Built-in and adds leaf veins without alpha-card overdraw.
