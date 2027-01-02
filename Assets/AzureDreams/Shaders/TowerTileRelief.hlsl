#ifndef AZURE_DREAMS_TOWER_TILE_RELIEF_INCLUDED
#define AZURE_DREAMS_TOWER_TILE_RELIEF_INCLUDED

// Extra shading for the retail tower tiles (RetailTowerTile.shader, mesh data from
// TowerGameController.RetailFloorMesh.cs), scaled by the global _AzureTileRelief (graphics menu).
//  - Relief: a bump from the texture's own luminance (1-texel central differences), lit from the
//    upper left. Neighbour samples are clamped to the face's texel rectangle (TEXCOORD1), so the
//    neighbouring cells of the atlas never leak in.
//  - Edges: TEXCOORD2 = (face u, face v, edge mask). Mask bits 0..3 = convex edges (exposed block
//    corners, wall tops: a soft bevel highlight), bits 4..7 = concave edges (floor against a wall,
//    wall foot: a contact shadow). Edge order: v = 0, v = 1, u = 0, u = 1.

float _AzureTileRelief;
float4 _AzureStonePatina;
float _AzureReliefLight;       // 0 = off (Classic, phones), otherwise how much the relief turns towards the light pools
static float2 azTileSlope = 0; // left by AzureTileRelief: brighter = higher, per texel of the sheet

float AzureTileLuma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

float AzureTileBit(uint mask, uint bit) { return (float)((mask >> bit) & 1u); }

float3 AzureTileRelief(TEXTURE2D_PARAM(tex, samp), float4 texelSize, float2 uv, float4 rect, float4 local, float3 color, float3 world)
{
    float strength = _AzureTileRelief;
    if (strength <= 0.0) return color;
    float2 lo = min(rect.xy, rect.zw), hi = max(rect.xy, rect.zw);
    // Meshes without the extra channels (rect all zero) keep the plain look.
    if (hi.x - lo.x <= 0.0) return color;

    // Fade subpixel relief while keeping the broad bevel and contact shading.
    float2 dx = ddx(uv), dy = ddy(uv);
    float2 footprint = (abs(dx) + abs(dy)) * texelSize.zw;
    float detail = 1.0 - smoothstep(1.25, 4.0, max(footprint.x, footprint.y));
    [branch] if (detail > 0.0)
    {
        float center = AzureTileLuma(color);
        float2 tx = texelSize.xy;
        // Tile sheets have no mipmaps: the direct read gives the same texel as one with gradients, at a fraction of the cost.
        float4 a = SAMPLE_TEXTURE2D_LOD(tex, samp, clamp(uv + float2(tx.x, 0), lo, hi), 0);
        float4 b = SAMPLE_TEXTURE2D_LOD(tex, samp, clamp(uv - float2(tx.x, 0), lo, hi), 0);
        float4 c = SAMPLE_TEXTURE2D_LOD(tex, samp, clamp(uv + float2(0, tx.y), lo, hi), 0);
        float4 d = SAMPLE_TEXTURE2D_LOD(tex, samp, clamp(uv - float2(0, tx.y), lo, hi), 0);
        // Transparent (colour 0) neighbours count as flat: no dark outline around cut-outs.
        float la = a.a > 0.5 ? AzureTileLuma(a.rgb) : center;
        float lb = b.a > 0.5 ? AzureTileLuma(b.rgb) : center;
        float lc = c.a > 0.5 ? AzureTileLuma(c.rgb) : center;
        float ld = d.a > 0.5 ? AzureTileLuma(d.rgb) : center;
        float2 gradient = float2(la - lb, lc - ld);
        azTileSlope = gradient * detail;
        float bump = clamp(dot(gradient, float2(-0.6, 0.8)) * 1.3, -0.28, 0.28);
        color *= 1.0 + bump * strength * detail;
    }

    float mask = local.z;
    if (mask > 0.5)
    {
        float4 distance = float4(local.y, 1.0 - local.y, local.x, 1.0 - local.x);
        if (min(min(distance.x, distance.y), min(distance.z, distance.w)) < 0.28)
        {
            uint bits = (uint)(mask + 0.5);
            float convex = 0.0, concave = 0.0;
            [unroll] for (uint k = 0u; k < 4u; k++)
            {
                // Wide, squared falloff: reads as a rounded edge rather than a bright line.
                if (((bits >> k) & 1u) != 0u)
                {
                    float rim = 1.0 - smoothstep(0.0, 0.18, distance[k]);
                    convex = max(convex, rim * rim);
                }
                if (((bits >> (k + 4u)) & 1u) != 0u)
                {
                    concave = max(concave, 1.0 - smoothstep(0.0, 0.28, distance[k]));
                }
            }
            // Stable world-space patches. Catch dark seams in the stone instead of stamping a decal per tile.
            if (concave > 0.0)
            {
                float2 p = world.xz + world.y * float2(.61, .83);
                float patch = sin(dot(p,float2(3.2,1.7))) * sin(dot(p,float2(-1.9,4.1)));
                float seam = saturate(.6 - AzureTileLuma(color) + length(azTileSlope));
                float wear = smoothstep(-.18,.63,patch + seam * .36) * concave * strength;
                color *= 1.0 + wear * (_AzureStonePatina.rgb - 1.0) * _AzureStonePatina.a;
                concave *= .9 + .2 * patch;
            }
            color *= (1.0 + 0.2 * convex * strength) * (1.0 - 0.3 * concave * strength);
        }
    }
    return color;
}

#endif
