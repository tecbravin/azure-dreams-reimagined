#ifndef AZURE_FLOOR_MIRROR_INCLUDED
#define AZURE_FLOOR_MIRROR_INCLUDED
// The pictures of Koh and Kewne that flat shiny surfaces reflect (water: AzureWaterReflection.hlsl; floors: below).
// Set by TowerGameController.WaterReflection.cs.
#include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
float4 _AzureMirrorFoot[2];  // xyz foot of the picture, w 1 = in use
float4 _AzureMirrorAxis[2];  // xz of the picture's right, z = 1/width, w = 1/height (signed width: mirrored picture)
float4 _AzureMirrorCell[2];  // xy picture's left/bottom in its own axes, zw unused
float4 _AzureMirrorRect[2];  // xy uv origin, zw uv size
TEXTURE2D(_AzureMirrorTex0); TEXTURE2D(_AzureMirrorTex1);

half4 AzureMirrorActor(int i, float3 world, float3 ray, inout float nearest)
{
    float2 right = _AzureMirrorAxis[i].xy, facing = float2(-right.y, right.x);
    float3 toFoot = _AzureMirrorFoot[i].xyz - world;
    float along = dot(ray.xz, facing);
    float t = dot(toFoot.xz, facing) / (abs(along) < 1e-4 ? 1e-4 : along);
    float3 at = ray * t - toFoot;
    float2 cell = float2(dot(at.xz, right) * sign(_AzureMirrorAxis[i].z), at.y) - _AzureMirrorCell[i].xy;
    cell *= float2(abs(_AzureMirrorAxis[i].z), _AzureMirrorAxis[i].w);
    bool inside = _AzureMirrorFoot[i].w > 0.5 && t > 0.0 && t < nearest && all(cell > 0.0) && all(cell < 1.0);
    if (!inside) return 0;
    float2 uv = _AzureMirrorRect[i].xy + cell * _AzureMirrorRect[i].zw;
    half4 picture = i == 0 ? SAMPLE_TEXTURE2D_LOD(_AzureMirrorTex0, sampler_LinearClamp, uv, 0)
                           : SAMPLE_TEXTURE2D_LOD(_AzureMirrorTex1, sampler_LinearClamp, uv, 0);
    if (picture.a > 0.5) nearest = t;
    return picture;
}

// Polished floors and ice of the tower (Reimagined, not on phones): the two characters and the lights, never the scenery
// (its copy does not exist yet while the floor is drawn). 0 = this floor is rough stone or earth.
float _AzureFloorGloss;

float3 AzureFloorShine(float3 color, float3 world, float gloss)
{
    float3 view = normalize(world - _WorldSpaceCameraPos);
    if (view.y > -0.02) return color;
    // Worn stone: the image wavers a little and is duller in some places.
    float2 worn = AzureNoiseTap(world.xz * 1.9) - 0.5;
    // Crystal stays clear. Glaze scatters the light, especially in worn recesses.
    float polish = saturate((gloss - .55) / .45);
    float recess = 1 - smoothstep(.025, .24, dot(color, float3(.25,.6,.15)));
    float rough = saturate(.65 * (1 - polish) + .24 * recess + .18 * abs(worn.y));
    float2 tilt = worn * lerp(.008,.036,rough);
    float3 normal = normalize(float3(tilt.x, 1.0, tilt.y));
    float3 ray = reflect(view, normal);
    ray.y = max(ray.y, 0.05);
    float graze = 1.0 + view.y;
    gloss *= (1.0 + worn.x * .34) * (1 - .38 * recess);
    float mirror = (0.78 + 0.5 * graze * graze) * gloss;
    for (int n = 0; n < 2; n++)
    {
        float nearest = 4.0;
        half4 actor = AzureMirrorActor(n, world, ray, nearest);
        // The feet are clear, the head is lost in the stone.
        color = lerp(color, actor.rgb * 0.9 + color * 0.1, min(actor.a * mirror * saturate(1.0 - nearest * (.27 + .21 * rough)), 0.85));
    }
    int lights = min((int)_AzureLightCount, 8);
    float3 glow = 0;
    [loop] for (int l = 0; l < lights; l++)
    {
        float3 d = _AzureLightPos[l].xyz - world;
        float away = dot(d, d), t = max(dot(d, ray), 0.0);
        float miss = max(away - t * t, 0.0) / (1.0 + t * 0.35);
        glow += _AzureLightColor[l].rgb * (exp2(-miss * lerp(16.0,4.5,rough)) * (1.12 - .55 * rough) * saturate(1.0 - away * 0.03));
    }
    return color + glow * (0.42 * gloss) * (0.35 + color);
}
#endif
