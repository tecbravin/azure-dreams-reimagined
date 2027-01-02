Shader "AzureDreams/DustMote"
{
    Properties { _Ring ("Ring instead of dot (ripples)", Float) = 0 _Boost ("HDR brightness (bloom)", Float) = 1 _Core ("Hot core", Float) = 0 }
    // Soft additive dot for floating dust (TowerGameController.DustMotes.cs). Colour/alpha from the particle.
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Ring, _Boost, _Core;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv; output.color = input.color;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (_Ring < 0.5 && _Core < 0.5 && r2 >= 1.0) return half4(0, 0, 0, 0);
                float r = sqrt(r2);
                float alpha = saturate(1.0 - r); alpha *= alpha;
                if (_Ring > 1.5)
                {
                    // Keep the rays aligned with the window as the shaft fans out.
                    float v = saturate(input.uv.y);
                    float time = _Time.y * .32;
                    float x = p.x + .035 * (1-v) * sin(time + 3*v);
                    float broad = saturate(1 - p.x*p.x);
                    float bands = .5 + .5 * sin(16*x + time);
                    float threads = .5 + .5 * sin(37*x - time*.63);
                    float scatter = .55 + .42*bands*bands + .26*threads*threads;
                    float source = smoothstep(.68,1,v);
                    // Architectural window-pane light mask: soft vertical mullions and upper transom bar.
                    float mBar = abs(x) - .38;
                    float mullion = 1.0 - .34 * exp(-mBar * mBar * 160.0) * smoothstep(.15, .75, v);
                    float tBar = v - .74;
                    float transom = 1.0 - .22 * exp(-tBar * tBar * 120.0);
                    alpha = broad*broad * smoothstep(0,.48,v) * (.62 + .45*v + .23*source) * scatter * mullion * transom;
                }
                else if (_Ring > 0.5) alpha = saturate(1.0 - abs(r - 0.82) / 0.13);
                half3 rgb = input.color.rgb;
                if (_Ring < -.5)
                {
                    // Halo only. Soft skirt and a small hot centre, both zero at the rim.
                    float skirt = saturate(1-r2);
                    float core = alpha*alpha;
                    alpha = .52*skirt*skirt/(1+6*r2) + .48*core;
                    rgb = lerp(rgb, half3(1,.96,.83), .32*core);
                }
                if (_Core > 0.5)
                {
                    // Hot centre + a four-point star: values above 1 so the HDR bloom spreads them.
                    float2 q = abs(p);
                    float star = saturate(1.0 - q.x * 9.0) * saturate(1.0 - q.y) + saturate(1.0 - q.y * 9.0) * saturate(1.0 - q.x);
                    float s = saturate(1.0 - r);
                    float s2 = s * s;
                    float hot = s2 * s2 * s2;
                    alpha = saturate(alpha * 0.6 + star * 0.8 + hot);
                    rgb = lerp(rgb, half3(1, 1, 1), saturate(hot + star * 0.5));
                }
                return half4(rgb * _Boost, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float _Ring, _Boost;
            V vert(A i) { V o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.uv; o.color = i.color; return o; }
            fixed4 frag(V i) : SV_Target { float r = length(i.uv * 2 - 1); float a = saturate(1 - r); a *= a; if (_Ring > 0.5) a = saturate(1 - abs(r - 0.82) / 0.13); return fixed4(i.color.rgb * _Boost, a * i.color.a); }
            ENDCG
        }
    }
}
