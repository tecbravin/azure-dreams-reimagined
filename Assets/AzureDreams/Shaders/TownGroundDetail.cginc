#ifndef AZURE_TOWN_GROUND_DETAIL_INCLUDED
#define AZURE_TOWN_GROUND_DETAIL_INCLUDED
#include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"

// World-space detail remains continuous across the captured mesh's small UV tiles.
float TownGroundHash(float2 p)
{
    float3 h = frac(float3(p.xyx) * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float TownGroundNoise(float2 p) { return AzureNoiseTap(p).g; }

float2 TownGroundHash2(float2 p)
{
    float3 h = frac(float3(p.xyx) * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.xx + h.yz) * h.zy);
}

float3 TownGroundStone(float2 p, float grain, float pixelWidth)
{
    if (pixelWidth > .18) return float3(.55, .565, .495);
    // Jittered cobbles: keep the road footprint, but give each stone its own shape, tone and bevel.
    float2 grid = p * 1.8;
    float2 baseCell = floor(grid), uv = frac(grid);
    float nearest = 10.0, second = 10.0;
    float2 nearestCell = baseCell;
    float2 centerOffset = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = baseCell + float2(x, y);
        float2 center = float2(x, y) + .5 + (TownGroundHash2(cell) - .5) * .65;
        float2 offset = uv - center;
        float distanceSquared = dot(offset, offset);
        if (distanceSquared < nearest)
        {
            second = nearest;
            nearest = distanceSquared;
            centerOffset = offset;
            nearestCell = cell;
        }
        else second = min(second, distanceSquared);
    }
    float identity = TownGroundHash(nearestCell + 19.3); // once, not for each of the nine candidates
    float edge = sqrt(second) - sqrt(nearest);
    float aa = max(.008, pixelWidth * 1.8);
    float face = smoothstep(.025 - aa, .055 + aa, edge);
    float bevel = 1.0 - smoothstep(.04, .13, edge);
    float relief = dot(centerOffset, float2(-.7, .9)) * bevel;
    float3 stone = float3(.61, .625, .55) * lerp(.86, 1.12, identity);
    stone *= 1.0 - bevel * .12;
    stone += relief * .30 + (grain - .5) * .045;
    float3 joint = float3(.27, .295, .21);
    return lerp(joint, stone, face);
}

