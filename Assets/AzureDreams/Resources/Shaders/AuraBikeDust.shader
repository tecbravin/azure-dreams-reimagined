Shader "AzureDreams/AuraBikeDust"
{
 // URP (HLSL). The Built-in SubShader below stays as the fallback.
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
 float DustDensity(float2 p, float r2)
 {
    // Inside the smallest possible core the puff is fully opaque.
    if (r2 < .07) return 1;
    float invR = rsqrt(r2);
    float2 n = p * invR;
    float y2 = n.y * n.y;
    // sin(5a) and cos(3a) on the unit circle.
    float radius = .79 + .08*n.y*(5 + y2*(16*y2 - 20)) + .045*n.x*(1 - 4*y2);
    return 1 - smoothstep(radius*.4, radius, r2*invR);
 }
   struct AzVertex { float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR; };
   struct AzPixel { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR; };
   AzPixel vert(AzVertex v){AzPixel o;o.vertex=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;o.color=v.color;return o;}
   half4 frag(AzPixel i):SV_Target
   {
    float2 p=i.uv*2-1;
    float r2=dot(p,p);
    if(r2>=.84) discard;
    float density=DustDensity(p,r2);
    half4 c=i.color;c.a*=density;
    clip(c.a-.002);return c;
   }
   ENDHLSL
  }
 }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
 float DustDensity(float2 p, float r2)
 {
    // Inside the smallest possible core the puff is fully opaque.
    if (r2 < .07) return 1;
    float invR = rsqrt(r2);
    float2 n = p * invR;
    float y2 = n.y * n.y;
    // sin(5a) and cos(3a) on the unit circle.
    float radius = .79 + .08*n.y*(5 + y2*(16*y2 - 20)) + .045*n.x*(1 - 4*y2);
    return 1 - smoothstep(radius*.4, radius, r2*invR);
 }
   struct V { float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR; };
   struct F { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR; };
   F vert(V v){F o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   fixed4 frag(F i):SV_Target
   {
    float2 p=i.uv*2-1;
    float r2=dot(p,p);
    if(r2>=.84) discard;
    float density=DustDensity(p,r2);
    fixed4 c=i.color;c.a*=density;
    clip(c.a-.002);return c;
   }
   ENDCG
  }
 }
}
