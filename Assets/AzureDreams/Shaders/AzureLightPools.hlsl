#ifndef AZURE_LIGHT_POOLS_INCLUDED
#define AZURE_LIGHT_POOLS_INCLUDED
#include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
#include "Assets/AzureDreams/Shaders/AzureSun.hlsl"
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

// The lamps of a room (Reimagined, TowerGameController.RoomLight.cs): a map of what they give, left half for the floor and
// right half for the height of the lamps, 0.5 = the light as captured. _AzureRoomLightArea.x = 0: no such room.
float4 _AzureRoomLightArea; // uv = world.xz * xy + zw
#if defined(TEXTURE2D_SHADOW)
TEXTURE2D(_AzureRoomLightMap);
float3 AzureRoomKey(float3 color, float3 world, out float2 direction)
{
    direction = 0;
    [branch] if (_AzureRoomLightArea.x > 0.0)
    {
        float2 uv = world.xz * _AzureRoomLightArea.xy + _AzureRoomLightArea.zw;
        uv.x = clamp(uv.x, 0.01, 0.99) * 0.5;
        float4 low = SAMPLE_TEXTURE2D_LOD(_AzureRoomLightMap, sampler_LinearClamp, uv, 0);
        float4 high = SAMPLE_TEXTURE2D_LOD(_AzureRoomLightMap, sampler_LinearClamp, uv + float2(0.5, 0.0), 0);
        direction = (float2(low.a, high.a) * 255.0 - 128.0) / 127.0;
        float3 lit = 2.0 * lerp(low.rgb, high.rgb, saturate((world.y - 0.3) / 2.2));
        color = color * lit + max(lit - 1.0, 0.0) * 0.045; // a little of the lamp's own colour, also on dark blue carpets
    }
    return color;
}
float3 AzureRoomLight(float3 color, float3 world)
{
    float2 unused;
    return AzureRoomKey(color, world, unused);
}
#else
float3 AzureRoomLight(float3 color, float3 world) { return color; }
#endif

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
// After AzureSunLight: a cloud hides the sun, so the shadows of the houses fade under it instead of getting darker too.
float3 AzureCloudOver(float3 color, float3 world)
{
    return color * (1.0 - AzureCloudShade(world) * 0.24 * lerp(0.2, 1.0, azSunLit) * _AzureCloudShadow);
}

// The same pools on a surface with relief: relief = the tilt of its little slopes (world space, 0 = flat). The side that
// faces a light gets more of it, the other side less.
float3 AzureLightPoolsOnRelief(float3 world, float3 relief)
{
    float3 light = 0;
    int count = min((int)_AzureLightCount, 8);
    [loop] for (int i = 0; i < count; i++)
    {
        float3 d = world - _AzureLightPos[i].xyz;
        float square = dot(d, d);
        float falloff = 1.0 - square * _AzureLightPos[i].w;
        if (falloff > 0.0)
            light += _AzureLightColor[i].rgb * (falloff * falloff * (1.4 - .4 * falloff)
                   * clamp(1.0 - dot(relief, d) * rsqrt(square + .05), .2, 2.4));
    }
    return light;
}

float3 AzureApplyLightPoolsOnRelief(float3 color, float3 world, float3 relief)
{
    color = AzureSunAndDepth(color, world);
    if (_AzureLightCount < 0.5) return color;
    float3 light = AzureLightPoolsOnRelief(world, relief);
    return color * (1.0 + light) + light * 0.03;
}

float3 AzureApplyLightPools(float3 color, float3 world)
{
    color = AzureRoomLight(AzureSunAndDepth(color, world), world);
    if (_AzureCloudShadow > 0.001) color = AzureCloudOver(color, world);
    if (_AzureLightCount < 0.5) return color;
    float3 light = AzureLightPools(world);
    // Multiply (lit texture) plus a little add so even dark stone picks up the glow.
    return color * (1.0 + light) + light * 0.03;
}
#endif
