Shader "AzureDreams/IfritAsh"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Phase;
            float _Ground, _BaseY, _Mirror, _HdVariantRecolor;
            float4 _Region, _Tint;
            CBUFFER_END
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.uv = uv * 2 - 1;
                return o;
            }
            TEXTURE2D(_Frame); SAMPLER(sampler_Frame);
            TEXTURE2D(_HdVariantMask); SAMPLER(sampler_HdVariantMask);
            TEXTURE2D(_HdVariantLut); SAMPLER(sampler_HdVariantLut);

   half3 AzHdVariantRecolor(half3 rgb,float2 uv)
   {
    half4 mask=SAMPLE_TEXTURE2D(_HdVariantMask,sampler_HdVariantMask,uv);
    if(mask.r<=.001h && mask.g<=.001h && mask.b<=.001h) return rgb;
    half luminance=saturate(dot(rgb,half3(.2126,.7152,.0722)));
    float u=luminance*255.0/256.0+.5/256.0;
    if(mask.r>.001h) rgb=lerp(rgb,SAMPLE_TEXTURE2D_LOD(_HdVariantLut,sampler_HdVariantLut,float2(u,.875),0).rgb,mask.r);
    if(mask.g>.001h) rgb=lerp(rgb,SAMPLE_TEXTURE2D_LOD(_HdVariantLut,sampler_HdVariantLut,float2(u,.625),0).rgb,mask.g);
    // Manoeva's eye/tongue accents use a third native CLUT family. Existing
    // two-region monster masks have B=0 and retain their previous result.
    if(mask.b>.001h) rgb=lerp(rgb,SAMPLE_TEXTURE2D_LOD(_HdVariantLut,sampler_HdVariantLut,float2(u,.375),0).rgb,mask.b);
    return rgb;
   }
            float grain(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 frag(Pixel i) : SV_Target
            {
                float t = _Phase;
                float2 p = i.uv;
                float n = grain(floor(p * 34));
                float coarse = .6*grain(floor(p * 9)) + .4*grain(floor(p * 17 + n));
                if (_Ground > .5)
                {
                    float r = length(p) + .23 * coarse + .25 * n;
                    float cover = 1 - smoothstep(.78,1.02,r);
                    float ash = (.13 + .27*n + .18*coarse) * (1 - .65*saturate(r));
                    float hot = step(.92,n) * (1 - smoothstep(.62,.88,t));
                    return half4(ash.xxx + half3(1,.25,.025)*hot, cover * (1 - smoothstep(.8,1,t)));
                }

                float2 local = .5 + p * float2(.8*_Mirror,.65);
                half4 body = 0;
                if (all(abs(local-.5) <= .5))
                {
                    float2 uv = _Region.xy + local*_Region.zw;
                    body = SAMPLE_TEXTURE2D(_Frame,sampler_Frame,uv);
                    if (body.a > .001h)
                    {
                        if (_HdVariantRecolor > .5) body.rgb = AzHdVariantRecolor(body.rgb,uv);
                        body *= _Tint;
                        // A ragged incandescent edge cools to charcoal, then breaks into flakes.
                        float burn = t - (.05 + .31*(1-local.y) + .13*coarse + .07*n);
                        half3 coal = (.08 + .26*n + .24*body.g).xxx;
                        body.rgb = lerp(body.rgb,coal,smoothstep(0,.09,burn));
                        body.rgb += half3(1,.39,.045)*(1-smoothstep(0,.045,abs(burn-.045)));
                        body.a *= 1-smoothstep(.13,.19,burn);
                    }
                }

                float2 drift = p*float2(25,31);
                drift.y += 43*t*t;
                drift.x += sin(drift.y*.32 + 9*t)*1.6 - 6*t;
                float seed = grain(floor(drift));
                float flakes = 0;
                if (seed >= .86)
                {
                    float dotSize = length(frac(drift)-.5);
                    flakes = 1-smoothstep(.18,.46,dotSize);
                    flakes *= smoothstep(.12,.33,t)*(1-smoothstep(.62,.9,t));
                    flakes *= smoothstep(_BaseY-.04,_BaseY+.04,local.y);
                    flakes *= 1-smoothstep(.56,.96,length(float2(p.x,p.y+t*.8)));
                }
                half3 debris = seed > .976 ? half3(1,.43,.06) : half3(.67,.62,.57);
                return half4(lerp(body.rgb,debris,flakes),max(body.a,flakes));
            }
            ENDHLSL
        }
    }
}
