#ifndef AZURE_HD_BODY_HUE_INCLUDED
#define AZURE_HD_BODY_HUE_INCLUDED
// Opt-in remapping of a painted green creature. Neutral/ivory parts retain
// their original color; vertex/status tint and damage flashes are applied later.
float3 AzureHdBodyHue(float3 color, float shift)
{
    if (abs(shift) < .0001) return color;
    float maximum = max(color.r, max(color.g, color.b));
    float minimum = min(color.r, min(color.g, color.b));
    float delta = maximum - minimum;
    float mask = smoothstep(.005, .06, color.g - max(color.r, color.b));
    float hue = frac(((color.b - color.r) / max(delta, .0001) + 2.0) / 6.0 + shift);
    float3 wheel = saturate(abs(frac(hue + float3(0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0) - 1.0);
    float3 mapped = lerp(1.0, wheel, delta / max(maximum, .0001)) * maximum;
    return lerp(color, mapped, mask);
}
#endif
