#ifndef AZURE_LIGHT_POOLS_INCLUDED
#define AZURE_LIGHT_POOLS_INCLUDED
#include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
// Light pools for the game's unlit scenery shaders, which never receive Unity lights.
// TowerGameController.LightPools.cs sends up to 8 point/spot lights near the camera (braziers,
// theatre spotlights, any scene light), flicker already applied to their colour.
// A pool brightens and warms the texture with a smooth quadratic falloff.
float4 _AzureLightPos[8];   // xyz centre of the pool, w inverse squared radius
float4 _AzureLightColor[8]; // rgb strength
float _AzureLightCount;

float3 AzureLightPools(float3 world)
{
    float3 light = 0;
    int count = min((int)_AzureLightCount, 8);
    [loop] for (int i = 0; i < count; i++) // only the lights that exist, usually none in the open town
    {
        float3 d = world - _AzureLightPos[i].xyz;
        float falloff = 1.0 - dot(d, d) * _AzureLightPos[i].w;
        if (falloff > 0.0)
            // Round off the hot centre and retain a zero slope at the outer edge.
            light += _AzureLightColor[i].rgb * (falloff * falloff * (1.4 - .4 * falloff));
    }
    return light;
}

// Cloud shadows (Reimagined, open town): soft dark patches drifting over the scenery.
// _AzureCloudShadow = strength 0..1, set by TowerGameController.LightPools.cs.
float _AzureCloudShadow;
float AzureCloudHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float AzureCloudNoise(float2 p) { return AzureNoiseTap(p).r; }
float AzureCloudShade(float3 world)
{
    float2 p = world.xz * 0.045 + _Time.y * float2(0.018, 0.011);
    float n = AzureCloudNoise(p) * 0.67 + AzureCloudNoise(p * 2.3 + 7.1) * 0.33;
    return smoothstep(0.49, 0.73, n);
}

float3 AzureApplyLightPools(float3 color, float3 world)
{
    if (_AzureCloudShadow > 0.001) color *= 1.0 - AzureCloudShade(world) * 0.24 * _AzureCloudShadow;
    if (_AzureLightCount < 0.5) return color;
    float3 light = AzureLightPools(world);
    // Multiply (lit texture) plus a little add so even dark stone picks up the glow.
    return color * (1.0 + light) + light * 0.03;
}
#endif
