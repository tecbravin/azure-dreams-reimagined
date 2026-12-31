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
    if (groundLight < .001) return color;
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
#endif
