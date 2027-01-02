// Redesigned town only: the painted signs, wells, mills and leafy trees (TowerGameController.TownDetails.cs) and the
// small plants of the lawn (TowerGameController.Meadow.cs). Vertex colour: rgb = tint, a = how far the wind moves it.
Shader "AzureDreams/TownDetail"
{
 Properties
 {
  _MainTex ("Atlas", 2D) = "white" {}
  _Cutoff ("Cutoff", Float) = .5
  _Bend ("Wind reach", Float) = .12
  _Part ("Grass gives way to Koh", Float) = 0
  _Gain ("Brightness", Float) = 1
 }
 SubShader
 {
  Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
  Cull Off
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   float4 _AzureMeadowActor; // xyz Koh's feet, w reach (0 = nobody)
   CBUFFER_START(UnityPerMaterial)
   float _Cutoff, _Bend, _Part, _Gain;
   CBUFFER_END
   struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
   struct Pixel { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 tint:TEXCOORD2; float2 uv:TEXCOORD3; };
   Pixel vert(Vertex v)
   {
    Pixel o;
    float3 world = TransformObjectToWorld(v.vertex.xyz);
    if (v.color.a > .001)
    {
     float t = _Time.y; // the same slow gusts as the trees (TownNaturalSurface.shader)
     float gust = .45 + .55 * (.5 + .5 * sin(t * .35 + world.x * .05 + world.z * .04));
     float2 wave = float2(sin(t * 1.7 + world.x * .9 + world.z * .5) + .35 * sin(t * 4.3 + world.x * 3.1), .6 * cos(t * 1.3 + world.z * .8 + world.x * .3));
     world.xz += wave * (_Bend * v.color.a * gust);
     if (_Part > .5 && _AzureMeadowActor.w > 0)
     {
      float2 away = world.xz - _AzureMeadowActor.xz;
      float reach = length(away), push = saturate(1 - reach / _AzureMeadowActor.w) * step(abs(world.y - _AzureMeadowActor.y), .8);
      world.xz += away / max(reach, .05) * push * .16 * v.color.a;
      world.y -= push * .09 * v.color.a;
     }
    }
    o.world = world;
    o.position = TransformWorldToHClip(world);
    o.normal = TransformObjectToWorldNormal(v.normal);
    o.tint = v.color.rgb * _Gain;
    o.uv = v.uv;
    return o;
   }
   half4 frag(Pixel i) : SV_Target
   {
    float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
    clip(c.a - _Cutoff);
    float3 normal = normalize(i.normal);
    float3 color = c.rgb * i.tint * (.76 + .3 * saturate(dot(normal, float3(-.4963, .7434, .4494))));
    [branch] if (_AzureDepthShade.x > .001) color *= AzureAmbientTint(AzureDepthOf(i.world), 1.0);
    [branch] if (_AzureSun.w > .001) color = AzureSunLight(color, i.world, normal);
    color = AzureDistantAir(color, i.world);
    if (_AzureCloudShadow > .001) color = AzureCloudOver(color, i.world);
    if (_AzureLightCount > .5) color *= 1 + AzureLightPools(i.world);
    return half4(color, 1);
   }
   ENDHLSL
  }
 }
}
