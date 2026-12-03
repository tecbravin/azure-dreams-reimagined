#ifndef AZURE_TOWN_FLOWER_DETAIL_INCLUDED
#define AZURE_TOWN_FLOWER_DETAIL_INCLUDED
// Retail flower petals occupy 16x16 cells in a shared 256x256 VRAM page.
// Map their texel centers onto the redesigned corollas, leaving all other
// geometry sampling the original atlas. Rosette leaves have their own mapping below.
bool TownFlowerUv(float2 sourceUv, float variant, out float2 flowerUv)
{
    if (variant > 2.5)
    {
        float2 localWhite = (sourceUv * 256.0 - float2(144.5,32.5)) / 15.0;
        flowerUv = saturate(localWhite);
        return all(localWhite >= -.002) && all(localWhite <= 1.002);
    }
    float pink = step(1.5, variant);
    float2 origin = float2(128.5, lerp(48.5, 32.5, pink));
    float2 local = (sourceUv * 256.0 - origin) / 15.0;
    flowerUv = float2((saturate(local.x) + pink) * .5, saturate(local.y));
    return all(local >= -.002) && all(local <= 1.002);
}
bool TownRosetteUv(float2 sourceUv, out float2 plantUv)
{
    plantUv = (sourceUv * 256.0 - float2(160.5, 96.5)) / 31.0;
    return all(plantUv >= -.002) && all(plantUv <= 1.002);
}
#endif
