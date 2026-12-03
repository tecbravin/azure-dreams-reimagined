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

float AzureTileLuma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

float AzureTileBit(float mask, float bit) { return fmod(floor(mask / exp2(bit) + 0.001), 2.0); }

float3 AzureTileRelief(TEXTURE2D_PARAM(tex, samp), float4 texelSize, float2 uv, float4 rect, float4 local, float3 color)
{
    float strength = _AzureTileRelief;
    float2 lo = min(rect.xy, rect.zw), hi = max(rect.xy, rect.zw);
    // Meshes without the extra channels (rect all zero) keep the plain look.
    if (strength <= 0.0 || hi.x - lo.x <= 0.0) return color;

    float center = AzureTileLuma(color);
    float2 tx = texelSize.xy;
    float4 a = SAMPLE_TEXTURE2D(tex, samp, clamp(uv + float2(tx.x, 0), lo, hi));
    float4 b = SAMPLE_TEXTURE2D(tex, samp, clamp(uv - float2(tx.x, 0), lo, hi));
    float4 c = SAMPLE_TEXTURE2D(tex, samp, clamp(uv + float2(0, tx.y), lo, hi));
    float4 d = SAMPLE_TEXTURE2D(tex, samp, clamp(uv - float2(0, tx.y), lo, hi));
    // Transparent (colour 0) neighbours count as flat: no dark outline around cut-outs.
    float la = a.a > 0.5 ? AzureTileLuma(a.rgb) : center;
    float lb = b.a > 0.5 ? AzureTileLuma(b.rgb) : center;
    float lc = c.a > 0.5 ? AzureTileLuma(c.rgb) : center;
    float ld = d.a > 0.5 ? AzureTileLuma(d.rgb) : center;
    float2 gradient = float2(la - lb, lc - ld);
    float bump = clamp(dot(gradient, float2(-0.6, 0.8)) * 1.3, -0.28, 0.28);
    color *= 1.0 + bump * strength;

    float mask = local.z;
    if (mask > 0.5)
    {
        float4 distance = float4(local.y, 1.0 - local.y, local.x, 1.0 - local.x);
        float convex = 0.0, concave = 0.0;
        [unroll] for (int k = 0; k < 4; k++)
        {
            // Wide, squared falloff: reads as a rounded edge rather than a bright line.
            float rim = 1.0 - smoothstep(0.0, 0.18, distance[k]);
            convex = max(convex, AzureTileBit(mask, k) * rim * rim);
            concave = max(concave, AzureTileBit(mask, k + 4) * (1.0 - smoothstep(0.0, 0.28, distance[k])));
        }
        color *= (1.0 + 0.2 * convex * strength) * (1.0 - 0.3 * concave * strength);
    }
    return color;
}

#endif
