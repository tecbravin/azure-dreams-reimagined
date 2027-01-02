#ifndef AZURE_WATER_INCLUDED
#define AZURE_WATER_INCLUDED
// Water surfaces (TownWater, the tower water strips in RetailTowerTranslucent). URP only.
// Flags set every frame by AzureDreams.URP.AzurePostProcessFeature, which also asks URP for the
// textures they need:
//   _AzureWaterDepth      1: camera depth available -> shore foam from the water depth
//   _AzureWaterRefraction 1: camera opaque texture available -> real refraction (Reimagined)
// Classic gets foam and a ripple distortion of its own texture; Reimagined refracts what lies under
// the surface through animated ripples, tints it with the original water texture by depth, and adds
// moving glints.
#include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
float _AzureWaterDepth;
float _AzureWaterRefraction;
#include "Assets/AzureDreams/Shaders/AzureWaterReflection.hlsl"

// Hash-based value noise: no visible grid or diagonal drift (sin*sin patterns repeat and slide).
float AzureWaterHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float AzureWaterNoise(float2 p) { return AzureNoiseTap(p).r; }

// Two crossed wave trains in world space: a smooth, never-repeating looking ripple vector (-1..1).
float2 AzureWaterRipple(float2 world, float time)
{
    return float2(sin(world.x * 3.1 + time * 1.3) + sin(world.y * 2.3 - time * 0.9 + world.x * 1.7),
                  cos(world.y * 2.9 + time * 1.1) + cos(world.x * 2.1 - time * 1.4 + world.y * 1.3)) * 0.5;
}

// surface: the water texture colour (alpha = its usual opacity). Returns the final colour and alpha.
// crystal = 1: the town fountain's clear, fast, splashing water (Reimagined, refraction only).
half4 AzureWaterStyled(half4 surface, float3 world, float4 positionCS, float crystal, float2 surfaceRipple);
half4 AzureWater(half4 surface, float3 world, float4 positionCS)
{
    float2 ripple = 0;
    if (_AzureWaterRefraction > 0.5 || _AzureWaterReflect > 0.5) ripple = AzureWaterRipple(world.xz, _Time.y);
    return AzureWaterStyled(surface, world, positionCS, 0, ripple);
}

