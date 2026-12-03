#ifndef AZURE_DREAMS_FRACTAL_BACKDROP_FLOW_INCLUDED
#define AZURE_DREAMS_FRACTAL_BACKDROP_FLOW_INCLUDED

// Reimagined tower backdrop: a Julia set computed live per pixel over the whole background (drawn
// by a full-screen triangle, see TowerGameController.RetailFloorMesh.cs). Glowing filaments over a
// deep, saturated sky in the per-floor palette. Tuned against Python renders of the same maths.
// flow    = (on, zoom-breathing phase 0..1, cos angle, sin angle)
// shape   = (time in seconds, power 2 or 3, c.x, c.y)   - 18 curated sets (quadratic and cubic)
// pattern = (base zoom, view centre x, view centre y, unused) - the centre is the most filament-rich
//           point found offline for that set (centred on 0,0 some sets showed only interior or sky)
// Colours: deep sky, middle tone, accent (an analogous hue, only near the filaments: a complementary
// mix turned grey), highlight and interior.
// Motion: rotation, zoom breathing and drift, a gentle morph of c, two colour band sets flowing in
// opposite directions, and a wandering orbit trap lighting the interior regions.
// Pure arithmetic, shared by the URP (HLSL) and Built-in (CG) SubShaders.

float3 AzureFractalLive(float2 pixel, float2 screenSize, float4 flow, float4 shape, float4 pattern,
    float3 deep, float3 middle, float3 accent, float3 highlight, float3 interior)
{
    float2 center = (pixel - screenSize * 0.5) / max(screenSize.x, screenSize.y);
    float2 rotated = float2(flow.z * center.x - flow.w * center.y,
                            flow.w * center.x + flow.z * center.y);
    float t = shape.x;
    bool cubic = shape.y > 2.5;
    float breathe = 0.5 + 0.5 * sin(flow.y * 6.2831853);
    // 0.55: magnified so the filaments fill the whole screen (at the base zoom the set sat in the
    // middle of a mostly empty, dark sky).
    float zoom = max(pattern.x, 0.5) * 0.55 * lerp(1.0, 0.8, breathe);
    float2 z = pattern.yz + rotated * zoom + 0.04 * float2(sin(t * 0.071), cos(t * 0.053));
    float2 c = shape.zw + 0.006 * float2(cos(t * 0.21), sin(t * 0.17));
    float2 trapPoint = 0.25 * float2(cos(t * 0.23), sin(t * 0.19));

    const int MaxIterations = 110;
    float iterations = 0;
    float m2 = 0;
    float trap = 1e4;
    [loop] for (int k = 0; k < MaxIterations; k++)
    {
        float2 square = float2(z.x * z.x - z.y * z.y, 2.0 * z.x * z.y);
        z = (cubic ? float2(square.x * z.x - square.y * z.y, square.x * z.y + square.y * z.x) : square) + c;
        m2 = dot(z, z);
        float2 d = z - trapPoint;
        trap = min(trap, dot(d, d));
        if (m2 > 1024.0) break;
        iterations += 1.0;
    }

    float3 color;
    if (iterations >= MaxIterations)
    {
        float glow = exp(-trap * 14.0);
        color = lerp(interior, lerp(accent, highlight, 0.4), glow * 0.85);
    }
    else
    {
        // Smooth escape count (clamped: a negative value gave NaN pixels that the bloom spread).
        float logPower = cubic ? 1.5849625 : 1.0; // log2(3), log2(2)
        float smoothCount = max(iterations + 1.0 - log2(max(log2(max(m2, 1.0001)), 1e-4)) / logPower, 0.0);
        float edge = pow(saturate(smoothCount / MaxIterations), 0.55);
        float logCount = log(1.0 + smoothCount);
        float band = 0.5 + 0.5 * cos(logCount * 5.0 - t * 0.35);
        float band2 = 0.5 + 0.5 * cos(logCount * 2.3 + t * 0.21);
        float3 tone = lerp(middle, accent, band2 * smoothstep(0.35, 0.9, edge));
        color = lerp(deep, tone, smoothstep(0.0, 1.0, edge) * (0.6 + 0.4 * band));
        color = lerp(color, highlight, smoothstep(0.6, 1.0, edge) * (0.45 + 0.55 * band));
    }
    // No edge darkening: the pattern stays visible all around the floor.
    return color;
}

#endif
