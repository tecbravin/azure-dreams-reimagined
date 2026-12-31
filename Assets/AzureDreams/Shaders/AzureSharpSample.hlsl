#ifndef AZURE_SHARP_SAMPLE_INCLUDED
#define AZURE_SHARP_SAMPLE_INCLUDED
// "Sharp bilinear" for magnified pixel art (Reimagined, _AzureSharpPixels = 1): inside a texel the colour
// stays flat, and only the ~1 screen pixel at each texel seam is blended, so a close zoom no longer
// shows hard stair-steps but keeps the pixel art crisp. Bilinear is done by hand (4 taps at texel
// centres), so it works with the game's point-filtered textures; the sampler's wrap mode still applies.
// When the texture is not magnified it returns the plain sample.
float _AzureSharpPixels;
float AzureSharpWeight(float2 footprint)
{
    return 1.0 - smoothstep(.52, .88, max(footprint.x, footprint.y));
}

half4 AzureTapLod(TEXTURE2D_PARAM(tex, samp), float2 uv) { return SAMPLE_TEXTURE2D_LOD(tex, samp, uv, 0); }

half4 AzureSharpSampleRectKnown(TEXTURE2D_PARAM(tex, samp), float2 uv, float4 texelSize, bool premultiply, float4 rect, half4 plain, float2 t, float2 box, float blend)
{
    float2 lo = min(rect.xy, rect.zw), hi = max(rect.xy, rect.zw);
    bool clampTaps = hi.x - lo.x > 0.0;
    box = clamp(box, 1e-4, 1.0);
    float2 tx = t - 0.5 * box;
    float2 offset = smoothstep(1.0 - box, 1.0, frac(tx));
    float2 p = floor(tx) + offset;             // bilinear position in texel-centre space
    float2 i = floor(p), w = p - i;
    float2 inv = texelSize.xy;
    half4 filtered = 0;
    bool useFour = true;
#ifdef AZURE_SMOOTH_SHEET
    // Bilinear sheet without mipmaps: one read at p blends the same four texels. Only where it is exact:
    // away from the crop's rim, and with nothing transparent among them (that needs the premultiplied blend).
    float2 one = (p + 0.5) * inv;
    [branch] if (AZURE_SMOOTH_SHEET > 0.5 && (!clampTaps || (all(one - 0.5 * inv >= lo) && all(one + 0.5 * inv <= hi))))
    {
        half4 blended = AzureTapLod(TEXTURE2D_ARGS(tex, samp), one);
        if (blended.a > 0.998)
        {
            filtered = blended;
            useFour = false;
        }
    }
#endif
    [branch] if (useFour)
    {
        float2 u00 = (i + float2(0.5, 0.5)) * inv, u11 = (i + float2(1.5, 1.5)) * inv;
        if (clampTaps) { u00 = clamp(u00, lo, hi); u11 = clamp(u11, lo, hi); }
        half4 c00 = AzureTapLod(TEXTURE2D_ARGS(tex, samp), u00);
        half4 c10 = AzureTapLod(TEXTURE2D_ARGS(tex, samp), float2(u11.x, u00.y));
        half4 c01 = AzureTapLod(TEXTURE2D_ARGS(tex, samp), float2(u00.x, u11.y));
        half4 c11 = AzureTapLod(TEXTURE2D_ARGS(tex, samp), u11);
        if (premultiply) { c00.rgb *= c00.a; c10.rgb *= c10.a; c01.rgb *= c01.a; c11.rgb *= c11.a; }
        filtered = lerp(lerp(c00, c10, w.x), lerp(c01, c11, w.x), w.y);
    }
    if (premultiply) plain.rgb *= plain.a;
    return lerp(plain, filtered, blend);
}

// premultiply: blend premultiplied colours (sprites, so transparent texels do not leave dark fringes).
// rect (UV min/max, optional): keep the taps inside one atlas crop (tower tiles). All zero = no clamp.
half4 AzureSharpSampleRect(TEXTURE2D_PARAM(tex, samp), float2 uv, float4 texelSize, bool premultiply, float4 rect)
{
    half4 plain = SAMPLE_TEXTURE2D(tex, samp, uv);
    if (_AzureSharpPixels < 0.5 || texelSize.z < 1.0) { if (premultiply) plain.rgb *= plain.a; return plain; }
    float2 t = uv * texelSize.zw;
    float2 box = fwidth(t);
    float blend = AzureSharpWeight(box);
    if (blend <= 0.0) { if (premultiply) plain.rgb *= plain.a; return plain; } // not magnified
    return AzureSharpSampleRectKnown(TEXTURE2D_ARGS(tex, samp), uv, texelSize, premultiply, rect, plain, t, box, blend);
}
half4 AzureSharpSample(TEXTURE2D_PARAM(tex, samp), float2 uv, float4 texelSize, bool premultiply)
{
    return AzureSharpSampleRect(TEXTURE2D_ARGS(tex, samp), uv, texelSize, premultiply, float4(0, 0, 0, 0));
}

// Opaque/cut-out scenery: smooth colour (un-premultiplied), alpha left to the caller's plain sample.
half3 AzureSharpColor(TEXTURE2D_PARAM(tex, samp), float2 uv, float4 texelSize, float4 rect, half3 plain)
{
    if (_AzureSharpPixels < 0.5 || texelSize.z < 1.0) return plain;
    float2 t = uv * texelSize.zw;
    float2 box = fwidth(t);
    float blend = AzureSharpWeight(box);
    if (blend <= 0.0) return plain;
    half4 c = AzureSharpSampleRectKnown(TEXTURE2D_ARGS(tex, samp), uv, texelSize, true, rect, half4(plain, 1), t, box, blend);
    return c.a > 0.004 ? c.rgb / c.a : plain;
}
#endif
