#ifndef AZURE_KOH_WALL_FADE_INCLUDED
#define AZURE_KOH_WALL_FADE_INCLUDED
// See-through for walls standing between the camera and Koh (TownCaptured, RetailTowerTile/Translucent,
// KohForegroundWall). Coverage transparency keeps the original depth/order of the combined city and
// tower meshes, rather than putting a whole building in the transparent queue.
//
// TowerGameController.WallFade.cs casts rays from the camera to Koh (feet, body, head) and sends the
// planes of the faces they hit (_KohWallPlanes, normals towards the camera). A fragment fades when:
//  - it lies on one of those planes, facing the same way: the whole row of that wall, left and right
//    of Koh, but never a side wall or a wall behind him (they are not on any ray);
//  - or it is the top of such a wall: an upward face just behind a hit vertical plane, towards Koh
//    (a top face hit directly only fades near the hit point along the line of sight);
//  - and it rises above Koh's feet (the floor never fades) within KOH_WALL_SPAN of the line of sight.
// Inside the band the opacity is uniform; only its far ends are soft.
float4 _KohWallFadeTarget; // feet xyz; w = 1 when at least one plane was hit
float4 _KohWallSightDir;   // xy normalized (feet.xz - eye.xz) precomputed per frame in WallFade.cs
float4 _KohWallPlanes[4];  // xyz normal (towards the camera), w = -dot(normal, point)
float4 _KohWallPoints[4];  // xyz: the hit point on that plane
int _KohWallPlaneCount;
// Render pixels per final (low-res) pixel, set by AzureDreams.URP UrpRenderScale (kept for reference).
float _AzureDitherPixelSize;

#define KOH_WALL_SPAN 6.0          // half length of the faded band along the wall
#define KOH_WALL_TOP_DEPTH 1.6     // how far behind a hit wall face its top can extend
#define KOH_WALL_OPACITY 0.25

float KohWallCoverage(float3 world)
{
    if (_KohWallFadeTarget.w < 0.5 || _KohWallPlaneCount <= 0) return 1;
    float3 feet = _KohWallFadeTarget.xyz;
    if (world.y < feet.y + 0.12) return 1; // floor level: never

    float3 eye = _WorldSpaceCameraPos;
    float2 sightDir = dot(_KohWallSightDir.xy, _KohWallSightDir.xy) > 0.5
        ? _KohWallSightDir.xy
        : (feet.xz - eye.xz) / max(length(feet.xz - eye.xz), 0.01);
    float2 relative = world.xz - eye.xz;
    float lateral = abs(relative.x * sightDir.y - relative.y * sightDir.x);
    if (lateral > KOH_WALL_SPAN) return 1;

    float3 normal = normalize(cross(ddx(world), ddy(world)));
    bool upward = abs(normal.y) > 0.7;
    float hit = 0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        if (i >= _KohWallPlaneCount) break;
        float4 plane = _KohWallPlanes[i];
        float distance = dot(plane.xyz, world) + plane.w; // > 0 on the camera side
        bool coplanar = abs(distance) < 0.06 && abs(dot(normal, plane.xyz)) > 0.9;
        // A top face hit directly: only the tops at that height near the hit point (along the line
        // of sight), not every top of the same height in the room.
        if (abs(plane.y) > 0.7)
            coplanar = coplanar && abs(dot(world.xz - _KohWallPoints[i].xz, sightDir)) < KOH_WALL_TOP_DEPTH;
        bool wallTop = upward && abs(plane.y) < 0.5 && distance < 0.06 && distance > -KOH_WALL_TOP_DEPTH;
        hit = max(hit, (coplanar || wallTop) ? 1.0 : 0.0);
    }
    float mask = hit * (1 - smoothstep(KOH_WALL_SPAN * 0.8, KOH_WALL_SPAN, lateral));
    return lerp(1, KOH_WALL_OPACITY, mask);
}

float KohBayer2(float2 p) { return 2 * p.x + 3 * p.y - 4 * p.x * p.y; }

void ClipKohWall(float3 world, float2 screenPixel)
{
    float coverage = KohWallCoverage(world);
    if (coverage >= 1) return;
    // 4x4 ordered dither on the RENDERED pixel grid. With supersampling every final pixel averages a
    // 4x4 (480p) or 8x8 (240p) block of these, so the pattern resolves into an even, uniform
    // translucency instead of a visible screen-door of leftover pixels.
    uint2 p = (uint2)floor(screenPixel) & 3u;
    float threshold = (4 * KohBayer2((float2)(p & 1u)) + KohBayer2((float2)(p >> 1u)) + 0.5) / 16;
    clip(coverage - threshold);
}
#endif
