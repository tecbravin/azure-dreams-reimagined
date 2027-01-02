Shader "AzureDreams/TownNaturalSurface"
{
 Properties
 {
  _MainTex ("Painted foliage", 2D) = "white" {}
  _Tint ("Tint", Color) = (1,1,1,1)
  _SurfaceKind ("0 bark, 1 foliage, 2 sign wood, 3 old panel, 4 soil, 5 garden", Float) = 0
  [HideInInspector] _Cull ("Cull", Float) = 2
  _UseVertexColor ("Use mesh colors", Float) = 1
  [HideInInspector] _UsePaintedTexture ("Use full UV painted surface", Float) = 0
  [HideInInspector] _TreeProjection ("Tree foliage world projection", Float) = 0
  [HideInInspector] _PaintedVertexShade ("Painted vertex shade", Float) = 0
  [HideInInspector] _ProjectionScale ("Foliage repeats per unit", Float) = .45
  _AtlasCell ("Texture scale and offset", Vector) = (0.5,1,0,0)
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Cull [_Cull]
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Assets/AzureDreams/Shaders/TownNaturalSurface.cginc"
   #include "Assets/AzureDreams/Shaders/AzureSun.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _Tint, _AtlasCell;
   float _SurfaceKind, _UseVertexColor, _UsePaintedTexture, _TreeProjection, _PaintedVertexShade, _ProjectionScale;
   CBUFFER_END
   struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct Pixel {float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float4 color:COLOR;float2 uv:TEXCOORD2;};
   // Wind: foliage (kind 1) sways, more the higher above the ground it is; slow gusts travel across town.
   float3 Sway(float3 world)
   {
       if (abs(_SurfaceKind-1.0)>.5) return world;
       float t=_Time.y;
       float height=saturate((world.y-.4)/3.0);
       float gust=.6+.4*sin(t*.35+world.x*.05+world.z*.04);
       float2 wave=float2(sin(t*1.4+world.x*.6+world.z*.3),cos(t*1.1+world.z*.5+world.x*.2)*.6);
       world.xz+=wave*.07*height*gust;
       return world;
   }
   Pixel vert(Vertex v) {Pixel o;float3 swayed=Sway(TransformObjectToWorld(v.vertex.xyz));o.position=TransformWorldToHClip(swayed);o.world=swayed;o.normal=TransformObjectToWorldNormal(v.normal);o.color=lerp(float4(1,1,1,1),v.color,_UseVertexColor)*_Tint;o.uv=v.uv;return o;}
   // The surface is already shaded by its normal; the sun's map only adds what stands in its way.
   float3 Sunlit(float3 c,float3 world,float3 nrm)
   {
    [branch] if(_AzureSun.w>.001) c*=lerp(1.0,lerp(_AzureSunShade.rgb,float3(1.05,1.03,.98),AzureSunVisible(world,nrm*2.5)),_AzureSun.w);
    return c;
   }
   half4 frag(Pixel i):SV_Target
   {
    float3 nrm=normalize(i.normal);
    float3 painted;
    if(_TreeProjection>.5)
    {
     float3 an=abs(nrm); float3 w2=an*an; float3 w4=w2*w2; float3 w=w4*w4;
     w/=max(dot(w,float3(1,1,1)),.0001);
     float3 p=i.world*_ProjectionScale;
     painted=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.zy).rgb*w.x+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.xz).rgb*w.y+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.xy).rgb*w.z;
    }
    else
    {
     float2 uv=_UsePaintedTexture>.5?i.uv:(i.uv*.72+.14)*_AtlasCell.xy+_AtlasCell.zw;
     painted=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
    }
    float usePainted=saturate(_UsePaintedTexture);
    float ndl=saturate(dot(nrm,float3(-0.4963,0.7434,0.4494)));
    float light=lerp(.72+.38*ndl,.62+.48*ndl,saturate(_TreeProjection));
    float3 paintedCol=painted*light*lerp(float3(1,1,1),i.color.rgb,_PaintedVertexShade);
    if(usePainted>=.999) return half4(Sunlit(paintedCol,i.world,nrm),1);
    float3 natural=NaturalSurface(i.color.rgb,nrm,i.world,i.uv,_SurfaceKind,painted);
    return half4(Sunlit(lerp(natural,paintedCol,usePainted),i.world,nrm),1);
   }
   ENDHLSL
  }
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" }
  Cull [_Cull]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "Assets/AzureDreams/Shaders/TownNaturalSurface.cginc"
   sampler2D _MainTex;
   float4 _Tint, _AtlasCell;
   float _SurfaceKind, _UseVertexColor, _UsePaintedTexture, _TreeProjection, _PaintedVertexShade, _ProjectionScale;
   struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct Pixel {float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float4 color:COLOR;float2 uv:TEXCOORD2;};
   Pixel vert(Vertex v) {Pixel o;o.position=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);o.color=lerp(float4(1,1,1,1),v.color,_UseVertexColor)*_Tint;o.uv=v.uv;return o;}
   fixed4 frag(Pixel i):SV_Target
   {
    float3 nrm=normalize(i.normal);
    float3 painted;
    if(_TreeProjection>.5)
    {
     float3 an=abs(nrm); float3 w2=an*an; float3 w4=w2*w2; float3 w=w4*w4;
     w/=max(dot(w,float3(1,1,1)),.0001);float3 p=i.world*_ProjectionScale;
     painted=tex2D(_MainTex,p.zy).rgb*w.x+tex2D(_MainTex,p.xz).rgb*w.y+tex2D(_MainTex,p.xy).rgb*w.z;
    }
    else
    {
     float2 uv=_UsePaintedTexture>.5?i.uv:(i.uv*.72+.14)*_AtlasCell.xy+_AtlasCell.zw;
     painted=tex2D(_MainTex,uv).rgb;
    }
    float usePainted=saturate(_UsePaintedTexture);
    float n=saturate(dot(nrm,float3(-0.4963,0.7434,0.4494)));float light=lerp(.72+.38*n,.62+.48*n,saturate(_TreeProjection));
    float3 paintedCol=painted*light*lerp(float3(1,1,1),i.color.rgb,_PaintedVertexShade);
    if(usePainted>=.999) return fixed4(paintedCol,1);
    float3 natural=NaturalSurface(i.color.rgb,nrm,i.world,i.uv,_SurfaceKind,painted);
    return fixed4(lerp(natural,paintedCol,usePainted),1);
   }
   ENDCG
  }
 }
}
