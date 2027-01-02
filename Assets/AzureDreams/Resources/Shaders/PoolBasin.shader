Shader "AzureDreams/PoolBasin"
{
 Properties { _MainTex ("Original pool tiles",2D)="white" {} _TileRect("Tile UV rectangle",Vector)=(.751953,.751953,.121094,.121094) _SurfaceHeight("Water height",Float)=.75 _Depth("Basin depth",Float)=1.2 [HideInInspector] _Mosaic("Glazed mosaic (Redesigned)",Float)=0 }
 // URP (HLSL). The Built-in SubShader below stays as the fallback.
 SubShader {
  Tags {"RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline"} Cull Off ZWrite On
  Pass { Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _MainTex_ST; float4 _TileRect; float _SurfaceHeight,_Depth,_Mosaic;
   CBUFFER_END
   float _AzureWaterRefraction; // 1 in Reimagined (set by AzurePostProcessFeature)
   struct AzVertex {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct AzPixel {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
   AzPixel vert(AzVertex v){AzPixel o;o.vertex=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;o.world=TransformObjectToWorld(v.vertex.xyz);return o;}
   // Animated cellular (Voronoi F1) layer: distance to the nearest drifting feature point.
   float2 CausticHash(float2 cell) { return AZURE_NOISE_TAP((cell+.5)/256.0).rg; }
   float CausticLayer(float2 p,float t)
   {
       float2 cell=floor(p),f=frac(p);float best2=64;
       [unroll] for(int y=-1;y<=1;y++) [unroll] for(int x=-1;x<=1;x++)
       {
           float2 o=float2(x,y);float2 h=CausticHash(cell+o);
           float2 feature=o+0.5+0.4*sin(t*(0.6+h*0.5)+6.2831*h);
           float2 d=feature-f;
           best2=min(best2,dot(d,d));
       }
       return sqrt(best2);
   }
   half4 frag(AzPixel i):SV_Target
   {
       float depth=saturate((_SurfaceHeight-i.world.y)/max(_Depth,.01));
       half3 tile=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,_TileRect.xy+frac(i.uv)*_TileRect.zw).rgb;
       [branch] if(_Mosaic>.5)
       {
           // Glazed tiles, four to a square, with a darker band every four squares.
           float2 p=i.uv*4,cell=floor(p),f=abs(frac(p)-.5);
           float wide=max(fwidth(p.x),fwidth(p.y));
           float2 seed=CausticHash(cell);
           float joint=smoothstep(.43-wide,.46+wide,max(f.x,f.y))*saturate(1.4-wide*1.6);
           float band=step(abs(frac(i.uv.x/4)-.5),.032)+step(abs(frac(i.uv.y/4)-.5),.032);
           float3 glaze=lerp(float3(.60,.86,.88),float3(.44,.74,.84),seed.x)*(.90+.20*seed.y);
           glaze=lerp(glaze,float3(.20,.45,.68)*(.9+.2*seed.y),saturate(band));
           tile=lerp(glaze,float3(.86,.93,.92),joint*.55);
       }
       half3 color=tile*lerp(float3(.65,.86,.9),float3(.23,.49,.61),depth);
       if(_AzureWaterRefraction>0.5)
       {
           // Reimagined: caustics - sunlight focused by the ripples, two crossing layers whose
           // shared bright seams wander over the floor and walls; fainter with depth.
           float t=_Time.y;
           float2 p=i.world.xz+float2(0,i.world.y*0.6);
           float a=CausticLayer(p*1.7+float2(t*0.11,t*0.07),t);
           float b=CausticLayer(p*2.3-float2(t*0.09,-t*0.12)+3.7,t*1.3);
           float s=saturate(1.0-min(a,b)*1.6);
           float s2=s*s;
           float seam=s2*s2*s2;
           color+=seam*half3(.75,.95,1.0)*0.32*(1.0-depth*0.6);
       }
       return half4(color,1);
   }
   ENDHLSL }
 }
 SubShader {
  Tags {"RenderType"="Opaque" "Queue"="Geometry"} Cull Off ZWrite On
  Pass { CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float4 _TileRect;float _SurfaceHeight,_Depth;
   struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct P {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float height:TEXCOORD1;};
   P vert(V v){P o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.height=mul(unity_ObjectToWorld,v.vertex).y;return o;}
   fixed4 frag(P i):SV_Target {float depth=saturate((_SurfaceHeight-i.height)/max(_Depth,.01));fixed3 tile=tex2D(_MainTex,_TileRect.xy+frac(i.uv)*_TileRect.zw).rgb;return fixed4(tile*lerp(float3(.65,.86,.9),float3(.23,.49,.61),depth),1);}
   ENDCG }
 }
}
