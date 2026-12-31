#ifndef AZURE_TOWN_FLOWER_DETAIL_INCLUDED
#define AZURE_TOWN_FLOWER_DETAIL_INCLUDED
// Retail flower petals occupy 16x16 cells in a shared 256x256 VRAM page.
// Map their texel centers onto the redesigned corollas, leaving all other
// geometry sampling the original atlas. Rosette leaves have their own mapping below.
bool TownFlowerUv(float2 sourceUv, float variant, out float2 flowerUv)
{
    if (variant > 2.5)
    {
        float2 localWhite = (sourceUv * 256.0 - float2(144.5,32.5)) * (1.0 / 15.0);
        flowerUv = saturate(localWhite);
        return all(localWhite >= -.002) && all(localWhite <= 1.002);
    }
    float pink = step(1.5, variant);
    float2 origin = float2(128.5, lerp(48.5, 32.5, pink));
    float2 local = (sourceUv * 256.0 - origin) * (1.0 / 15.0);
    flowerUv = float2((saturate(local.x) + pink) * .5, saturate(local.y));
    return all(local >= -.002) && all(local <= 1.002);
}
bool TownRosetteUv(float2 sourceUv, out float2 plantUv)
{
    plantUv = (sourceUv * 256.0 - float2(160.5, 96.5)) * (1.0 / 31.0);
    return all(plantUv >= -.002) && all(plantUv <= 1.002);
}
// A shallow cupped corolla with raised, folded petals. Local relief lighting
// complements the painted HD highlights; the native/other colour variants bypass it.
float TownWhitePetalHeight(float2 p)
{
    float r = length(p);
    float angle = atan2(p.y, p.x);
    float petals = .5 + .5 * cos(angle * 8.0 + r * 1.7);
    float rim = smoothstep(.18, .58, r) * (1.0 - smoothstep(.72, 1.03, r));
    return .15 * exp(-dot(p,p) * 6.0) + .13 * petals * rim;
}
float3 TownWhitePetalVolume(float3 color, float2 uv)
{
    float2 p = uv * 2.0 - 1.0;
    const float e = .018;
    const float invE = 1.0 / e;
    float h0 = TownWhitePetalHeight(p);
    float dx = (TownWhitePetalHeight(p + float2(e,0)) - h0) * invE;
    float dy = (TownWhitePetalHeight(p + float2(0,e)) - h0) * invE;
    float3 normal = normalize(float3(-dx, -dy, 1));
    static const float3 lightDir = float3(-0.4613527, 0.5323301, 0.7097734); // normalize((-0.65, 0.75, 1.0))
    float light = saturate(dot(normal, lightDir));
    float shade = .85 + .30 * light;
    return saturate(color * shade);
}
#endif
