Shader "AzureDreams/TownCaptured"
{
 Properties
 {
  _MainTex ("Texture", 2D) = "white" {}
  _KeySheetBackground ("Key sheet background", Float) = 0
  _TownGrass ("Meadow", 2D) = "gray" {}
  _TownGroundDetail ("Town ground detail", Range(0,1)) = 0
  _TownFlowerAtlas ("Redesigned flower petals", 2D) = "white" {}
  _TownFlowerVariant ("Flower variant (0 original, 1 yellow, 2 pink, 3 white)", Float) = 0
  _TownWhiteFlowerTexture ("Redesigned white petals", 2D) = "white" {}
  _TownPlantTexture ("Redesigned rosette leaves", 2D) = "white" {}
  _TownPlantVariant ("Rosette variant (0 original)", Float) = 0
 }
 // URP (HLSL). The Built-in SubShader below stays as the fallback.
 SubShader
 {
  Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
  Cull Off
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   #include "Assets/AzureDreams/Shaders/KohWallFade.cginc"
   TEXTURE2D(_TownGrass); SAMPLER(sampler_TownGrass);
   #define SAMPLE_MEADOW(uv,dx,dy) SAMPLE_TEXTURE2D_GRAD(_TownGrass, sampler_TownGrass, uv, dx, dy)
   #include "Assets/AzureDreams/Shaders/TownGroundDetail.cginc"
   #include "Assets/AzureDreams/Shaders/TownFlowerDetail.cginc"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_TownFlowerAtlas); SAMPLER(sampler_TownFlowerAtlas);
   TEXTURE2D(_TownWhiteFlowerTexture); SAMPLER(sampler_TownWhiteFlowerTexture);
   TEXTURE2D(_TownPlantTexture); SAMPLER(sampler_TownPlantTexture);
   CBUFFER_START(UnityPerMaterial)
   float4 _MainTex_TexelSize;
   float _KeySheetBackground;
   float _TownGroundDetail;
   float _TownFlowerVariant;
   float _TownPlantVariant;
   CBUFFER_END
   struct AzVertex { float4 position:POSITION; float2 uv:TEXCOORD0; };
   struct AzPixel { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
   AzPixel vert(AzVertex input) { AzPixel output; output.position=TransformObjectToHClip(input.position.xyz); output.uv=input.uv; output.world=TransformObjectToWorld(input.position.xyz); return output; }
   half4 frag(AzPixel input):SV_Target
   {
    // Continue the 32px sand tile from Monsbaiya.obj, page_11_clut_28674.
    half4 color;
    if (input.uv.x < -.5f)
    {
     float2 tile = input.world.xz * (31.0 / 256.0);
     float2 sand = (float2(.5, 192.5) + frac(input.world.xz) * 31.0) / 256.0;
     color = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, sand, ddx(tile), ddy(tile));
    }
    else
    {
     color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
     color.rgb = AzureSharpColor(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), input.uv, _MainTex_TexelSize, float4(0,0,0,0), color.rgb);
    }
    float2 flowerUv;
    if (_TownFlowerVariant > .5 && TownFlowerUv(input.uv, _TownFlowerVariant, flowerUv))
    {
      if (_TownFlowerVariant > 2.5)
      {
        color = SAMPLE_TEXTURE2D(_TownWhiteFlowerTexture, sampler_TownWhiteFlowerTexture, flowerUv);
        clip(color.a - .24);
        color.rgb = TownWhitePetalVolume(color.rgb, flowerUv);
      }
      else
        color = SAMPLE_TEXTURE2D(_TownFlowerAtlas, sampler_TownFlowerAtlas, flowerUv);
    }
    if (_TownPlantVariant > .5 && TownRosetteUv(input.uv, flowerUv))
    {
        color = SAMPLE_TEXTURE2D(_TownPlantTexture, sampler_TownPlantTexture, flowerUv);
        color.rgb *= lerp(1.0, .89, step(1.5, _TownPlantVariant));
    }
    // The white-flower CLUT also contains native leaves: reject black backing
    // without removing their dark green shading (maximum channel, not luminance).
    if (_TownFlowerVariant > 2.5) clip(max(color.r, max(color.g, color.b)) - .065);
    clip(color.a - 0.01);
    if (_KeySheetBackground > 0.5)
    {
     half3 key = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _MainTex_TexelSize.xy * 0.5).rgb;
     clip(dot(abs(color.rgb - key), float3(1, 1, 1)) - 0.001);
    }
    if (_KeySheetBackground < 0.5) ClipKohWall(input.world, input.position.xy);
    color.rgb = DetailTownGround(color.rgb, input.world, _TownGroundDetail);
    color.rgb = AzureApplyLightPools(color.rgb, input.world);
    return color;
   }
   ENDHLSL
  }
 }
 SubShader
 {
  Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Cull Off
  Pass
  {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "KohWallFade.cginc"
   sampler2D _TownGrass;
   #define SAMPLE_MEADOW(uv,dx,dy) tex2Dgrad(_TownGrass, uv, dx, dy)
   #include "TownGroundDetail.cginc"
   #include "TownFlowerDetail.cginc"
   sampler2D _MainTex;
   sampler2D _TownFlowerAtlas;
   sampler2D _TownWhiteFlowerTexture;
   sampler2D _TownPlantTexture;
   float4 _MainTex_TexelSize;
   float _KeySheetBackground;
   float _TownGroundDetail;
   float _TownFlowerVariant;
   float _TownPlantVariant;
   struct Vertex { float4 position:POSITION; float2 uv:TEXCOORD0; };
   struct Pixel { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
   Pixel vert(Vertex input) { Pixel output; output.position=UnityObjectToClipPos(input.position); output.uv=input.uv; output.world=mul(unity_ObjectToWorld,input.position).xyz; return output; }
   fixed4 frag(Pixel input):SV_Target
   {
    // Continue the 32px sand tile from Monsbaiya.obj, page_11_clut_28674.
    fixed4 color;
    if (input.uv.x < -.5f)
    {
     float2 tile = input.world.xz * (31.0 / 256.0);
     float2 sand = (float2(.5, 192.5) + frac(input.world.xz) * 31.0) / 256.0;
     color = tex2Dgrad(_MainTex, sand, ddx(tile), ddy(tile));
    }
    else
    {
     color = tex2D(_MainTex, input.uv);
    }
    float2 flowerUv;
    if (_TownFlowerVariant > .5 && TownFlowerUv(input.uv, _TownFlowerVariant, flowerUv))
    {
      if (_TownFlowerVariant > 2.5)
      {
        color = tex2D(_TownWhiteFlowerTexture, flowerUv);
        clip(color.a - .24);
        color.rgb = TownWhitePetalVolume(color.rgb, flowerUv);
      }
      else
        color = tex2D(_TownFlowerAtlas, flowerUv);
    }
    if (_TownPlantVariant > .5 && TownRosetteUv(input.uv, flowerUv))
    {
        color = tex2D(_TownPlantTexture, flowerUv);
        color.rgb *= lerp(1.0, .89, step(1.5, _TownPlantVariant));
    }
    // The white-flower CLUT also contains native leaves: reject black backing
    // without removing their dark green shading (maximum channel, not luminance).
    if (_TownFlowerVariant > 2.5) clip(max(color.r, max(color.g, color.b)) - .065);
    clip(color.a - 0.01);
    if (_KeySheetBackground > 0.5)
    {
     fixed3 key = tex2D(_MainTex, _MainTex_TexelSize.xy * 0.5).rgb;
     clip(dot(abs(color.rgb - key), float3(1, 1, 1)) - 0.001);
    }
    if (_KeySheetBackground < 0.5) ClipKohWall(input.world, input.position.xy);
    color.rgb = DetailTownGround(color.rgb, input.world, _TownGroundDetail);
    return color;
   }
   ENDCG
  }
 }
}
