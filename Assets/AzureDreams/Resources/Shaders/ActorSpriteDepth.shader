Shader "AzureDreams/ActorSpriteDepth"
{
 Properties
 {
  [PerRendererData] _MainTex ("Sprite",2D)="white" {}
  [PerRendererData] _MetalbeeRect ("Metalbee frame", Vector)=(0,0,0,0)
  [PerRendererData] _UBoatPropellerTime ("Propeller time", Float)=0
  [PerRendererData] _UBoatPropeller ("Propeller center and projected radius", Vector)=(0,0,0,0)
  _Color ("Tint",Color)=(1,1,1,1)
  [MaterialToggle] PixelSnap ("Pixel snap",Float)=0
  [HideInInspector] _RendererColor ("Renderer color",Color)=(1,1,1,1)
  [HideInInspector] _Flip ("Flip",Vector)=(1,1,1,1)
  [PerRendererData] _AlphaTex ("External alpha",2D)="white" {}
  [PerRendererData] _EnableExternalAlpha ("Enable external alpha",Float)=0
  [HideInInspector] _ActorZWrite ("Actor depth write",Float)=1
  [HideInInspector] _ActorDepthPass ("Depth-only pass writes (Koh body)",Float)=0
  [HideInInspector] _ActorDepthBias ("Depth test bias (layered parts)",Float)=0
  _ColorKey ("Use original Koh color key",Float)=0
  [PerRendererData] _ActorDepthAnchor ("Depth anchor",Vector)=(0,0,0,1)
  [PerRendererData] _ActorDepthNormal ("Facade depth normal",Vector)=(0,0,0,0)
  [PerRendererData] _Flash ("Hit flash",Float)=0
  [PerRendererData] _FlashColor ("Flash tint",Color)=(1,0.16,0.12,1)
  [PerRendererData] _Breath ("Idle breathing",Float)=0
  [PerRendererData] _FaceFill ("Face fill",Vector)=(0,0,0,0)
  [PerRendererData] _IgnoreCloudShadow ("Ignore cloud shadow",Float)=0
  [PerRendererData] _WaterClip ("Water surface clip height",Float)=-10000
  [PerRendererData] _HdSprite ("Painted HD sprite",Float)=0
  [PerRendererData] _HdVolume ("Soft volume shading for HD monsters/familiars",Float)=0
  [PerRendererData] _ResidentCostumeFrame ("Theater sprite frame UV",Vector)=(0,0,1,1)
  [PerRendererData] _ResidentCostume ("Theater costume enabled / hue",Vector)=(0,0,0,0)
  [PerRendererData] _HdBodyHueShift ("HD green body hue shift",Float)=0
  [PerRendererData] _HdVariantRecolor ("HD palette-ramp recolour (mask + LUT)",Float)=0
  [PerRendererData] _HdVariantMask ("HD variant mask (RGB ramps A/B/C)",2D)="black" {}
  [PerRendererData] _HdVariantLut ("HD variant LUT 256x4",2D)="white" {}
  [PerRendererData] _MonsterIndexed ("Classic indexed monster sheet (red = palette index)",Float)=0
  [PerRendererData] _MonsterPaletteRow ("Genus palette row (enemy, fire, water, wind)",Float)=0
  [PerRendererData] _MonsterPaletteLut ("Monster palette LUT 64x4",2D)="white" {}
 }
 // URP (HLSL). The Built-in SubShader below stays as the fallback.
 // Sprite renderer colour/flip come from unity_SpriteColor/unity_SpriteProps in URP.
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite [_ActorZWrite] Blend One OneMinusSrcAlpha
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   Offset [_ActorDepthBias], [_ActorDepthBias]
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ PIXELSNAP_ON
   #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureMonsterPalette.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureHdBodyHue.hlsl"
   #include "Assets/AzureDreams/Shaders/UBoatPropeller.hlsl"
   float _AzureActorLight;   // Reimagined: scene lights and cloud shadows also tint the characters
   float4 _MainTex_TexelSize;
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;
   float _EnableExternalAlpha;
   float _ColorKey;
   float4 _ActorDepthAnchor;
   float4 _ActorDepthNormal;
   float4 _FaceFill;
   float _Flash, _Breath, _WaterClip, _IgnoreCloudShadow;
   float _HdSprite, _HdBodyHueShift, _HdVariantRecolor, _HdVolume;
   float4 _ResidentCostume, _ResidentCostumeFrame;
   float _MonsterIndexed, _MonsterPaletteRow;
   float4 _FlashColor;
   float4 _UBoatPropeller;
   float4 _MetalbeeRect;
   float _UBoatPropellerTime;
   CBUFFER_END
   
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_AlphaTex); SAMPLER(sampler_AlphaTex);
   TEXTURE2D(_HdVariantMask); SAMPLER(sampler_HdVariantMask);
   TEXTURE2D(_HdVariantLut); SAMPLER(sampler_HdVariantLut);
   // Exact genus colours for painted HD monsters (Documentation/MonsterHDColorVariants.md, same maths as
   // AzureDreams/MonsterVariantRecolor): the mask picks the palette ramp, the LUT maps luminance to the variant's ramp.
   half3 AzHdVariantRecolor(half3 rgb,float2 uv)
   {
    half4 mask=SAMPLE_TEXTURE2D(_HdVariantMask,sampler_HdVariantMask,uv);
    half luminance=saturate(dot(rgb,half3(.2126,.7152,.0722)));
    float u=luminance*255.0/256.0+.5/256.0;
    rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.875)).rgb,mask.r);
    rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.625)).rgb,mask.g);
    // Manoeva's eye/tongue accents use a third native CLUT family. Existing
    // two-region monster masks have B=0 and retain their previous result.
    if(mask.b>.001) rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.375)).rgb,mask.b);
    return rgb;
   }
   // Same sharp-bilinear as AzureSharpSample, but each of the four taps is a palette index that is
   // resolved through the monster LUT before blending (blending raw indices would be meaningless).
   half4 AzIndexedTap(float2 uv)
   {
    half4 c=AzMonsterPaletteTexel(SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0),_MonsterPaletteRow);
    c.rgb*=c.a;
    return c;
   }
   half4 AzIndexedSample(float2 uv)
   {
    half4 plain=AzIndexedTap(uv);
    if(_AzureSharpPixels<.5 || _MainTex_TexelSize.z<1.0) return plain;
    float2 t=uv*_MainTex_TexelSize.zw;
    float2 box=fwidth(t);
    if(max(box.x,box.y)>.7) return plain;
    box=clamp(box,1e-4,1.0);
    float2 tx=t-.5*box;
    float2 p=floor(tx)+smoothstep(1.0-box,1.0,frac(tx));
    float2 i=floor(p), w=p-i;
    float2 u00=(i+.5)*_MainTex_TexelSize.xy, u11=(i+1.5)*_MainTex_TexelSize.xy;
    half4 c00=AzIndexedTap(u00), c10=AzIndexedTap(float2(u11.x,u00.y));
    half4 c01=AzIndexedTap(float2(u00.x,u11.y)), c11=AzIndexedTap(u11);
    return lerp(lerp(c00,c10,w.x),lerp(c01,c11,w.x),w.y);
   }
   half4 AzSampleSprite(float2 uv)
   {
    half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
    #if ETC1_EXTERNAL_ALPHA
    half4 alpha=SAMPLE_TEXTURE2D(_AlphaTex,sampler_AlphaTex,uv);
    color.a=lerp(color.a,alpha.r,_EnableExternalAlpha);
    #endif
    return color;
   }

   // Soft volume from the silhouette alone (no baked art change): a height field from the blurred alpha, light from
   // above (symmetric, so mirrored frames match) plus a gentle darkening toward the rim. Reimagined HD monsters/familiars.
   half3 AzHdVolume(half3 rgb,float2 uv)
   {
    float2 t=_MainTex_TexelSize.xy;
    float r1=5.0,r2=14.0;
    float2 d1=float2(r1,0)*t, d2=float2(0,r1)*t, e1=float2(r2,0)*t, e2=float2(0,r2)*t;
    float aR=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+d1).a, aL=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-d1).a;
    float aU=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+d2).a, aD=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-d2).a;
    float bR=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+e1).a, bL=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-e1).a;
    float bU=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+e2).a, bD=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-e2).a;
    float gx=(aR-aL)*.5+(bR-bL)*.5, gy=(aU-aD)*.5+(bU-bD)*.5;   // v grows upward in the atlas
    float3 n=normalize(float3(-gx*1.6,-gy*1.6,1.0));
    float3 l=normalize(float3(0,.55,.70));
    float flatShade=l.z;
    float shade=1.0+.55*(dot(n,l)-flatShade);
    float inside=(aR+aL+aU+aD+bR+bL+bU+bD)*.125;          // 1 deep inside the body, lower toward the rim
    shade-=.28*(1.0-inside)*(1.0-inside);
    return rgb*clamp(shade+.03,.80,1.12);
   }
   // Lift warm midtones in the face area of selected resident banks, preserving
   // dark linework, highlights and the rest of the costume.
   half3 AzFaceFill(half3 rgb, float2 uv)
   {
    if(_FaceFill.z<.5) return rgb;
    float y=(uv.y-_FaceFill.x)*_FaceFill.y;
    float face=smoothstep(.65,.71,y)*(1-smoothstep(.86,.91,y));
    half skin=smoothstep(.035,.14,rgb.r-rgb.b)*smoothstep(.008,.065,rgb.g-rgb.b);
    half mid=smoothstep(.075,.22,rgb.r)*(1-smoothstep(.74,.98,rgb.r));
    return saturate(rgb + half3(.12,.11,.09)*(face*skin*mid));
   }
   struct AzVertex { float4 vertex:POSITION; float4 color:COLOR; float2 texcoord:TEXCOORD0; };
   struct AzPixel { float4 vertex:SV_POSITION; half4 color:COLOR; float2 texcoord:TEXCOORD0; float worldY:TEXCOORD1; };
   AzPixel vert(AzVertex input)
   {
    AzPixel output;
    float3 position=AzureFlipSprite(input.vertex.xyz);
    // Idle breathing (monsters, Reimagined): stretch up from the feet (sprite origin), phase per actor.
    if(_Breath>0) position.y*=1.0+_Breath*sin(_Time.y*2.4+_ActorDepthAnchor.x*1.7+_ActorDepthAnchor.z*2.3);
    output.vertex=TransformObjectToHClip(position);
    output.texcoord=input.texcoord;
    output.worldY=TransformObjectToWorld(position).y;
    output.color=input.color*_Color*unity_SpriteColor;
    if(_AzureActorLight>.5)
    {
     // Same light pools and cloud shadows as the scenery, sampled at this corner of the sprite.
     float3 world=TransformObjectToWorld(position);
     if(_IgnoreCloudShadow<.5 && _AzureCloudShadow>.001) output.color.rgb*=1.0-AzureCloudShade(world)*.24*_AzureCloudShadow;
     if(_AzureLightCount>.5) output.color.rgb*=1.0+AzureLightPools(world)*.9;
    }
    #ifdef PIXELSNAP_ON
    float2 halfScreen=_ScreenParams.xy*0.5;
    output.vertex.xy=round(output.vertex.xy/output.vertex.w*halfScreen)/halfScreen*output.vertex.w;
    #endif
    float4 view=mul(UNITY_MATRIX_V,float4(TransformObjectToWorld(position),1));
    // Keep the camera-facing silhouette; only depth follows the upright body.
    float3 anchorView=mul(UNITY_MATRIX_V,float4(_ActorDepthAnchor.xyz,1)).xyz;
    // World up in view space is (V[0].y,V[1].y,V[2].y). Keep the sign of V[1].y: the Reversal trap
    // rolls the camera 180 degrees, so camera up points down and the plane must tilt the other way.
    float slope=UNITY_MATRIX_V[2].y/(UNITY_MATRIX_V[1].y<0 ? -max(.25,-UNITY_MATRIX_V[1].y) : max(.25,UNITY_MATRIX_V[1].y));
    if(dot(_ActorDepthNormal.xyz,_ActorDepthNormal.xyz)>.5)
    {
     float3 normalView=mul((float3x3)UNITY_MATRIX_V,_ActorDepthNormal.xyz);
     float plane=dot(normalView,anchorView);
     if(unity_OrthoParams.w>.5)
     {
      if(abs(normalView.z)>.001)
       view.z=(plane-dot(normalView.xy,view.xy))/normalView.z;
     }
     else
     {
      float denominator=dot(normalView,view.xyz/view.z);
      if(abs(denominator)>.001) view.z=plane/denominator;
     }
    }
    else if(unity_OrthoParams.w>.5)
     view.z=anchorView.z+(view.y-anchorView.y)*slope;
    else
    {
     float denominator=1-slope*view.y/view.z;
     view.z=(anchorView.z-slope*anchorView.y)/max(.001,denominator);
    }
    float4 depthClip=mul(UNITY_MATRIX_P,view);
    output.vertex.z=depthClip.z/depthClip.w*output.vertex.w;
    return output;
   }
   // The pale foil is neutral on the source sheet, before genus recolouring.
   half BeeFoil(half4 c)
   {
    half low=min(c.r,min(c.g,c.b));
    return smoothstep(.12h,.36h,low)*(1-smoothstep(.12h,.32h,max(c.r,max(c.g,c.b))-low));
   }
   half4 BeeFinish(half4 c, half4 source, float2 uv, float height)
   {
    half foil=BeeFoil(source);
    float2 p=uv*_MainTex_TexelSize.zw-_MetalbeeRect.xy;
    float phase=height*6.5+sin(_Time.y*2.35)*2.4+UNITY_MATRIX_V[0][0]*1.8;
    half light=saturate(.5+.5*cos(phase));
    half spec=light*light;
    spec*=spec;
    spec*=spec;
    half3 chrome=c.rgb*(.69h+.55h*light)+half3(.68h,.85h,1)*spec*.48h;
    c.rgb=lerp(c.rgb,chrome,(1-foil)*smoothstep(.02h,.25h,max(c.r,max(c.g,c.b))));
    if(_MetalbeeRect.z<0) return c;
    // Blur along the wing stroke, clipped to this packed cel. Keep the shell opaque.
    half streak=0;
    [unroll] for(int i=-4;i<=4;i++)
    {
     float y=p.y+i*5.5;
     float2 q=clamp(float2(p.x,y),.5,_MetalbeeRect.zw-.5);
     half4 tap=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,(q+_MetalbeeRect.xy)*_MainTex_TexelSize.xy,0);
     streak+=tap.a*BeeFoil(tap)*(5-abs(i))*.04h;
    }
    // A thin dark rim between moving foil and air travels with the wing.
    foil=max(foil,smoothstep(.10h,.35h,streak)*(1-smoothstep(.08h,.32h,max(source.r,max(source.g,source.b)))));
    half solid=c.a*(1-foil);
    half film=(1-solid)*streak*.84h;
    half core=c.a*lerp(1.0h,.22h,foil);
    c.a=core+film*(1-core);
    c.rgb=lerp(half3(.71h,.83h,1),c.rgb,core/max(.001h,c.a));
    return c;
   }
   half4 frag(AzPixel input):SV_Target
   {
    // Wading (town stream): nothing below the water surface.
    if(_WaterClip>-9999) clip(input.worldY-_WaterClip);
    half4 color;
    if(_ColorKey<.5 && _HdSprite<.5)
    {
     // Premultiplied sharp-bilinear sample (smooth seams when zoomed in, Reimagined).
     color=_MonsterIndexed>.5 ? AzIndexedSample(input.texcoord)
      : AzureSharpSample(TEXTURE2D_ARGS(_MainTex,sampler_MainTex),input.texcoord,_MainTex_TexelSize,true);
     // Generated/compressed sheets can retain alpha 252/253 throughout solid bodies.
     // Remove that residual see-through before renderer tint/fades; keep soft silhouettes.
     if(color.a>=.95h) { color.rgb/=color.a; color.a=1; }
     color.rgb=AzureResidentCostume(color.rgb,_ResidentCostume,input.texcoord,_ResidentCostumeFrame);
     color.rgb=AzFaceFill(color.rgb,input.texcoord);
     color*=half4(input.color.rgb*input.color.a,input.color.a);
     color.rgb=lerp(color.rgb,color.aaa*_FlashColor.rgb,saturate(_Flash));
     clip(color.a-.01); // Invisible atlas texels must never occlude other actors.
     return color;
    }
    color=AzSampleSprite(input.texcoord);
    half4 beeSource=color;
    if(_ColorKey>.5)
    {
     half3 key=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.0005,.0005)).rgb;
     clip(distance(color.rgb,key)-.002);
    }
    if(_HdVariantRecolor>.5) color.rgb=AzHdVariantRecolor(color.rgb,input.texcoord);
    else color.rgb=AzureHdBodyHue(color.rgb,_HdBodyHueShift);
    if(_HdVolume>.5 && _HdSprite>.5) color.rgb=AzHdVolume(color.rgb,input.texcoord);
    if(_UBoatPropeller.z>0) color.rgb=DrawUBoatPropeller(color.rgb,input.texcoord,_UBoatPropeller,_UBoatPropellerTime);
    UNITY_BRANCH if(_MetalbeeRect.z!=0 && _HdSprite>.5)
     color=BeeFinish(color,beeSource,input.texcoord,input.worldY);
    // Normalize texture opacity before multiplying the actor's intentional fade.
    if(color.a>=.95) color.a=1;
    color.rgb=AzureResidentCostume(color.rgb,_ResidentCostume,input.texcoord,_ResidentCostumeFrame);
     color.rgb=AzFaceFill(color.rgb,input.texcoord);
    color*=input.color;
    color.rgb*=color.a;
    color.rgb=lerp(color.rgb,color.aaa*_FlashColor.rgb,saturate(_Flash));
    clip(color.a-.01);
    return color;
   }
   ENDHLSL
  }
  Pass
  {
   // Depth only, for actors whose colour pass leaves depth off (Koh: his equipment and bike are layered
   // by sortingOrder). Without it, AO/fog/DOF read the scenery behind him and paint it over his body.
   Tags { "LightMode"="SRPDefaultUnlit" }
   ColorMask 0 ZWrite [_ActorDepthPass] Blend Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment fragDepth
   #pragma multi_compile _ PIXELSNAP_ON
   #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
   #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureMonsterPalette.hlsl"
   #include "Assets/AzureDreams/Shaders/AzureHdBodyHue.hlsl"
   #include "Assets/AzureDreams/Shaders/UBoatPropeller.hlsl"
   float _AzureActorLight;   // Reimagined: scene lights and cloud shadows also tint the characters
   float4 _MainTex_TexelSize;
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;
   float _EnableExternalAlpha;
   float _ColorKey;
   float4 _ActorDepthAnchor;
   float4 _ActorDepthNormal;
   float4 _FaceFill;
   float _Flash, _Breath, _WaterClip, _IgnoreCloudShadow;
   float _HdSprite, _HdBodyHueShift, _HdVariantRecolor, _HdVolume;
   float4 _ResidentCostume, _ResidentCostumeFrame;
   float _MonsterIndexed, _MonsterPaletteRow;
   float4 _FlashColor;
   float4 _UBoatPropeller;
   float4 _MetalbeeRect;
   float _UBoatPropellerTime;
   CBUFFER_END
   
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_AlphaTex); SAMPLER(sampler_AlphaTex);
   TEXTURE2D(_HdVariantMask); SAMPLER(sampler_HdVariantMask);
   TEXTURE2D(_HdVariantLut); SAMPLER(sampler_HdVariantLut);
   // Exact genus colours for painted HD monsters (Documentation/MonsterHDColorVariants.md, same maths as
   // AzureDreams/MonsterVariantRecolor): the mask picks the palette ramp, the LUT maps luminance to the variant's ramp.
   half3 AzHdVariantRecolor(half3 rgb,float2 uv)
   {
    half4 mask=SAMPLE_TEXTURE2D(_HdVariantMask,sampler_HdVariantMask,uv);
    half luminance=saturate(dot(rgb,half3(.2126,.7152,.0722)));
    float u=luminance*255.0/256.0+.5/256.0;
    rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.875)).rgb,mask.r);
    rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.625)).rgb,mask.g);
    // Manoeva's eye/tongue accents use a third native CLUT family. Existing
    // two-region monster masks have B=0 and retain their previous result.
    if(mask.b>.001) rgb=lerp(rgb,SAMPLE_TEXTURE2D(_HdVariantLut,sampler_HdVariantLut,float2(u,.375)).rgb,mask.b);
    return rgb;
   }
   // Same sharp-bilinear as AzureSharpSample, but each of the four taps is a palette index that is
   // resolved through the monster LUT before blending (blending raw indices would be meaningless).
   half4 AzIndexedTap(float2 uv)
   {
    half4 c=AzMonsterPaletteTexel(SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0),_MonsterPaletteRow);
    c.rgb*=c.a;
    return c;
   }
   half4 AzIndexedSample(float2 uv)
   {
    half4 plain=AzIndexedTap(uv);
    if(_AzureSharpPixels<.5 || _MainTex_TexelSize.z<1.0) return plain;
    float2 t=uv*_MainTex_TexelSize.zw;
    float2 box=fwidth(t);
    if(max(box.x,box.y)>.7) return plain;
    box=clamp(box,1e-4,1.0);
    float2 tx=t-.5*box;
    float2 p=floor(tx)+smoothstep(1.0-box,1.0,frac(tx));
    float2 i=floor(p), w=p-i;
    float2 u00=(i+.5)*_MainTex_TexelSize.xy, u11=(i+1.5)*_MainTex_TexelSize.xy;
    half4 c00=AzIndexedTap(u00), c10=AzIndexedTap(float2(u11.x,u00.y));
    half4 c01=AzIndexedTap(float2(u00.x,u11.y)), c11=AzIndexedTap(u11);
    return lerp(lerp(c00,c10,w.x),lerp(c01,c11,w.x),w.y);
   }
   half4 AzSampleSprite(float2 uv)
   {
    half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
    #if ETC1_EXTERNAL_ALPHA
    half4 alpha=SAMPLE_TEXTURE2D(_AlphaTex,sampler_AlphaTex,uv);
    color.a=lerp(color.a,alpha.r,_EnableExternalAlpha);
    #endif
    return color;
   }

   // Soft volume from the silhouette alone (no baked art change): a height field from the blurred alpha, light from
   // above (symmetric, so mirrored frames match) plus a gentle darkening toward the rim. Reimagined HD monsters/familiars.
   half3 AzHdVolume(half3 rgb,float2 uv)
   {
    float2 t=_MainTex_TexelSize.xy;
    float r1=5.0,r2=14.0;
    float2 d1=float2(r1,0)*t, d2=float2(0,r1)*t, e1=float2(r2,0)*t, e2=float2(0,r2)*t;
    float aR=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+d1).a, aL=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-d1).a;
    float aU=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+d2).a, aD=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-d2).a;
    float bR=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+e1).a, bL=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-e1).a;
    float bU=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+e2).a, bD=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-e2).a;
    float gx=(aR-aL)*.5+(bR-bL)*.5, gy=(aU-aD)*.5+(bU-bD)*.5;   // v grows upward in the atlas
    float3 n=normalize(float3(-gx*1.6,-gy*1.6,1.0));
    float3 l=normalize(float3(0,.55,.70));
    float flatShade=l.z;
    float shade=1.0+.55*(dot(n,l)-flatShade);
    float inside=(aR+aL+aU+aD+bR+bL+bU+bD)*.125;          // 1 deep inside the body, lower toward the rim
    shade-=.28*(1.0-inside)*(1.0-inside);
    return rgb*clamp(shade+.03,.80,1.12);
   }
   // Lift warm midtones in the face area of selected resident banks, preserving
   // dark linework, highlights and the rest of the costume.
   half3 AzFaceFill(half3 rgb, float2 uv)
   {
    if(_FaceFill.z<.5) return rgb;
    float y=(uv.y-_FaceFill.x)*_FaceFill.y;
    float face=smoothstep(.65,.71,y)*(1-smoothstep(.86,.91,y));
    half skin=smoothstep(.035,.14,rgb.r-rgb.b)*smoothstep(.008,.065,rgb.g-rgb.b);
    half mid=smoothstep(.075,.22,rgb.r)*(1-smoothstep(.74,.98,rgb.r));
    return saturate(rgb + half3(.12,.11,.09)*(face*skin*mid));
   }
   struct AzVertex { float4 vertex:POSITION; float4 color:COLOR; float2 texcoord:TEXCOORD0; };
   struct AzPixel { float4 vertex:SV_POSITION; half4 color:COLOR; float2 texcoord:TEXCOORD0; float worldY:TEXCOORD1; };
   AzPixel vert(AzVertex input)
   {
    AzPixel output;
    float3 position=AzureFlipSprite(input.vertex.xyz);
    // Idle breathing (monsters, Reimagined): stretch up from the feet (sprite origin), phase per actor.
    if(_Breath>0) position.y*=1.0+_Breath*sin(_Time.y*2.4+_ActorDepthAnchor.x*1.7+_ActorDepthAnchor.z*2.3);
    output.vertex=TransformObjectToHClip(position);
    output.texcoord=input.texcoord;
    output.worldY=TransformObjectToWorld(position).y;
    output.color=input.color*_Color*unity_SpriteColor;
    if(_AzureActorLight>.5)
    {
     // Same light pools and cloud shadows as the scenery, sampled at this corner of the sprite.
     float3 world=TransformObjectToWorld(position);
     if(_IgnoreCloudShadow<.5 && _AzureCloudShadow>.001) output.color.rgb*=1.0-AzureCloudShade(world)*.24*_AzureCloudShadow;
     if(_AzureLightCount>.5) output.color.rgb*=1.0+AzureLightPools(world)*.9;
    }
    #ifdef PIXELSNAP_ON
    float2 halfScreen=_ScreenParams.xy*0.5;
    output.vertex.xy=round(output.vertex.xy/output.vertex.w*halfScreen)/halfScreen*output.vertex.w;
    #endif
    float4 view=mul(UNITY_MATRIX_V,float4(TransformObjectToWorld(position),1));
    // Keep the camera-facing silhouette; only depth follows the upright body.
    float3 anchorView=mul(UNITY_MATRIX_V,float4(_ActorDepthAnchor.xyz,1)).xyz;
    // World up in view space is (V[0].y,V[1].y,V[2].y). Keep the sign of V[1].y: the Reversal trap
    // rolls the camera 180 degrees, so camera up points down and the plane must tilt the other way.
    float slope=UNITY_MATRIX_V[2].y/(UNITY_MATRIX_V[1].y<0 ? -max(.25,-UNITY_MATRIX_V[1].y) : max(.25,UNITY_MATRIX_V[1].y));
    if(dot(_ActorDepthNormal.xyz,_ActorDepthNormal.xyz)>.5)
    {
     float3 normalView=mul((float3x3)UNITY_MATRIX_V,_ActorDepthNormal.xyz);
     float plane=dot(normalView,anchorView);
     if(unity_OrthoParams.w>.5)
     {
      if(abs(normalView.z)>.001)
       view.z=(plane-dot(normalView.xy,view.xy))/normalView.z;
     }
     else
     {
      float denominator=dot(normalView,view.xyz/view.z);
      if(abs(denominator)>.001) view.z=plane/denominator;
     }
    }
    else if(unity_OrthoParams.w>.5)
     view.z=anchorView.z+(view.y-anchorView.y)*slope;
    else
    {
     float denominator=1-slope*view.y/view.z;
     view.z=(anchorView.z-slope*anchorView.y)/max(.001,denominator);
    }
    float4 depthClip=mul(UNITY_MATRIX_P,view);
    output.vertex.z=depthClip.z/depthClip.w*output.vertex.w;
    return output;
   }
   half4 frag(AzPixel input):SV_Target
   {
    // Wading (town stream): nothing below the water surface.
    if(_WaterClip>-9999) clip(input.worldY-_WaterClip);
    half4 color;
    if(_ColorKey<.5 && _HdSprite<.5)
    {
     // Premultiplied sharp-bilinear sample (smooth seams when zoomed in, Reimagined).
     color=_MonsterIndexed>.5 ? AzIndexedSample(input.texcoord)
      : AzureSharpSample(TEXTURE2D_ARGS(_MainTex,sampler_MainTex),input.texcoord,_MainTex_TexelSize,true);
     // Generated/compressed sheets can retain alpha 252/253 throughout solid bodies.
     // Remove that residual see-through before renderer tint/fades; keep soft silhouettes.
     if(color.a>=.95h) { color.rgb/=color.a; color.a=1; }
     color.rgb=AzureResidentCostume(color.rgb,_ResidentCostume,input.texcoord,_ResidentCostumeFrame);
     color.rgb=AzFaceFill(color.rgb,input.texcoord);
     color*=half4(input.color.rgb*input.color.a,input.color.a);
     color.rgb=lerp(color.rgb,color.aaa*_FlashColor.rgb,saturate(_Flash));
     clip(color.a-.01); // Invisible atlas texels must never occlude other actors.
     return color;
    }
    color=AzSampleSprite(input.texcoord);
    if(_ColorKey>.5)
    {
     half3 key=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.0005,.0005)).rgb;
     clip(distance(color.rgb,key)-.002);
    }
    if(_HdVariantRecolor>.5) color.rgb=AzHdVariantRecolor(color.rgb,input.texcoord);
    else color.rgb=AzureHdBodyHue(color.rgb,_HdBodyHueShift);
    if(_HdVolume>.5 && _HdSprite>.5) color.rgb=AzHdVolume(color.rgb,input.texcoord);
    if(_UBoatPropeller.z>0) color.rgb=DrawUBoatPropeller(color.rgb,input.texcoord,_UBoatPropeller,_UBoatPropellerTime);
    // Normalize texture opacity before multiplying the actor's intentional fade.
    if(color.a>=.95) color.a=1;
    color.rgb=AzureResidentCostume(color.rgb,_ResidentCostume,input.texcoord,_ResidentCostumeFrame);
     color.rgb=AzFaceFill(color.rgb,input.texcoord);
    color*=input.color;
    color.rgb*=color.a;
    color.rgb=lerp(color.rgb,color.aaa*_FlashColor.rgb,saturate(_Flash));
    clip(color.a-.01);
    return color;
   }
   half4 fragDepth(AzPixel input):SV_Target
   {
    if(_WaterClip>-9999) clip(input.worldY-_WaterClip);
    half4 color=AzSampleSprite(input.texcoord);
    if(_ColorKey>.5)
    {
     half3 key=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.0005,.0005)).rgb;
     clip(distance(color.rgb,key)-.002);
    }
    clip(color.a*input.color.a-.5);
    return 0;
   }
   ENDHLSL
  }
 }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
  Cull Off Lighting Off ZWrite [_ActorZWrite] Blend One OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ PIXELSNAP_ON
   #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
   #include "UnitySprites.cginc"
   #include "Assets/AzureDreams/Shaders/AzureHdBodyHue.hlsl"
   #include "Assets/AzureDreams/Shaders/UBoatPropeller.hlsl"
   float _HdBodyHueShift;
   float4 _ResidentCostume, _ResidentCostumeFrame;
   float _MonsterIndexed, _MonsterPaletteRow;
   sampler2D _MonsterPaletteLut;
   float4 _ActorDepthAnchor;
   float4 _ActorDepthNormal;
   float _ColorKey;
   float4 _UBoatPropeller;
   float _UBoatPropellerTime;
   v2f vert(appdata_t input)
   {
    v2f output=SpriteVert(input);
    float4 world=mul(unity_ObjectToWorld,UnityFlipSprite(input.vertex.xyz,_Flip));
    float4 view=mul(UNITY_MATRIX_V,world);
    // Keep the fully camera-facing silhouette. Only depth follows the
    // upright body represented by that silhouette, instead of a flat card.
    float3 anchorView=mul(UNITY_MATRIX_V,float4(_ActorDepthAnchor.xyz,1)).xyz;
    // World up in view space is (V[0].y,V[1].y,V[2].y). Keep the sign of V[1].y: the Reversal trap
    // rolls the camera 180 degrees, so camera up points down and the plane must tilt the other way.
    float slope=UNITY_MATRIX_V[2].y/(UNITY_MATRIX_V[1].y<0 ? -max(.25,-UNITY_MATRIX_V[1].y) : max(.25,UNITY_MATRIX_V[1].y));
    if(dot(_ActorDepthNormal.xyz,_ActorDepthNormal.xyz)>.5)
    {
        float3 normalView=mul((float3x3)UNITY_MATRIX_V,_ActorDepthNormal.xyz);
        float plane=dot(normalView,anchorView);
        if(unity_OrthoParams.w>.5)
        {
            if(abs(normalView.z)>.001)
                view.z=(plane-dot(normalView.xy,view.xy))/normalView.z;
        }
        else
        {
            float denominator=dot(normalView,view.xyz/view.z);
            if(abs(denominator)>.001) view.z=plane/denominator;
        }
    }
    else if(unity_OrthoParams.w>.5)
        view.z=anchorView.z+(view.y-anchorView.y)*slope;
    else
    {
        // Intersect this pixel's camera ray with the common upright plane.
        // Merely shifting vertex depth is inaccurate in perspective: the
        // head can still cross a surface even when the feet are in front.
        float denominator=1-slope*view.y/view.z;
        view.z=(anchorView.z-slope*anchorView.y)/max(.001,denominator);
    }
    float4 depthClip=mul(UNITY_MATRIX_P,view);
    output.vertex.z=depthClip.z/depthClip.w*output.vertex.w;
    return output;
   }
   fixed4 frag(v2f input):SV_Target
   {
    fixed4 color=SampleSpriteTexture(input.texcoord);
    if(_MonsterIndexed>.5 && color.a>0)
    {
     float index=floor(color.r*255.0+.5);
     if(index<.5) color=fixed4(0,0,0,0); // single-channel sheets have no alpha: index 0 is the empty texel
     fixed4 colour=index<64 ? tex2Dlod(_MonsterPaletteLut,float4((index+.5)/64.0,(_MonsterPaletteRow+.5)/4.0,0,0)) : fixed4(0,0,0,0);
     if(colour.a>.5) color.rgb=colour.rgb;
    }
    if(_ColorKey>.5)
    {
     fixed3 key=tex2D(_MainTex,float2(.0005,.0005)).rgb;
     clip(distance(color.rgb,key)-.002);
    }
    color.rgb=AzureHdBodyHue(color.rgb,_HdBodyHueShift);
    color.rgb=AzureResidentCostume(color.rgb,_ResidentCostume,input.texcoord,_ResidentCostumeFrame);
    if(_UBoatPropeller.z>0) color.rgb=DrawUBoatPropeller(color.rgb,input.texcoord,_UBoatPropeller,_UBoatPropellerTime);
    // Normalize texture opacity before multiplying the actor's intentional fade.
    if(color.a>=.95) color.a=1;
    color*=input.color;
    color.rgb*=color.a;
    clip(color.a-.01);
    return color;
   }
   ENDCG
  }
 }
}
