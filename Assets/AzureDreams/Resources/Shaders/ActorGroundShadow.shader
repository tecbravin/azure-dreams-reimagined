Shader "AzureDreams/ActorGroundShadow"
{
 // Ground shadow of an actor (ActorGroundShadow.cs): a sprite lying flat on the floor that only
 // darkens what is under it. Used for the round blob (Classic, like the retail tower shadow quad)
 // and for the sprite silhouette + contact blob (Reimagined).
 // No stencil: a soft shape would mask the next one (the silhouette was cut by the contact disc).
 // Overlaps multiply, which reads as a darker contact shadow at the feet.
 Properties
 {
  [PerRendererData] _MainTex ("Sprite",2D)="white" {}
  _Strength ("Strength",Range(0,1))=0.5
  [PerRendererData] _ColorKey ("Original Koh color key",Float)=0
  [PerRendererData] _RedCoverage ("Single-channel sheet: red above 0 is the body",Float)=0
  [PerRendererData] _Baseline ("World step of one sprite unit along the feet (w = used)",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite Off ZTest LEqual
  Blend Zero OneMinusSrcAlpha
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Strength;
   float _ColorKey;
   float _RedCoverage;
   float4 _Baseline;
   CBUFFER_END
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   struct AzVertex { float4 vertex:POSITION; float4 color:COLOR; float2 texcoord:TEXCOORD0; };
   struct AzPixel { float4 vertex:SV_POSITION; half4 color:COLOR; float2 texcoord:TEXCOORD0; nointerpolation half3 key:TEXCOORD1; half reach:TEXCOORD2; };
   AzPixel vert(AzVertex input)
   {
    AzPixel output;
    float3 position=AzureFlipSprite(input.vertex.xyz);
    // Silhouette: the row of feet stays under the drawn feet, only the height falls along the light.
    output.vertex=_Baseline.w>.5
     ? TransformWorldToHClip(TransformObjectToWorld(float3(0,position.yz))+_Baseline.xyz*position.x)
     : TransformObjectToHClip(position);
    // Distance along the floor projection, independent of sprite pivot and atlas.
    output.reach=_Baseline.w>.5 ? max(0.0,position.y)*length(TransformObjectToWorldDir(float3(0,1,0),false)) : 0;
    output.texcoord=input.texcoord;
    output.color=input.color*unity_SpriteColor;
    // The key is one fixed texel: read it once per corner, not in every pixel.
    output.key=0;
    if(_ColorKey>.5) output.key=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,float2(.0005,.0005),0).rgb;
    return output;
   }
   half4 frag(AzPixel input):SV_Target
   {
    half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.texcoord);
    half alpha=_RedCoverage>.5 ? step(.002,color.r) : color.a;
    if(_ColorKey>.5)
    {
     // Same rule as ActorSpriteDepth: the original Koh sheets key out their corner colour.
     alpha*=step(.002,distance(color.rgb,input.key));
    }
    half fade=smoothstep(0,.95h,input.reach);
    alpha*=input.color.a*_Strength*(_Baseline.w>.5 ? lerp(1.08h,.42h,fade) : 1);
    clip(alpha-.004); // skip fully transparent texels
    return half4(0,0,0,alpha);
   }
   ENDHLSL
  }
 }
 // Built-in fallback.
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off ZWrite Off ZTest LEqual Lighting Off
  Blend Zero OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float _Strength;
   float _ColorKey;
   float _RedCoverage;
   struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 texcoord:TEXCOORD0; };
   struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 texcoord:TEXCOORD0; };
   v2f vert(appdata v)
   {
    v2f o;
    o.vertex=UnityObjectToClipPos(v.vertex);
    o.texcoord=v.texcoord;
    o.color=v.color;
    return o;
   }
   fixed4 frag(v2f i):SV_Target
   {
    fixed4 color=tex2D(_MainTex,i.texcoord);
    fixed alpha=_RedCoverage>.5 ? step(.002,color.r) : color.a;
    if(_ColorKey>.5) alpha*=step(.002,distance(color.rgb,tex2D(_MainTex,float2(.0005,.0005)).rgb));
    alpha*=i.color.a*_Strength;
    clip(alpha-.004);
    return fixed4(0,0,0,alpha);
   }
   ENDCG
  }
 }
 Fallback Off
}
