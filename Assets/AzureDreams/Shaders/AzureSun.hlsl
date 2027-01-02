#ifndef AZURE_SUN_INCLUDED
#define AZURE_SUN_INCLUDED
// Two maps drawn once per place (TowerGameController.SunAndDepth.cs), Reimagined only; both strengths are 0 otherwise.
//  - Sun (open town): what the buildings, walls and trees hide from the sun. The projection is oblique, so its depth is
//    simply the height: level ground never shows stripes.
//  - Depth (everywhere): the height of the surroundings, blurred. What lies below its surroundings (corners, pits, the
//    foot of a wall, the floor round a table) gets less light.
float4 _AzureSun;        // xyz towards the sun, w strength
float4 _AzureSunShade;   // rgb colour of the shade, w > 0.5 = four taps
float4 _AzureDepthArea;  // uv = world.xz * xy + zw
float4 _AzureDepthShade; // x strength, y height difference of full shade
static float azSunLit = 1.0;  // left by AzureSunLight: what a cloud takes away here. Ground already in shade loses little.
static float3 azSunTilt = 0;  // set before the light by surfaces with relief: uphill direction of the small slopes (world)
#if defined(TEXTURE2D_SHADOW)
float4x4 _AzureSunMatrix;
float4 _AzureSunTexel;
TEXTURE2D_SHADOW(_AzureSunMap); SAMPLER_CMP(sampler_LinearClampCompare);
TEXTURE2D(_AzureDepthMap); SAMPLER(sampler_AzureDepthMap);

float AzureSunTap(float3 at) { return SAMPLE_TEXTURE2D_SHADOW(_AzureSunMap, sampler_LinearClampCompare, at); }

float AzureSunVisible(float3 world, float3 normal)
{
    float3 at = mul(_AzureSunMatrix, float4(world + normal * 0.1, 1.0)).xyz;
    if (any(at.xy < 0.0) || any(at.xy > 1.0)) return 1.0;
    if (_AzureSunShade.w < 0.5) return AzureSunTap(at);
    float2 t = _AzureSunTexel.xy;
    return 0.25 * (AzureSunTap(float3(at.xy + t * float2(-0.6, -1.4), at.z)) + AzureSunTap(float3(at.xy + t * float2(1.4, -0.6), at.z))
                 + AzureSunTap(float3(at.xy + t * float2(0.6, 1.4), at.z)) + AzureSunTap(float3(at.xy + t * float2(-1.4, 0.6), at.z)));
}

float3 AzureSunLight(float3 color, float3 world, float3 normal)
{
    float lit = smoothstep(0.02, 0.2, dot(normal, _AzureSun.xyz));
    // A wall that faces the sun but stands in a shadow (under its own eaves) still gets the light the ground sends back.
    float3 shade = lerp(_AzureSunShade.rgb, 1.0, lit * 0.6 * (1.0 - abs(normal.y)));
    if (lit > 0.0) lit *= AzureSunVisible(world, normal);
    azSunLit = lerp(1.0, lit, _AzureSun.w);
    // Small slopes turned to the sun gain light, the others lose it; in the shade only a hint of it is left.
    float slope = clamp(-dot(azSunTilt, _AzureSun.xyz), -0.34, 0.34) * lerp(0.35, 1.0, lit);
    return color * lerp(1.0, lerp(shade, float3(1.06, 1.04, 0.98), lit) * (1.0 + slope), _AzureSun.w);
}

// One point (a character's body): the same sun without a surface.
float3 AzureSunOnActor(float3 color, float3 world)
{
    if (_AzureSun.w < 0.001) return color;
    float3 at = mul(_AzureSunMatrix, float4(world, 1.0)).xyz;
    if (any(at.xy < 0.0) || any(at.xy > 1.0)) return color;
    return color * lerp(1.0, lerp(lerp(_AzureSunShade.rgb, 1.0, 0.35), 1.0, AzureSunTap(at)), _AzureSun.w);
}

// 1 = the sun reaches this point, 0 = shade or no sun at all.
float AzureSunReaches(float3 world)
{
    if (_AzureSun.w < 0.001) return 0.0;
    float3 at = mul(_AzureSunMatrix, float4(world, 1.0)).xyz;
    if (any(at.xy < 0.0) || any(at.xy > 1.0)) return 1.0;
    return AzureSunTap(at);
}

// Keep occluded corners cooler than the key light. Tint reflected light
// through the base colour, retaining black outlines and emissive contrast.
float3 AzureAmbientTint(float shade, float weight)
{
    float2 t = _AzureDepthShade.zw * weight;
    float cool = (1.0 - shade) * .32;
    return shade * (1.0 + float3(t.x - t.y*.5 - cool, t.y, -t.x - t.y*.5 + cool));
}

float _AzureContactWeight;
float AzureDepthOf(float3 world)
{
    float2 around = SAMPLE_TEXTURE2D_LOD(_AzureDepthMap, sampler_AzureDepthMap, world.xz * _AzureDepthArea.xy + _AzureDepthArea.zw, 0).rg;
    float under = saturate((around.r - world.y) / max(_AzureDepthShade.y, 0.01));
    float ambient = under * (1.6 - .6 * under);
    float contact = smoothstep(.025, .62, around.g - world.y);
    return 1.0 - _AzureDepthShade.x * (ambient + _AzureContactWeight * contact * (1 - ambient));
}

float4 _AzureAirFocus, _AzureAirTint;
float3 AzureDistantAir(float3 color, float3 world)
{
    if (_AzureAirTint.w <= 0) return color;
    // Horizontal view depth keeps a wall and its foot in the same layer.
    float2 view = -UNITY_MATRIX_V[2].xz;
    float depth = dot(world.xz - _AzureAirFocus.xy, view) * rsqrt(max(.12, dot(view,view)));
    float t = smoothstep(0,1,(depth - _AzureAirFocus.z) * _AzureAirFocus.w);
    return lerp(color, _AzureAirTint.rgb, t * _AzureAirTint.w);
}

// For the unlit scenery: the surface's own normal comes from the screen derivatives, turned to the viewer.
float3 AzureSunAndDepth(float3 color, float3 world)
{
    [branch] if (_AzureDepthShade.x > 0.001) color *= AzureAmbientTint(AzureDepthOf(world), 1.0);
    [branch] if (_AzureSun.w > 0.001)
    {
        float3 normal = cross(ddy(world), ddx(world));
        normal *= rsqrt(max(dot(normal, normal), 1e-20));
        if (dot(normal, _WorldSpaceCameraPos.xyz - world) < 0.0) normal = -normal;
        color = AzureSunLight(color, world, normal);
    }
    return AzureDistantAir(color,world);
}
#else // Built-in fallback
float AzureSunReaches(float3 world) { return 0.0; }
float3 AzureSunOnActor(float3 color, float3 world) { return color; }
float3 AzureSunAndDepth(float3 color, float3 world) { return color; }
#endif
#endif
