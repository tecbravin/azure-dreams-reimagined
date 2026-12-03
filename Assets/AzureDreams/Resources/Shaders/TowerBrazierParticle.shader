Shader "AzureDreams/TowerBrazierParticle"
{
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "RenderPipeline"="UniversalPipeline"
        }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float t = saturate(input.uv.y);
                float width = 0.12 + 0.88 * pow(saturate(sin(3.14159265 * t)), 0.72);
                float edge = width - abs(p.x);
                float alpha = smoothstep(0.0, 0.16, edge);
                alpha *= smoothstep(-0.95, -0.25, p.y) * (1.0 - smoothstep(0.82, 1.0, p.y));

                float core = 1.0 - smoothstep(0.0, width * 0.72, abs(p.x));
                half3 color = lerp(input.color.rgb, half3(1.0, 0.92, 0.62), core * 0.42);
                color *= 0.78 + 0.22 * saturate(t * 2.2);
                alpha *= input.color.a;
                clip(alpha - 0.008);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float t = saturate(input.uv.y);
                float width = 0.12 + 0.88 * pow(saturate(sin(3.14159265 * t)), 0.72);
                float edge = width - abs(p.x);
                float alpha = smoothstep(0.0, 0.16, edge);
                alpha *= smoothstep(-0.95, -0.25, p.y) * (1.0 - smoothstep(0.82, 1.0, p.y));

                float core = 1.0 - smoothstep(0.0, width * 0.72, abs(p.x));
                fixed3 color = lerp(input.color.rgb, fixed3(1.0, 0.92, 0.62), core * 0.42);
                color *= 0.78 + 0.22 * saturate(t * 2.2);
                alpha *= input.color.a;
                clip(alpha - 0.008);
                return fixed4(color, alpha);
            }
            ENDCG
        }
    }
}
