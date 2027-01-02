Shader "AzureDreams/TownCaptured"
{
 Properties
 {
  _MainTex ("Texture", 2D) = "white" {}
  _PageCrop ("Box of the page kept in the texture: scale, offset", Vector) = (1,1,0,0)
  _KeySheetBackground ("Key sheet background", Float) = 0
  _FaceSide ("Drawn side of the captured faces (CapturedFaces.hlsl)", Float) = 0
  _TownGrass ("Meadow", 2D) = "gray" {}
  _TownSand ("Sand", 2D) = "gray" {}
  _TownGroundDetail ("Town ground detail", Range(0,20)) = 0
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
   TEXTURE2D(_TownSand); SAMPLER(sampler_TownSand);
   #define SAMPLE_SAND(uv,dx,dy) SAMPLE_TEXTURE2D_GRAD(_TownSand, sampler_TownSand, uv, dx, dy)
   #include "Assets/AzureDreams/Shaders/TownGroundDetail.cginc"
   #include "Assets/AzureDreams/Shaders/TownRoof.hlsl"
   #include "Assets/AzureDreams/Shaders/TownFlowerDetail.cginc"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
   #include "Assets/AzureDreams/Shaders/CapturedFaces.hlsl"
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
   float4 _PageCrop;
   float _FaceSide;
   CBUFFER_END
   // UVs are those of the whole captured page; an HD texture may only hold the part the town uses.
   #define PAGE(at) ((at) * _PageCrop.xy + _PageCrop.zw)
   // The ground tile of the original page (256 px, whatever the size of the installed one) read smoothly,
   // without leaving its 32px cell. Seen from far (over a texel per pixel) the plain sample is already smooth.
   half3 GroundTap(float2 texel, float4 cell, float lod)
   {
    return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, PAGE(clamp(texel, cell.xy, cell.zw) / 256.0), lod).rgb;
   }
   half3 SoftGround(float2 uv, float2 footprint, half3 plain)
   {
    float far = saturate(max(footprint.x, footprint.y) * 256.0 * 2.0 - 1.0);
    if (far >= 1.0) return plain;
    float lod = max(log2(_MainTex_TexelSize.z / (_PageCrop.x * 256.0)), 0.0);
    float2 t = uv * 256.0, corner = floor(t / 32.0) * 32.0;
    float4 cell = float4(corner + .5, corner + 31.5);
    float2 i = floor(t - .5) + .5, w = t - i;
    w = w * w * (3.0 - 2.0 * w);
    half3 smooth = lerp(lerp(GroundTap(i, cell, lod), GroundTap(i + float2(1, 0), cell, lod), w.x),
                        lerp(GroundTap(i + float2(0, 1), cell, lod), GroundTap(i + 1.0, cell, lod), w.x), w.y);
    return lerp(smooth, plain, far);
   }
   // Relief of the painted stones, planks and tiles (off in Classic and on phones): brighter = higher, turned to world
   // space so the slopes follow the town's sun. The reads stay in the 32px cell of the page.
   float _AzureReliefLight;
   float ReliefTap(float2 uv, float2 lo, float lod, float middle)
   {
    half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, PAGE(clamp(uv, lo, lo + 31.0 / 256.0)), lod);
    return c.a > .5 ? dot(c.rgb, half3(.299, .587, .114)) : middle;
   }
   float3 PageTilt(float2 uv, float3 world, half3 color)
   {
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 wx = ddx(world), wy = ddy(world);
    float turn = ux.x * uy.y - ux.y * uy.x;
    float texels = _MainTex_TexelSize.z / _PageCrop.x;
    float reach = max(1.5 / texels, .7 * max(length(ux), length(uy)));
    float fade = 1.0 - smoothstep(1.2 / 256.0, 3.0 / 256.0, reach);
    if (abs(turn) < 1e-14 || fade <= 0.0) return 0;
    float lod = max(log2(reach * texels) - .6, 0.0), middle = dot(color, half3(.299, .587, .114));
    float2 lo = (floor(uv * 8.0) * 32.0 + .5) / 256.0;
    float2 slope = float2(ReliefTap(uv + float2(reach, 0), lo, lod, middle) - ReliefTap(uv - float2(reach, 0), lo, lod, middle),
                          ReliefTap(uv + float2(0, reach), lo, lod, middle) - ReliefTap(uv - float2(0, reach), lo, lod, middle));
    float3 along = (wx * uy.y - wy * ux.y) * sign(turn), across = (wy * ux.x - wx * uy.x) * sign(turn);
    // Against the local brightness: dark roofs get as much relief as pale walls.
    return (along * (slope.x * rsqrt(max(dot(along, along), 1e-20))) + across * (slope.y * rsqrt(max(dot(across, across), 1e-20))))
           * (_AzureReliefLight * .22 * fade / (middle + .12));
   }
   struct AzVertex { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
   struct AzPixel { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float front:TEXCOORD2; };
   AzPixel vert(AzVertex input) { AzPixel output; output.position=TransformObjectToHClip(input.position.xyz); output.uv=input.uv; output.front=AzureStepFront(output.uv); output.world=TransformObjectToWorld(input.position.xyz);
    output.position=AzureYieldBack(output.position,output.world,TransformObjectToWorldNormal(input.normal),_FaceSide); return output; }
   half4 frag(AzPixel input):SV_Target
   {
    // Continue the 32px sand tile from Monsbaiya.obj, page_11_clut_28674.
    half4 color;
    float2 pageStep = fwidth(input.uv);
    float2 flowerUv;
    if (_TownPlantVariant > .5 && TownRosetteUv(input.uv, flowerUv))
    {
        color = SAMPLE_TEXTURE2D(_TownPlantTexture, sampler_TownPlantTexture, flowerUv);
        color.rgb *= lerp(1.0, .89, step(1.5, _TownPlantVariant));
    }
    else if (_TownFlowerVariant > .5 && TownFlowerUv(input.uv, _TownFlowerVariant, flowerUv))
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
    else if (input.uv.x < -.5f)
    {
     float2 tile = input.world.xz * (31.0 / 256.0);
     float2 sand = (float2(.5, 192.5) + frac(input.world.xz) * 31.0) / 256.0;
     color = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, PAGE(sand), ddx(tile) * _PageCrop.xy, ddy(tile) * _PageCrop.xy);
    }
    else
    {
     color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PAGE(input.uv));
     color.rgb = AzureSharpColor(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), PAGE(input.uv), _MainTex_TexelSize, float4(0,0,0,0), color.rgb);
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
    [branch] if (_TownGroundDetail > 15.0)
    {
     float2 texel = frac(input.uv) * 256.0, corner = floor(texel / 32.0) * 32.0;
     float texels = _MainTex_TexelSize.z / _PageCrop.x; // of the whole page
     float lod = max(log2(texels / 256.0) + 1.5, log2(max(pageStep.x, pageStep.y) * texels + .001));
     half3 soft = input.uv.x < -.5 ? half3(.376, .238, .093) : GroundTap(texel, float4(corner + 2.0, corner + 30.0), lod);
     float3 rise;
     color.rgb = TownSandGround(color.rgb, soft, input.world, rise);
     azSunTilt = rise;
    }
    else if (_TownGroundDetail > 12.5)
    {
     float3 rise;
     color = TownRoof(color.rgb, input.world, rise);
     clip(color.a - .5);
     azSunTilt = rise;
    }
    else if (_TownGroundDetail > 11.0)
     color.rgb = TownSlopeLawn(color.rgb, input.world, 1.0);
    else if (_TownGroundDetail > .001 && input.world.y <= .42 && input.world.y >= -.14)
    {
     half3 soft = color.rgb;
     [branch] if (_TownGroundDetail < 1.9 || _TownGroundDetail > 7.9) soft = SoftGround(input.uv, pageStep, color.rgb);
     color.rgb = DetailTownGround(color.rgb, soft, input.world, _TownGroundDetail);
    }
    else if (_TownGroundDetail > .001 && input.world.y <= 1.06 && input.world.y > -.14)
     color.rgb = TownSlopeLawn(color.rgb, input.world, _TownGroundDetail);
    else if (_AzureReliefLight > 0 && _AzureSun.w > .001 && input.uv.x > -.5 && _TownFlowerVariant < .5 && _TownPlantVariant < .5)
     azSunTilt = PageTilt(input.uv, input.world, color.rgb);
    color.rgb = AzureApplyLightPools(color.rgb * input.front, input.world);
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
   float4 _PageCrop;
   #define PAGE(at) ((at) * _PageCrop.xy + _PageCrop.zw)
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
     color = tex2Dgrad(_MainTex, PAGE(sand), ddx(tile) * _PageCrop.xy, ddy(tile) * _PageCrop.xy);
    }
    else
    {
     color = tex2D(_MainTex, PAGE(input.uv));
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
    color.rgb = DetailTownGround(color.rgb, color.rgb, input.world, _TownGroundDetail);
    return color;
   }
   ENDCG
  }
 }
}
