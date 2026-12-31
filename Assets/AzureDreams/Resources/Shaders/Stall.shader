Shader "AzureDreams/Stall" {
 Properties {
  _MainTex ("Part 0", 2D) = "white" {}
  _Slot1 ("Part 1", 2D) = "white" {}
  _Slot2 ("Part 2", 2D) = "white" {}
  _Slot3 ("Part 3", 2D) = "white" {}
  _Slot4 ("Part 4", 2D) = "white" {}
  _Slot5 ("Part 5", 2D) = "white" {}
 }
 SubShader {
  Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
  Cull Off
  Pass {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local_fragment _ STALL_THREE
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   #include "Assets/AzureDreams/Shaders/KohWallFade.cginc"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_Slot1); SAMPLER(sampler_Slot1);
   TEXTURE2D(_Slot2); SAMPLER(sampler_Slot2);
   TEXTURE2D(_Slot3); SAMPLER(sampler_Slot3);
   TEXTURE2D(_Slot4); SAMPLER(sampler_Slot4);
   TEXTURE2D(_Slot5); SAMPLER(sampler_Slot5);
   CBUFFER_START(UnityPerMaterial)
   float4 _MainTex_TexelSize;
   float4 _Slot1_TexelSize;
   float4 _Slot2_TexelSize;
   float4 _Slot3_TexelSize;
   float4 _Slot4_TexelSize;
   float4 _Slot5_TexelSize;
   CBUFFER_END
   struct Vertex { float4 pos:POSITION; float3 uv:TEXCOORD0; };
   struct Pixel { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float3 world:TEXCOORD1; };
   Pixel vert(Vertex v) {
    Pixel o;
    o.pos=TransformObjectToHClip(v.pos.xyz);
    o.world=TransformObjectToWorld(v.pos.xyz);
    o.uv=v.uv;
    return o;
   }
   half4 frag(Pixel i):SV_Target {
    float2 uv=i.uv.xy;
    half4 c;
    if(i.uv.z < 0.5) {
     c=SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), uv, _MainTex_TexelSize, float4(0,0,0,0), c.rgb);
    }
    else if(i.uv.z < 1.5) {
     c=SAMPLE_TEXTURE2D(_Slot1, sampler_Slot1, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_Slot1, sampler_Slot1), uv, _Slot1_TexelSize, float4(0,0,0,0), c.rgb);
    }
    #if defined(STALL_THREE)
    else {
    #else
    else if(i.uv.z < 2.5) {
    #endif
     c=SAMPLE_TEXTURE2D(_Slot2, sampler_Slot2, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_Slot2, sampler_Slot2), uv, _Slot2_TexelSize, float4(0,0,0,0), c.rgb);
    }
    #ifndef STALL_THREE
    else if(i.uv.z < 3.5) {
     c=SAMPLE_TEXTURE2D(_Slot3, sampler_Slot3, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_Slot3, sampler_Slot3), uv, _Slot3_TexelSize, float4(0,0,0,0), c.rgb);
    }
    else if(i.uv.z < 4.5) {
     c=SAMPLE_TEXTURE2D(_Slot4, sampler_Slot4, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_Slot4, sampler_Slot4), uv, _Slot4_TexelSize, float4(0,0,0,0), c.rgb);
    }
    else  {
     c=SAMPLE_TEXTURE2D(_Slot5, sampler_Slot5, uv);
     c.rgb=AzureSharpColor(TEXTURE2D_ARGS(_Slot5, sampler_Slot5), uv, _Slot5_TexelSize, float4(0,0,0,0), c.rgb);
    }
    #endif
    clip(c.a-.01);
    ClipKohWall(i.world,i.pos.xy);
    c.rgb=AzureApplyLightPools(c.rgb,i.world);
    return c;
   }
   ENDHLSL
  }
 }
}
