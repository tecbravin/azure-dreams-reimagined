#ifndef AZURE_UBOAT_PROPELLER_INCLUDED
#define AZURE_UBOAT_PROPELLER_INCLUDED

half3 DrawUBoatPropeller(half3 hull, float2 uv, float4 anchor, float time)
{
    // Undo the projected width before revolving the blades around the tail shaft.
    float2 projected = (uv - anchor.xy) / anchor.zw;
    float dist2 = dot(projected, projected);
    if (dist2 > 1.1664) return hull;
    float distanceFromHub = sqrt(dist2);

    float sn, cs;
    sincos(time * 12.566371, sn, cs);
    float2 rotated = float2(dot(projected, float2(cs, sn)), dot(projected, float2(-sn, cs)));
    float2 axes = abs(rotated);
    float along = max(axes.x, axes.y);
    float across = min(axes.x, axes.y);
    float bladeWidth = lerp(0.105, 0.22, along);
    float bladeEdge = min(bladeWidth - across, min(along - 0.13, 0.98 - along));
    float softness = clamp(fwidth(bladeEdge), 0.017, 0.15);
    float blade = smoothstep(-softness, softness, bladeEdge);
    float rim = smoothstep(-softness, softness, bladeEdge + 0.038);
    float bevel = max(0.0, 1.0 - across / bladeWidth);
    half3 metal = lerp(half3(0.31, 0.37, 0.46), half3(0.66, 0.72, 0.81), bevel);
    hull *= 1.0 - rim * 0.24;
    hull = lerp(hull, half3(0.09, 0.13, 0.19), rim * 0.92);
    hull = lerp(hull, metal, blade);

    // The lighting and rim of the shaft stay fixed while the blades turn.
    if (distanceFromHub < 0.29)
    {
        float hub = 1.0 - smoothstep(0.235, 0.29, distanceFromHub);
        float highlight = 1.0 - saturate(length(projected - float2(-0.07, 0.09)) * (1.0 / 0.29));
        half3 cap = lerp(half3(0.19, 0.25, 0.34), half3(0.89, 0.93, 0.98), highlight);
        cap = lerp(cap, half3(0.08, 0.11, 0.16), smoothstep(0.20, 0.27, distanceFromHub));
        hull = lerp(hull, cap, hub);
    }
    return hull;
}

#endif
