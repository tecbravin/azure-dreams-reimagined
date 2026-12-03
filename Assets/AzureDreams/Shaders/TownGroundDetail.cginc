#ifndef AZURE_TOWN_GROUND_DETAIL_INCLUDED
#define AZURE_TOWN_GROUND_DETAIL_INCLUDED

// World-space detail remains continuous across the captured mesh's small UV tiles.
float TownGroundHash(float2 p)
{
    float3 h = frac(float3(p.xyx) * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float TownGroundNoise(float2 p)
{
    float2 cell = floor(p), blend = frac(p);
    blend = blend * blend * (3.0 - 2.0 * blend);
    return lerp(lerp(TownGroundHash(cell), TownGroundHash(cell + float2(1, 0)), blend.x),
        lerp(TownGroundHash(cell + float2(0, 1)), TownGroundHash(cell + 1), blend.x), blend.y);
}

float3 TownGroundStone(float2 p, float grain, float pixelWidth)
{
    // Jittered cobbles: keep the road footprint, but give each stone its own shape, tone and bevel.
    float2 grid = p * 1.8;
    float2 baseCell = floor(grid), uv = frac(grid);
    float nearest = 10.0, second = 10.0, identity = 0.0;
    float2 centerOffset = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = baseCell + float2(x, y);
        float2 center = float2(x, y) + .5 +
            (float2(TownGroundHash(cell), TownGroundHash(cell + 41.7)) - .5) * .65;
        float2 offset = uv - center;
        float distanceSquared = dot(offset, offset);
        if (distanceSquared < nearest)
        {
            second = nearest;
            nearest = distanceSquared;
            centerOffset = offset;
            identity = TownGroundHash(cell + 19.3);
        }
        else second = min(second, distanceSquared);
    }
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

float3 DetailTownGround(float3 color, float3 world, float strength)
{
    if (strength < .001) return color;
    // The terrain atlas is also used on walls and props: only low, horizontal ground gets detail.
    float3 face = cross(ddx(world), ddy(world));
    if (abs(face.y) < length(face) * .92 || world.y > .42 || world.y < -.14) return color;

    float2 p = world.xz;
    float patch = TownGroundNoise(p * .43);
    float grain = TownGroundHash(floor(p * 36.0));
    float pixelWidth = max(length(ddx(p)), length(ddy(p)));
    float fineFade = 1.0 - smoothstep(.035, .11, pixelWidth);
    float green = saturate((color.g - max(color.r, color.b)) / max(color.g, .025) * 3.0);
    float3 detailed;
    if (green > .45)
    {
        // Muted, uneven turf with small pointed blades and darker roots, rather than flat green noise.
        detailed = color * float3(.91, .92, 1.10) * lerp(.82, 1.12, patch);
        float2 cell = floor(p * 7.0);
        float seed = TownGroundHash(cell);
        float2 leaf = frac(p * 7.0) -
            float2(.12 + seed * .7, .08 + TownGroundHash(cell + 57.4) * .65);
        leaf.x += leaf.y * (seed - .5) * .65;
        float height = lerp(.25, .65, TownGroundHash(cell + 12.9));
        float width = max(.008, .055 * (1.0 - leaf.y / height));
        float edge = max(.012, pixelWidth * 7.0);
        float blade = (1.0 - smoothstep(width, width + edge, abs(leaf.x))) *
            smoothstep(0.0, .07, leaf.y) * (1.0 - smoothstep(height * .7, height, leaf.y)) * step(.3, seed);
        detailed += blade * fineFade * lerp(float3(.025, .045, .008), float3(.065, .085, .022), seed);
        detailed *= 1.0 - fineFade * .15 * (1.0 - smoothstep(.025, .10, length(leaf * float2(1, 2))));
        detailed += (grain - .5) * .026 * fineFade;
    }
    else
    {
        float brown = saturate((color.r - color.b) / max(color.r, .025) * 2.0);
        float luma = dot(color, float3(.2126, .7152, .0722));
        // Soil keeps its original shoreline shapes. Neutral pavement gets smaller, individually beveled cobbles.
        float crevice = (1.0 - smoothstep(.09, .28, luma)) * (1.0 - brown);
        detailed = color * lerp(.93, 1.06, patch);
        detailed *= 1.0 - .16 * crevice;
        detailed = lerp(detailed, detailed * float3(.82, 1.04, .79), crevice * patch * .4);
        detailed += (grain - .5) * lerp(.036, .055, brown) * fineFade;
        float pebble = smoothstep(.975, .995, grain) * brown * fineFade;
        detailed += pebble * float3(.038, .030, .018);
        float neutral = 1.0 - smoothstep(.12, .35, max(color.r, max(color.g, color.b)) - min(color.r, min(color.g, color.b)));
        float pavement = neutral * (1.0 - green) * (1.0 - smoothstep(.3, .7, brown));
        if (pavement > .02)
            detailed = lerp(detailed, TownGroundStone(p, grain, pixelWidth), pavement * .8);
    }
    return lerp(color, max(detailed, 0.0), strength);
}
#endif
