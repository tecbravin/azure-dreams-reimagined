# Redesigned town flowers

Reimagined replaces the yellow, pink and white flower corollas with painted, layered
petals in the same colors. The flowers retain their existing geometry, scale,
positions. The separate green rosette leaves now have a painted replacement
as well. Classic uses the original atlas.

The transparent two-cell texture is
`Resources/Reimagined/Town/Flowers/TownFlowers.png`: yellow on the left, pink
on the right. `TownFlowerDetail.cginc` remaps only the original petal UV cells
of `page_8_clut_29708` and `page_8_clut_29709`; other atlas regions stay intact.
Both URP and Built-in passes in `TownCaptured.shader` use the same mapping.

White flowers use `Resources/Reimagined/Town/Flowers/WhiteFlower.png`, a separate
transparent painted corolla with ivory petals and a pale yellow-green center.
Variant 3 remaps only the 16x16 petal cell of `page_8_clut_29710`, source UV
texel centres x=144.5..159.5, y=32.5..47.5. All 48 white petal faces, including
the 16 faces with a one-texel shorter UV range, stay within this cell. Existing
leaves, stems, positions and the yellow/pink atlas are preserved. Both town
property blocks and constructed-lot materials receive the white texture.

`ApplyTownFlowers` enables the replacement on material slots using property
blocks while the town loads. Constructed town lots configure their owned
materials through `ConfigureTownFlowerMaterial`. There is no per-frame C# work
and no change to collision or saved progress.

Validation: the generated atlas has an RGBA channel and a 2:1 aspect ratio.
All 84 yellow and 52 pink petal faces in the captured town mesh map within
the appropriate replacement cells. Diff whitespace checks passed. The Unity
Editor was initially unavailable. A subsequent connected-Editor check compiled
the shaders and rendered the flowers and redesigned rosettes in an isolated
town preview without shader errors.
