#ifndef AZURE_WATER_REFLECTION_INCLUDED
#define AZURE_WATER_REFLECTION_INCLUDED
// Mirror on flat water (Reimagined). Set by TowerGameController.WaterReflection.cs:
//   _AzureWaterReflect  0 off (Classic), 1 sky + actors + lights (phones), 2 also the scenery (needs the opaque copy)
//   _AzureWaterSky      rgb of what is reflected where nothing is hit, a = how strongly
// Koh and Kewne are transparent sprites, missing from the opaque copy: the reflected ray is tested against their
// upright picture here, so their image can never leave the water.
#include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
float _AzureWaterReflect;
float4 _AzureWaterSky;
#include "Assets/AzureDreams/Shaders/AzureFloorMirror.hlsl" // AzureMirrorActor

#define AZURE_MIRROR_STEPS 7
#define AZURE_MIRROR_REACH 6.0

// color/alpha: the water as drawn so far. ripple: the surface's own wave vector (-1..1).
void AzureWaterReflect(inout half3 color, inout float alpha, float3 world, float2 screen, float2 ripple)
{
    if (_AzureWaterReflect < 0.5) return;
    // Falls and slopes do not mirror anything.
    if (abs(ddx(world.y)) + abs(ddy(world.y)) > 0.0006) return;
    float3 view = normalize(world - _WorldSpaceCameraPos);
    if (view.y > -0.02) return;
    // The long waves bend the picture, a finer moving noise breaks its edges.
    float fine = AzureNoiseTap(world.xz * float2(2.2, 5.5) + _Time.y * float2(0.35, 0.6)).r - 0.5;
    float3 normal = normalize(float3(ripple.x * 0.04 + fine * 0.05, 1.0, ripple.y * 0.04 + fine * 0.05));
    float3 ray = reflect(view, normal);
    ray.y = max(ray.y, 0.05);
    // At the game's camera angles real water mirrors only a few percent: this is the look, not the physics.
    float graze = saturate(1.0 + dot(view, normal));
    float mirror = 0.26 + 0.6 * graze * graze;

    half3 seen = _AzureWaterSky.rgb;
    float amount = mirror * _AzureWaterSky.a;
    if (_AzureWaterSky.a > 0.5) // open sky: drifting clouds
    {
        float cloud = smoothstep(0.42, 0.78, AzureNoiseTap(world.xz * 0.16 + ray.xz * 0.8 + _Time.y * float2(0.03, 0.02)).r);
        seen = lerp(seen, 1.0, cloud * 0.7);
        amount *= 0.75 + 0.45 * cloud;
    }
    float nearest = AZURE_MIRROR_REACH * 2.0;
    [branch] if (_AzureWaterReflect > 1.5)
    {
        // Screen-space march: the ray leaves the surface away from the camera and climbs.
        float4 start = mul(UNITY_MATRIX_VP, float4(world, 1.0)), step = mul(UNITY_MATRIX_VP, float4(ray, 0.0));
        float2 toUv = float2(0.5, 0.5 * _ProjectionParams.x);
        // Whatever the platform's flip, the start of the ray is this very pixel.
        float2 origin = screen - start.xy / start.w * toUv;
        float before = 0.0, covered = 0.0, hitAny = 0.0;
        [loop] for (int i = 1; i <= AZURE_MIRROR_STEPS; i++)
        {
            float t = AZURE_MIRROR_REACH * pow((float)i / AZURE_MIRROR_STEPS, 1.5);
            float4 p = start + step * t;
            float2 uv = p.xy / p.w * toUv + origin;
            if (any(uv < 0.0) || any(uv > 1.0)) break;
            float scene = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams);
            float behind = p.w - scene;
            if (behind > 0.0 && behind < (t - before) + 0.35)
            {
                // Two halvings: 7 steps alone showed as bands.
                float a = before, b = t;
                for (int k = 0; k < 3; k++)
                {
                    float m = (a + b) * 0.5;
                    float4 q = start + step * m;
                    float2 quv = q.xy / q.w * toUv + origin;
                    float there = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, quv, 0).r, _ZBufferParams);
                    if (q.w > there) { b = m; uv = quv; } else a = m;
                }
                float2 edge = smoothstep(0.0, 0.08, uv) * smoothstep(0.0, 0.08, 1.0 - uv);
                float hit = edge.x * edge.y * (1.0 - smoothstep(0.4, 0.85, b / AZURE_MIRROR_REACH));
                half3 picture = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, uv, 0).rgb;
                seen = lerp(seen, picture, hit);
                amount = lerp(amount, mirror * 1.35, hit);
                nearest = b;
                hitAny = 1.0;
                break;
            }
            if (behind > 0.0) covered = max(covered, 1.0 - smoothstep(0.3, 0.9, t / AZURE_MIRROR_REACH));
            before = t;
        }
        // Passed behind something (under a bridge): its hidden side is up there, not the sky.
        if (hitAny < 0.5) { seen *= 1.0 - 0.8 * covered; amount *= 1.0 - 0.6 * covered; }
    }
    for (int n = 0; n < 2; n++)
    {
        half4 actor = AzureMirrorActor(n, world, ray, nearest);
        seen = lerp(seen, actor.rgb, actor.a);
        amount = lerp(amount, mirror * 1.6, actor.a);
    }
    amount = saturate(amount);
    color = lerp(color, seen, amount);
    alpha = lerp(alpha, 1.0, amount);

    // Braziers and spells: a soft glow on the surface and a streak where the ray passes near the light.
    int lights = min((int)_AzureLightCount, 8);
    // Spread a reflected flame along the viewing direction. Preserve the
    // perpendicular component so the streak rotates with the camera.
    float2 across = float2(-view.z,view.x) * rsqrt(max(.04,dot(view.xz,view.xz)));
    float3 glow = 0;
    [loop] for (int l = 0; l < lights; l++)
    {
        float3 d = _AzureLightPos[l].xyz - world;
        float away = dot(d, d);
        float falloff = saturate(1.0 - away * _AzureLightPos[l].w);
        float t = max(dot(d, ray), 0.0);
        float miss = max(away - t * t, 0.0) / (1.0 + t * 0.25);
        float lateral = dot(d.xz - t * ray.xz, across);
        float streak = exp2(-miss * 6.0 - lateral * lateral * 18.0);
        float sparkle = streak * (.65 + .25 * streak + .35 * fine);
        glow += _AzureLightColor[l].rgb * (.22 * falloff * falloff + sparkle * saturate(1.0 - away * .02));
    }
    color += glow;
    alpha = saturate(alpha + dot(glow, 0.4));
}
#endif
