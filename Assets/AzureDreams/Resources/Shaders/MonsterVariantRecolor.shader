Shader "AzureDreams/MonsterVariantRecolor"
{
 // HD monster colour variants from ONE sheet painted in the enemy colours (Documentation/MonsterHDColorVariants.md).
 // _VariantMask: R = weight of palette ramp A, G = ramp B (B unused, A = sprite alpha), same layout as _MainTex.
 // _VariantLut: 256x4, row 0 = ramp A, row 1 = ramp B. For an input luminance 0..1 the row stores the variant's
 // colour where the ENEMY ramp has that luminance (Tools/build_monster_hd_variants.py), so the original CLUT swap is
 // reproduced on smooth HD shading. Unmasked pixels (horns, eyes, claws...) keep their colour.
 // Project colour space is Gamma: texture values are used as stored, matching the Python preview exactly.
 Properties
 {
  [PerRendererData] _MainTex ("HD sprite sheet (enemy colours)",2D)="white" {}
  _VariantMask ("Variant mask (R ramp A, G ramp B)",2D)="black" {}
  _VariantLut ("Variant LUT 256x4",2D)="white" {}
  _VariantAmount ("Recolour amount",Range(0,1))=1
 }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="False" }
  Cull Off ZWrite Off
  Blend One OneMinusSrcAlpha
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _VariantAmount;
   CBUFFER_END
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_VariantMask); SAMPLER(sampler_VariantMask);
   TEXTURE2D(_VariantLut); SAMPLER(sampler_VariantLut);
   struct AzVertex { float4 vertex:POSITION; float4 color:COLOR; float2 texcoord:TEXCOORD0; };
   struct AzPixel { float4 vertex:SV_POSITION; half4 color:COLOR; float2 texcoord:TEXCOORD0; };
   AzPixel vert(AzVertex input)
   {
    AzPixel output;
    output.vertex=TransformObjectToHClip(input.vertex.xyz);
    output.texcoord=input.texcoord;
    output.color=input.color;
    return output;
   }
   half3 RampLookup(half luminance,float row)
   {
    // Row 0 is the TOP row of the PNG; Unity's v=0 is the bottom, so row r sits at v = 1 - (r + 0.5) / 4.
    return SAMPLE_TEXTURE2D_LOD(_VariantLut,sampler_VariantLut,float2(luminance*255.0/256.0+0.5/256.0,1.0-(row+0.5)/4.0),0).rgb;
   }
   half4 frag(AzPixel input):SV_Target
   {
    half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.texcoord);
    if(color.a<=.001h) return half4(0,0,0,0);
    if(_VariantAmount>.001)
    {
     half4 mask=SAMPLE_TEXTURE2D(_VariantMask,sampler_VariantMask,input.texcoord);
     if(max(mask.r,max(mask.g,mask.b))>.001h)
     {
      half luminance=saturate(dot(color.rgb,half3(0.2126,0.7152,0.0722)));
      if(mask.r>.001h) color.rgb=lerp(color.rgb,RampLookup(luminance,0),mask.r*_VariantAmount);
      if(mask.g>.001h) color.rgb=lerp(color.rgb,RampLookup(luminance,1),mask.g*_VariantAmount);
      if(mask.b>.001h) color.rgb=lerp(color.rgb,RampLookup(luminance,2),mask.b*_VariantAmount);
     }
    }
    color*=input.color;
    color.rgb*=color.a;
    return color;
   }
   ENDHLSL
  }
 }
}
