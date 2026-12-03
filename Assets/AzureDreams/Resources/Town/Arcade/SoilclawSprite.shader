Shader "AzureDreams/SoilclawArcadeSprite"
{
 Properties { [PerRendererData] _MainTex("Sprite",2D)="white" {} _Color("Tint",Color)=(1,1,1,1) }
 SubShader
 {
  Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;
   CBUFFER_END
   struct A {float4 position:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
   struct V {float4 position:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
   V vert(A i){V o;o.position=TransformObjectToHClip(AzureFlipSprite(i.position.xyz));o.uv=i.uv;o.color=i.color*_Color*unity_SpriteColor;return o;}
   half4 frag(V i):SV_Target {return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.color;}
   ENDHLSL
  }
 }
}