// soft: the colour of the original 32px tile read smoothly (TownCaptured.shader). What is grass, soil or paving is
// decided from it, so their borders are curves instead of the tile's square texels.
// groundLight + 2: a surface that is nothing but paving (TowerGameController.RetailTown.cs, TownGroundLight). The joints
// and moss of the original stones must not show through the painted ones. + 4: nothing but lawn (no smooth read needed).
// + 8: paving with grass margins, no soil anywhere: every dark joint is paving.
float3 DetailTownGround(float3 color, float3 soft, float3 world, float groundLight)
{
    if (groundLight < .001 || groundLight > 15.0) return color; // above 15: TownSandGround
    bool road = groundLight > 7.9, lawn = !road && groundLight > 3.9, paved = !road && !lawn && groundLight > 1.9;
    groundLight -= road ? 8.0 : lawn ? 4.0 : paved ? 2.0 : 0.0;
    // The terrain atlas is also used on walls and props: only low, horizontal ground gets detail.
    if (world.y > .42 || world.y < -.14) return color;
    float3 face = cross(ddx(world), ddy(world));
    if (face.y * face.y < dot(face, face) * .8464) return color;
    float3 sharp = color;
    color = soft;

    float2 p = world.xz;
    float patch = TownGroundNoise(p * .43);
    float2 dx = ddx(p), dy = ddy(p);
    float green = saturate((color.g - max(color.r, color.b)) / max(color.g, .025) * 3.0);
    float3 detailed;
    if (paved)
    {
        float grain = TownGroundHash(floor(p * 36.0));
        float pixelWidth = max(length(dx), length(dy));
        // Worn and mossy areas drift across the stones instead of repeating with the tile.
        float moss = smoothstep(.56, .86, TownGroundNoise(p * 1.35 + 17.0) * .72 + patch * .34);
        detailed = TownGroundStone(p, grain, pixelWidth) * groundLight;
        detailed *= lerp(float3(1.0, 1.0, 1.0), float3(.80, .87, .62), moss * .42) * lerp(.95, 1.04, patch);
    }
    else if (green > .45)
    {
        // One continuous meadow across meshes. Mirrored wrapping joins the painted edges.
        float2 uv = p / 10.0 + (patch - .5) * float2(.042, -.035);
        float3 lawn = SAMPLE_MEADOW(uv, dx / 10.0, dy / 10.0).rgb;
        float shade = lerp(.88, 1.10, patch);
        detailed = lerp(color, lawn * shade * groundLight, .94 * smoothstep(.45, .92, green));
    }
    else
    {
        float grain = TownGroundHash(floor(p * 36.0));
        float pixelWidth = max(length(dx), length(dy));
        float fineFade = 1.0 - smoothstep(.035, .11, pixelWidth);
        float brown = saturate((color.r - color.b) / max(color.r, .025) * 2.0);
        float luma = dot(color, float3(.2126, .7152, .0722));
        // Soil keeps its original shoreline shapes. Neutral pavement gets smaller, individually beveled cobbles.
        float crevice = (1.0 - smoothstep(.09, .28, luma)) * (1.0 - brown);
        // Soil keeps its own drawing, except the green texels left over beside the smooth border.
        float leftover = saturate((sharp.g - max(sharp.r, sharp.b)) / max(sharp.g, .025) * 6.0);
        detailed = lerp(sharp, color, leftover) * lerp(.93, 1.06, patch);
        detailed *= 1.0 - .16 * crevice;
        detailed = lerp(detailed, detailed * float3(.82, 1.04, .79), crevice * patch * .4);
        detailed += (grain - .5) * lerp(.036, .055, brown) * fineFade;
        float pebble = smoothstep(.975, .995, grain) * brown * fineFade;
        detailed += pebble * float3(.038, .030, .018);
        float neutral = 1.0 - smoothstep(.12, .35, max(color.r, max(color.g, color.b)) - min(color.r, min(color.g, color.b)));
        // The greyish olive joints between the original stones are paving too (soil has hardly any blue).
        float joint = smoothstep(.55, .70, color.b / max(color.r, .025)) * (1.0 - smoothstep(.02, .10, (color.r - color.g) / max(color.r, .025)));
        float earth = road ? 0.0 : brown * (1.0 - joint);
        float pavement = neutral * (1.0 - green) * (1.0 - smoothstep(.3, .7, earth));
        if (pavement > .02)
            detailed = lerp(detailed, TownGroundStone(p, grain, pixelWidth) * groundLight, pavement);
    }
    return max(detailed, 0.0);
}

// Grass banks above the level ground (the sides of the fountain's terrace): the same meadow as the lawn at their foot.
float3 TownSlopeLawn(float3 color, float3 world, float groundLight)
{
    float3 face = cross(ddx(world), ddy(world));
    if (groundLight > 1.9 && groundLight < 7.9 || abs(face.y * face.y - dot(face, face) * .55) > dot(face, face) * .35) return color; // neither walls nor level tops
    float green = smoothstep(-.06, .05, (color.g - max(color.r, color.b)) / max(color.g, .025));
    float2 p = world.xz;
    float patch = TownGroundNoise(p * .43);
    float2 uv = p / 10.0 + (patch - .5) * float2(.042, -.035);
    float3 lawn = SAMPLE_MEADOW(uv, ddx(p) / 10.0, ddy(p) / 10.0).rgb * lerp(.88, 1.10, patch) * (groundLight - (groundLight > 7.9 ? 8.0 : 0.0));
    return lerp(color, lawn, green);
}

