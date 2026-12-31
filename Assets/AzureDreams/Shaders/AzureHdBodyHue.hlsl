#ifndef AZURE_HD_BODY_HUE_INCLUDED
#define AZURE_HD_BODY_HUE_INCLUDED
// Opt-in remapping of a painted green creature. Neutral/ivory parts retain
// their original color; vertex/status tint and damage flashes are applied later.
float3 AzureHdBodyHue(float3 color, float shift)
{
    if (abs(shift) < .0001) return color;
    float mask = smoothstep(.005, .06, color.g - max(color.r, color.b));
    if (mask <= .001) return color;
    float maximum = max(color.r, max(color.g, color.b));
    float minimum = min(color.r, min(color.g, color.b));
    float delta = maximum - minimum;
    float hue = frac(((color.b - color.r) / max(delta, .0001) + 2.0) / 6.0 + shift);
    float3 wheel = saturate(abs(frac(hue + float3(0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0) - 1.0);
    float3 mapped = lerp(1.0, wheel, delta / max(maximum, .0001)) * maximum;
    return lerp(color, mapped, mask);
}
// Opt-in costume palette: select yellow/olive cloth, preserving skin, hair,
// white trim, alpha, shading and the actor's independent damage/status tint.
float3 AzureResidentCostume(float3 color, float4 costume, float2 uv, float4 frame)
{
    if (costume.x < .5) return color;
    if (costume.x > 2.5) // ghost: the whole figure on a deep blue -> sky blue -> pale ramp by luminance
    {
        float light = saturate(dot(color, float3(.35, .45, .2)) * 1.8);
        return light < .45 ? lerp(float3(.01, .05, .24), float3(.12, .46, .95), light / .45)
            : lerp(float3(.12, .46, .95), float3(.86, .98, 1), (light - .45) / .55);
    }
    float localY = (uv.y-frame.y)*frame.w;
    bool blackHair = costume.x > 1.5;
    if (blackHair ? (localY <= costume.y) : (localY >= .54)) return color;
    float maximum = max(color.r, max(color.g, color.b));
    float minimum = min(color.r, min(color.g, color.b));
    float delta = maximum - minimum;
    float saturation = delta / max(maximum, .0001);
    float hue = maximum == color.r ? (color.g-color.b)/max(delta,.0001) :
        maximum == color.g ? 2+(color.b-color.r)/max(delta,.0001) : 4+(color.r-color.g)/max(delta,.0001);
    hue = frac(hue/6.0);
    if (blackHair) // black hair: red/orange hair above costume.y; skin is less saturated
    {
        float redness = 1 - smoothstep(.075, .09, min(hue, 1 - hue));
        float hairMask = smoothstep(costume.y, costume.y + .02, localY) * redness * smoothstep(.5, .62, saturation);
        return lerp(color, maximum * .36 * float3(.88, .92, 1.06) + .01, hairMask);
    }
    float belowHead = 1-smoothstep(.48,.54,localY);
    float mask = belowHead * smoothstep(.085,.105,hue) * (1-smoothstep(.26,.31,hue)) * smoothstep(.1,.25,saturation);
    float target = frac(costume.y + (hue-.11)*.3);
    float3 wheel = saturate(abs(frac(target+float3(0,2.0/3.0,1.0/3.0))*6-3)-1);
    return lerp(color, lerp(1.0,wheel,saturation)*maximum, mask);
}
#endif
