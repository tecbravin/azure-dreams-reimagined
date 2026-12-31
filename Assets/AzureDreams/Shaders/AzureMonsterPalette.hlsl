#ifndef AZURE_MONSTER_PALETTE_INCLUDED
#define AZURE_MONSTER_PALETTE_INCLUDED
// Classic indexed monster sheets store the palette index (0..63) in red and coverage in alpha.
// Instead of a recoloured RGBA copy per species and genus (MonsterPalettes.Recolor), the renderer
// (The sheets imported by the project keep only red: index 0 is always the empty texel.)
// samples the original sheet and looks the colour up in a 64x4 palette LUT (one row per genus:
// enemy, fire, water, wind). LUT alpha 0 keeps the raw texel, as the CPU path did.
// The caller declares the floats _MonsterIndexed and _MonsterPaletteRow (inside its material CBUFFER).
TEXTURE2D(_MonsterPaletteLut); SAMPLER(sampler_MonsterPaletteLut);

half4 AzMonsterPaletteTexel(half4 texel, float row)
{
    if (texel.a <= 0.0) return half4(0, 0, 0, 0);
    float index = floor(texel.r * 255.0 + 0.5);
    if (index < 0.5) return half4(0, 0, 0, 0);
    if (index >= 64.0) return texel;
    half4 colour = SAMPLE_TEXTURE2D_LOD(_MonsterPaletteLut, sampler_MonsterPaletteLut,
        float2((index + 0.5) * (1.0 / 64.0), (row + 0.5) * 0.25), 0);
    return colour.a > 0.5 ? half4(colour.rgb, texel.a) : texel;
}
#endif
