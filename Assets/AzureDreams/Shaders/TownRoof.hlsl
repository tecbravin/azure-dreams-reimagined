#ifndef AZURE_TOWN_ROOF_INCLUDED
#define AZURE_TOWN_ROOF_INCLUDED
// Redesigned: the nine houses with a red tile roof (page_8_clut_29955, _TownGroundDetail 13). The captured faces stretch
// and squeeze one 32px tile, so its rows had five heights. All nine are the same roof (Validation/Art71/roofgeo.py): the
// rows follow the way down the slope instead, each tile with its own tone, rounded lip and shadow.
static const float2 azRoofs[9] = { float2(16, 96.5), float2(16, 54.5), float2(30, 52.5), float2(42, 54.5), float2(72, 54.5),
                                   float2(100, 66.5), float2(98, 54.5), float2(112, 54.5), float2(112, 96.5) };

// Returns the colour; alpha 0 where the last row leaves a notch. tilt: uphill direction of the relief (world).
half4 TownRoof(half3 painted, float3 world, out float3 tilt)
{
    tilt = 0;
    float2 q = world.xz - azRoofs[0];
    [unroll] for (int k = 1; k < 9; k++)
    {
        float2 other = world.xz - azRoofs[k];
        q = dot(other, other) < dot(q, q) ? other : q;
    }
    float2 in2 = float2(3.25, 1.75) - abs(q);           // from the outer edge inwards
    if (min(in2.x, in2.y) < -.3) return half4(painted, 1); // not one of them
    bool end = in2.x < in2.y;                            // the two short sides
    float i = max(min(in2.x, in2.y), 0.0);
    // Way down from the ridge, unrolled: eave band, its ledge, three slopes, flat top.
    float s = world.y < 2.995 ? world.y - 3.25
            : i < .25 ? i - .25
            : i < .5 ? (i - .25) * 2.236
            : i < .75 ? .559 + (i - .5) * 1.414
            : i < 1.25 ? .9125 + (i - .75) * 1.118 : 1.4716 + (i - 1.25);
    float2 p = float2((end ? q.y : q.x) * 2.5 + .5, s * 4.0);
    float2 wide = max(fwidth(p), 1e-4);
    wide = min(wide, .5); // the seams between the faces
    float row = floor(p.y), v = p.y - row;
    // The lip of each tile hangs, rounded and a little uneven, over the row below.
    float u = p.x + .5 * frac(row * .5) * 2.0;
    float2 tile = float2(floor(u), row);
    float across = frac(u) - .5;
    float lip = .02 + 1.9 * across * across * across * across * 4.0 + .13 * TownGroundHash(tile + 31.7);
    float below = lip - v;                              // > 0: this is the tile of the row below
    if (world.y < 2.3 && row < -4.5 && below > 0.0) return half4(painted, 0); // y = 2: row -5 is the last
    float shadow = 0.0;
    if (below > 0.0)
    {
        shadow = 1.0 - smoothstep(0.0, .30, below);
        u = p.x + .5 * frac((row - 1.0) * .5) * 2.0;
        tile = float2(floor(u), row - 1.0);
        across = frac(u) - .5;
        v += 1.0;
    }
    float tone = TownGroundHash(tile + 7.3), warm = TownGroundHash(tile + 71.9);
    half3 color = lerp(half3(.55, .215, .085), half3(.80, .43, .185), tone);
    color = lerp(color, half3(.66, .25, .13), warm * .5);
    float grain = TownGroundNoise(world.xz * 23.0 + world.y * 17.0), worn = TownGroundNoise(world.xz * 1.7 + 9.0);
    color *= (.86 + .28 * grain) * lerp(.86, 1.08, worn);
    color = lerp(color, half3(.36, .37, .17), .30 * smoothstep(.62, .9, TownGroundNoise(world.xz * 2.9 + world.y * 2.0 + 40.0))); // moss
    // Joint between neighbours, shadow under the lip, light on it.
    float fade = 1.0 - smoothstep(.22, .55, max(wide.x, wide.y));
    float joint = smoothstep(.5 - .055 - wide.x, .5, abs(across));
    float edge = below > 0.0 ? 0.0 : 1.0 - smoothstep(.04, .16 + wide.y, v - lip);
    float detail = (1.0 - .55 * joint) * (1.0 - .62 * shadow) * (1.0 + .22 * edge);
    // Ridge and hips: a row of cap tiles.
    float ridge = i > 1.25 ? 1.75 - i : 9.0, hip = i > .25 && i < 1.25 ? abs(in2.x - in2.y) * .7 : 9.0;
    float cap = min(ridge, hip);
    if (cap < .11)
    {
        float along = (ridge < hip ? q.x : i * 1.9) * 3.0;
        float step1 = frac(along);
        color = lerp(half3(.58, .24, .10), half3(.76, .40, .17), TownGroundHash(floor(float2(along, 3.0)) + floor(world.xz * .25))) * (.9 + .2 * grain);
        detail = (1.0 - .5 * (1.0 - smoothstep(0.0, .18, step1))) * lerp(1.12, .62, smoothstep(.02, .11, cap));
    }
    color *= lerp(.84, detail, fade);
    float3 side = end ? float3(0, 0, 1) : float3(1, 0, 0);
    tilt = side * (-across * .75 * fade * step(.11, cap));
    return half4(color, 1);
}
#endif