half4 AzureWaterStyled(half4 surface, float3 position, float4 positionCS, float crystal, float2 surfaceRipple)
{
    float2 world = position.xz;
    float time = _Time.y;
    bool clear = crystal > 0.5 && _AzureWaterRefraction > 0.5;
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    float surfaceDepth = positionCS.w;
    float waterDepth = 4.0;
    if (_AzureWaterDepth > 0.5)
        waterDepth = max(LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - surfaceDepth, 0.0);
    float depthFactor = saturate(waterDepth / 1.2);

    half3 color = surface.rgb;
    float alpha = surface.a;
    if (_AzureWaterRefraction > 0.5)
    {
        float2 ripple = clear ? AzureWaterRipple(world, time * 1.3) : surfaceRipple;
        surfaceRipple = ripple;
        // Refraction: offset grows with depth (none at the shoreline, where it would tear the edge).
        float2 refractedUv;
        if (clear)
        {
            refractedUv = uv + ripple * 0.006 * saturate(waterDepth * 3.0);
        }
        else
        {
            refractedUv = uv + ripple * 0.012 * saturate(waterDepth * 2.0);
            // Never refract something standing in front of the water into it (faded, not switched:
            // a hard switch flickered along the edge as the ripple moved).
            [branch] if (_AzureWaterDepth > 0.5)
            {
                float front = LinearEyeDepth(SampleSceneDepth(refractedUv), _ZBufferParams) - surfaceDepth;
                refractedUv = lerp(uv, refractedUv, saturate(front * 4.0));
            }
        }
        half3 below = SampleSceneColor(refractedUv);
        half3 poolBase = 0;
        if (!clear || crystal < 0.9)
        {
            // Water colour: mostly one continuous tone; the original 32-texel tile only adds a light
            // variation (used at full weight it repeated visibly across rivers and the pool).
            half3 waterTone = lerp(half3(0.16, 0.36, 0.46), surface.rgb, 0.08);
            half3 tinted = below * lerp(half3(1, 1, 1), waterTone * 1.8, 0.5);
            color = lerp(tinted, waterTone, 0.1 + 0.35 * depthFactor);
            poolBase = color;
            if (!clear)
            {
                // Rare, faint glints at random spots that fade in and out in place (no repeating grid).
                float2 cell = floor(world * 1.5);
                float seed = AzureWaterHash(cell);
                if (seed >= 0.94)
                {
                    float twinkle = saturate(sin(time * (0.8 + seed) + seed * 40.0) * 4.0 - 3.0);
                    float spot = 1.0 - saturate(length(frac(world * 1.5) - 0.5) * 6.0);
                    color += twinkle * spot * 0.12;
                }
            }
        }
        if (clear)
        {
            // Crystal: almost only the refracted floor, faintly cooled; many quick glints and small
            // splash rings popping all over the basin (the fountain's spray falling back).
            // Basin: nearly invisible (the floor shows through); jet: white, foamy falling water
            // with streaks running down.
            color = below * half3(0.97, 1.0, 1.01) + half3(0.005, 0.012, 0.018);
            if (crystal > 1.5)
            {
                float streak = AzureWaterNoise(float2(world.x * 6.0 + world.y * 6.0, time * 3.5)) * 0.5 + 0.5;
                color = lerp(below, half3(0.93, 0.97, 1.0), 0.22 + 0.2 * streak);
            }
            float2 sCell = floor(world * 3.0);
            float sSeed = AzureWaterHash(sCell + 11.0);
            if (sSeed >= 0.8)
            {
                float sTw = saturate(sin(time * (3.0 + sSeed * 3.0) + sSeed * 60.0) * 3.0 - 2.0);
                float sSpot = 1.0 - saturate(length(frac(world * 3.0) - 0.5) * 7.0);
                color += sTw * sSpot * 0.45;
            }
            if (crystal <= 1.5)
            {
                float2 rCell = floor(world * 1.6);
                float rSeed = AzureWaterHash(rCell + 5.0);
                if (rSeed >= 0.75)
                {
                    float age = frac(time * (0.9 + rSeed * 0.6) + rSeed * 7.0);
                    float2 centre = (rCell + 0.25 + 0.5 * float2(AzureWaterHash(rCell + 1.3), AzureWaterHash(rCell + 2.7))) * (1.0 / 1.6);
                    float2 diff = world - centre;
                    float maxR = age * 0.28 + 0.035;
                    float dist2 = dot(diff, diff);
                    if (dist2 < maxR * maxR)
                    {
                        float dist = sqrt(dist2);
                        // Splash rings only on the basin (crystal 1), sparser and softer; the jet (2) streams.
                        float ring = saturate(1.0 - abs(dist - age * 0.28) * (1.0 / 0.035)) * (1.0 - age);
                        color += ring * 0.3;
                    }
                }
            }
            // crystal 0.6 = restored pool: the fountain's refraction, glints and splash rings over the pool's own blue.
            if (crystal < 0.9) color = lerp(color, poolBase, 0.34);
        }
        alpha = 1.0;
    }
    if (crystal < 1.5) AzureWaterReflect(color, alpha, position, uv, surfaceRipple); // the jet falls: no mirror
    if (_AzureWaterDepth > 0.5 && waterDepth < 0.25)
    {
        // Foam where the water is shallow (along the banks), broken up by moving noise.
        // Depth fades out over 0.25 (a hard, thin band shimmered with depth precision).
        float edge = 1.0 - smoothstep(0.0, 0.25, waterDepth);
        float noise = AzureWaterNoise(world * 3.0 + float2(time * 0.35, -time * 0.25));
        float foam = edge * smoothstep(0.35, 0.75, noise + edge * 0.3);
        if (crystal > 0.5 && crystal < 0.9) foam *= 0.3; // the pool: walls all round, no beach
        color = lerp(color, half3(0.92, 0.95, 0.97), foam * 0.75);
        alpha = max(alpha, foam * 0.85);
    }
    return half4(color, alpha);
}
#endif
