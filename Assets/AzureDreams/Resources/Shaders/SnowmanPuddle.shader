Shader "AzureDreams/SnowmanPuddle"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Slime ("Slime mode", Float) = 0
        [PerRendererData] _SlimeLut ("Slime palette", 2D) = "white" {}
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
            float _Phase, _Slime;
            CBUFFER_END
            TEXTURE2D(_SlimeLut); SAMPLER(sampler_SlimeLut);
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 phaseFade : TEXCOORD1; };
            Pixel vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.uv = uv * 2 - 1;
                o.phaseFade = float2(1 - smoothstep(.8, 1, _Phase), smoothstep(.55, .64, _Phase));
                return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float2 p = i.uv;
                float r2 = dot(p, p);
                if (r2 >= 0.98) return half4(0, 0, 0, 0);
                float a = atan2(p.y, p.x + .00001);
                float r = sqrt(r2) + .062*sin(3*a + .5) + .04*sin(5*a + 1.7) + .025*cos(8*a + 5*_Phase);
                float edge = .84 - r;
                float coverage = smoothstep(-.018,.018,edge);
                if (coverage <= 0.001) return half4(0, 0, 0, 0);
                float rim = 1 - smoothstep(.015,.07,edge);
                float ripple = length(p - float2(.09,-.04));
                float wave = abs(ripple - 2.1 * (_Phase - .55));
                float ring = (1 - smoothstep(.008,.034,wave)) * i.phaseFade.y;
                float gleam = smoothstep(.85,.98,sin(15*p.y + 2*p.x + sin(5*p.x) + 5*_Phase))
                    * smoothstep(.25,.7,abs(p.x)) * (1 - rim);
                if (_Slime > .5)
                {
                    float u = saturate(.56 + .19*p.y - .26*rim + .08*sin(9*r - 13*_Phase));
                    half3 gel = _Slime > 1.5 ? SAMPLE_TEXTURE2D_LOD(_SlimeLut,sampler_SlimeLut,float2(u,.875),0).rgb
                                             : half3(.81,.51,.07)*u*1.8;
                    float sheen = 1 - smoothstep(.018,.065,abs(edge-.105));
                    gel += .52*sheen*saturate(p.y-p.x) + .38*gleam + .15*ring;
                    return half4(gel,coverage*.96*i.phaseFade.x);
                }
                half3 water = lerp(half3(.055,.31,.59),half3(.27,.79,.96),saturate(.36 + .51*p.y + .35*r));
                water += half3(.56,.67,.72) * (rim*.75 + gleam + ring*.66);
                return half4(water, coverage * (.83 + .16*rim) * i.phaseFade.x);
            }
            ENDHLSL
        }
    }
}
