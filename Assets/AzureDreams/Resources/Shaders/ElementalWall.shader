Shader "AzureDreams/ElementalWall"
{
    Properties {
        _Tint ("Element", Color) = (0.36,0.78,1,1)
        _Phase ("Phase", Float) = 0
        _HD ("Smooth", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Phase, _HD;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float3 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; float fade : TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float layer = v.uv.z;
                // PS1 draw_cylindrical.c uses phase << 5 and -(phase << 6).
                float a = _Phase * lerp(1.8,-3.6,layer);
                float2 cs = float2(cos(a),sin(a));
                float2 xz = v.pos.xz;
                v.pos.xz = xz.x * cs + xz.y * float2(-cs.y,cs.x);
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.fade = smoothstep(0,.12,_Phase)*(1-smoothstep(.66,1,_Phase));
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 uv = i.uv.xy;
                if (_HD < .5) uv = (floor(uv * float2(144,64)) + .5) / float2(144,64);
                float x = uv.x, y = uv.y, layer = i.uv.z;
                float t = _Phase;
                float wave = sin(TWO_PI * (4*x - .65*t));
                float edge = min(y,1-y);
                float rim = exp2(-95*abs(edge-.035)) + .32*exp2(-18*edge);
                float light;
                if (layer > .5)
                {
                    float crest = abs(y - (.21 + .57*t + .09*wave));
                    float ribbon = exp2(-66*crest) + .24*exp2(-12*crest);
                    light = .10 + .64*ribbon + rim*.72;
                }
                else
                {
                    float u = abs(frac(8*x)-.5);
                    float gem = abs(u + abs(y-.50)*2.6 - .32);
                    float facets = exp2(-52*gem) + .65*exp2(-30*(u+abs(y-.50)));
                    float s = saturate(.5+.5*sin(TWO_PI*(16*x+.10*wave)));
                    float s2 = s * s;
                    float shafts = (s2 * s2 * s2) * (1-y);
                    light = .12 + .52*shafts + .80*facets + rim*.72;
                }
                half3 tint = lerp(_Tint.rgb,1.0.xxx,saturate(light-.54)*.68);
                return half4(tint * lerp(1,1.45,_HD), saturate(light*.64)*i.fade);
            }
            ENDHLSL
        }
    }
}
