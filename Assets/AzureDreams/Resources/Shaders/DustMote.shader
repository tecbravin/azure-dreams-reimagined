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
                    // Light shaft: soft sides, bright at the window (v = 1), fading to the floor, slow shimmer.
                    float side = 1.0 - abs(p.x);
                    alpha = side * side * smoothstep(0.0, 0.7, input.uv.y) * (0.85 + 0.15 * sin(_Time.y * 0.7 + input.uv.x * 5.0));
                }
                else if (_Ring > 0.5) alpha = saturate(1.0 - abs(r - 0.82) / 0.13);
                half3 rgb = input.color.rgb;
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