#ifdef SAMPLE_SAND
// Sand pages (_TownGroundDetail 17): one painting 8 squares wide instead of the same small tile in every square.
// painted: the tile of the page; soft: the same, blurred: it says where its grass, its sand and its shadow are.
// Level sand also has wind ripples in drifts, a few pebbles and sand blowing along the ground; rise = uphill direction of
// the small slopes (world), for the sun.
float3 TownSandGround(float3 painted, float3 soft, float3 world, out float3 rise)
{
    rise = 0;
    float3 face = cross(ddx(world), ddy(world));
    // The strip outside the walls also has the sides of the gorge: there the painting runs down the wall.
    float2 p = face.y * face.y < dot(face, face) * .25 ? float2(world.x + world.z, world.y) : world.xz;
    float2 dx = ddx(p), dy = ddy(p);
    float patch = TownGroundNoise(p * .43);
    float green = smoothstep(-.30, .12, (soft.g - soft.r) / max(soft.g, .02));
    float shade = min(1.0, dot(soft, float3(.2126, .7152, .0722)) * 4.6);
    float3 ground = SAMPLE_SAND(p / 8.0, dx / 8.0, dy / 8.0).rgb * lerp(.90, 1.08, patch) * lerp(shade, 1.0, green);
    float pixelWidth = max(length(dx), length(dy));
    [branch] if (face.y * face.y > dot(face, face) * .9 && pixelWidth < .25)
    {
        const float2 wind = float2(.94, .34);
        float2 q = float2(dot(p, wind), dot(p, float2(-wind.y, wind.x)));
        float open = 1.0 - green;
        float bend = TownGroundNoise(p * .55 + 11.0) * 2.6 + TownGroundNoise(p * 1.9 + 3.0) * .5;
        float drift = smoothstep(.34, .72, TownGroundNoise(p * .21 + 5.0) * .7 + patch * .3);
        float wave = frac(q.x * 2.3 + bend), fade = (1.0 - smoothstep(.05, .17, pixelWidth)) * open;
        // Long windward side, short lee side.
        float crest = wave < .7 ? wave / .7 : (1.0 - wave) / .3, slope = wave < .7 ? 1.0 : -2.0;
        slope *= smoothstep(0.0, .12, wave) * smoothstep(0.0, .1, abs(wave - .7)) * smoothstep(0.0, .12, 1.0 - wave);
        ground *= 1.0 + (crest - .5) * .20 * drift * fade;
        rise = float3(wind.x, 0, wind.y) * (slope * .16 * drift * fade);
        // Pebbles.
        float2 cell = floor(p * 1.7), at = frac(p * 1.7) - .5;
        float pick = TownGroundHash(cell + 53.0);
        if (pick < .26)
        {
            float2 off = at - (TownGroundHash2(cell + 9.0) - .5) * .6;
            float size = lerp(.045, .115, TownGroundHash(cell + 17.0));
            off.x *= .78;
            float aa = pixelWidth * 1.7, d = length(off), stone = 1.0 - smoothstep(size - aa, size + aa, d);
            float under = 1.0 - smoothstep(size * .7, size * 1.6, length(off - float2(.035, .035)));
            ground *= 1.0 - .38 * under * fade;
            float3 rock = lerp(float3(.50, .42, .31), float3(.66, .60, .49), pick * 3.8);
            ground = lerp(ground, rock * (1.0 - .32 * dot(off / size, float2(.5, .7))), stone * fade);
        }
        // Blowing sand: long thin streaks that come and go with the gusts.
        float time = fmod(_Time.y, 1800.0);
        float gust = smoothstep(.52, .86, TownGroundNoise(float2(q.x * .10 - time * .22, q.y * .16)));
        float streak = TownGroundNoise(float2(q.x * .55 - time * 1.9, q.y * 3.1 + TownGroundNoise(p * .4) * 2.0));
        ground = lerp(ground, float3(.74, .62, .42), smoothstep(.45, .95, streak) * gust * .42 * open);
    }
    float3 lawn = SAMPLE_MEADOW(p / 10.0 + (patch - .5) * float2(.042, -.035), dx / 10.0, dy / 10.0).rgb * lerp(.88, 1.10, patch);
    // The painted blades and stones stay along the border.
    return lerp(lerp(ground, lawn, green), painted, 3.0 * green * (1.0 - green));
}
#endif
#endif
