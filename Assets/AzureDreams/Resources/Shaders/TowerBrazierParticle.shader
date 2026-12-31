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
                float t = saturate(input.uv.y);
                float sway = (sin(_Time.y * 4.7 + t * 5.4) * 0.05 + sin(_Time.y * 7.9 + t * 8.2 + 1.1) * 0.02)
                    * smoothstep(0.0, 0.35, t);
                input.positionOS.x += sway;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float ax = abs(p.x);
                if (ax > 0.96) return half4(0, 0, 0, 0);
                float t = saturate(input.uv.y);
                // Fire should bloom at the bowl and taper upward, not form an hourglass.
                float body = (1.0 - smoothstep(0.78, 1.0, t));
                float baseLobe = 0.88 * pow(saturate(1.0 - t), 0.72);
                float width = 0.035 + baseLobe;
                width += (sin(_Time.y * 5.0 + t * 4.2) * 0.035
                    + sin(_Time.y * 8.3 + t * 7.4 + 1.2) * 0.018) * body;
                float edge = width - ax;
                float alpha = smoothstep(0.0, 0.16, edge);
                alpha *= smoothstep(0.0, 0.10, t) * (1.0 - smoothstep(0.82, 1.0, p.y));

                float core = 1.0 - smoothstep(0.0, width * 0.72, ax);
                half3 color = lerp(input.color.rgb, half3(1.0, 0.92, 0.62), core * 0.42);
                color *= 0.78 + 0.22 * saturate(t * 2.2);
                alpha *= input.color.a;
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
                float t = saturate(input.uv.y);
                float sway = (sin(_Time.y * 4.7 + t * 5.4) * 0.05 + sin(_Time.y * 7.9 + t * 8.2 + 1.1) * 0.02)
                    * smoothstep(0.0, 0.35, t);
                input.position.x += sway;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float t = saturate(input.uv.y);
                // Fire should bloom at the bowl and taper upward, not form an hourglass.
                float body = (1.0 - smoothstep(0.78, 1.0, t));
                float baseLobe = 0.88 * pow(saturate(1.0 - t), 0.72);
                float width = 0.035 + baseLobe;
                width += (sin(_Time.y * 5.0 + t * 4.2) * 0.035
                    + sin(_Time.y * 8.3 + t * 7.4 + 1.2) * 0.018) * body;
                float edge = width - abs(p.x);
                float alpha = smoothstep(0.0, 0.16, edge);
                alpha *= (1.0 - smoothstep(0.82, 1.0, p.y));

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
