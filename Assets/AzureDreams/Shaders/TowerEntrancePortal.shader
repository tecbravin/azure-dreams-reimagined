Shader "AzureDreams/TowerEntrancePortal"
{
    Properties
    {
        _MainTex ("Portal", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _VerticalEdgeFade ("Top and bottom fade", Range(0.01, 0.45)) = 0.18
        _HorizontalEdgeFade ("Side fade", Range(0.01, 0.3)) = 0.05
        _GateTime ("Opening seconds", Float) = 0
        _Opacity ("Opacity", Range(0, 1)) = 0.92
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            half _VerticalEdgeFade;
            half _HorizontalEdgeFade;
            half _Opacity;
            float _GateTime;
            CBUFFER_END

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct FragmentInput
            {
                float4 position : SV_POSITION;
                float2 vortex : TEXCOORD1;
                half highlight : TEXCOORD2;
                float2 uv : TEXCOORD0;
            };

            FragmentInput vert(VertexInput input)
            {
                FragmentInput output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                // Rotate inside a stationary doorway without sampling beyond the texture.
                float t = max(0.0, _GateTime - 0.53);
                float sn, cs;
                sincos(t * 1.15, sn, cs);
                float2 p = output.uv - 0.5;
                float zoom = 0.70 - 0.12 * smoothstep(0.0, 0.68, t);
                output.vortex = 0.5 + zoom * float2(cs*p.x - sn*p.y, sn*p.x + cs*p.y);
                output.highlight = 0.45 * (1.0 - smoothstep(0.0, 0.55, abs(t - 0.68)));
                return output;
            }

            half4 frag(FragmentInput input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.vortex) * _Color;
                if (input.highlight > 0.001h)
                {
                    half2 delta = input.uv - 0.5h;
                    color.rgb += half3(0.38h, 0.85h, 1.0h) * input.highlight * saturate(1.0h - 5.0h * dot(delta, delta));
                }
                half verticalEdge = min(input.uv.y, 1.0h - input.uv.y);
                half horizontalEdge = min(input.uv.x, 1.0h - input.uv.x);
                half verticalFade = smoothstep(0.0h, _VerticalEdgeFade, verticalEdge);
                half horizontalFade = smoothstep(0.0h, _HorizontalEdgeFade, horizontalEdge);
                color.a *= verticalFade * horizontalFade * _Opacity;
                return color;
            }
            ENDHLSL
        }
    }
}
