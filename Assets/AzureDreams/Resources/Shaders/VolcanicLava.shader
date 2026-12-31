Shader "AzureDreams/VolcanicLava"
{
    Properties
    {
        _BaseMap ("Lava Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 flow : TEXCOORD1; // world height, pulse phase, normal Y
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                // Gentle heat-swell breathing on top pool surfaces
                float isTop = step(0.5, abs(v.normalOS.y));
                wp.y += isTop * 0.014 * sin(_Time.y * 1.35 + wp.x * 0.9 + wp.z * 0.75);
                o.positionCS = TransformWorldToHClip(wp);
                o.flow = float3(wp.y, wp.x * 1.3 - wp.z * 1.1, TransformObjectToWorldNormal(v.normalOS).y);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float isFall = step(abs(i.flow.z), 0.5);
                // Cross-drifting lava layers on pools; continuous downward pour on side falls
                float2 uvA, uvB;
                if (isFall > 0.5)
                {
                    uvA = i.uv + float2(0.0, -t * 0.24);
                    uvB = i.uv * 1.18 + float2(0.04 * sin(t + i.flow.x * 2.0), -t * 0.34);
                }
                else
                {
                    uvA = i.uv + float2(t * 0.018, t * 0.012);
                    uvB = i.uv * 1.18 + float2(-t * 0.014, t * 0.021);
                }

                half3 texA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvA).rgb;
                half3 texB = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb;
                half3 baseCol = lerp(texA, texB, 0.38);

                // Extract hot magma cracks and pulse them smoothly
                half heat = saturate((baseCol.r * 1.15 - baseCol.b * 0.75) * 1.1);
                half pulse = 0.88 + 0.16 * sin(t * 2.2 + i.flow.y);
                half crack = pow(heat, 2.2) * pulse;
                half3 glow = half3(1.0, 0.44, 0.06) * (crack * (0.42 + 0.22 * isFall));

                // Vertex color encodes subtle edge crust darkening (top) vs bright pour (falls)
                half3 rgb = (baseCol * i.color.rgb + glow) * _BaseColor.rgb;
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _BaseMap;
            float4 _BaseMap_ST;
            fixed4 _BaseColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 flow : TEXCOORD1; // world height, pulse phase, normal Y
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float isTop = step(0.5, abs(v.normal.y));
                wp.y += isTop * 0.014 * sin(_Time.y * 1.35 + wp.x * 0.9 + wp.z * 0.75);
                o.pos = UnityWorldToClipPos(wp);
                o.flow = float3(wp.y, wp.x * 1.3 - wp.z * 1.1, UnityObjectToWorldNormal(v.normal).y);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float isFall = step(abs(i.flow.z), 0.5);
                float2 uvA, uvB;
                if (isFall > 0.5)
                {
                    uvA = i.uv + float2(0.0, -t * 0.24);
                    uvB = i.uv * 1.18 + float2(0.04 * sin(t + i.flow.x * 2.0), -t * 0.34);
                }
                else
                {
                    uvA = i.uv + float2(t * 0.018, t * 0.012);
                    uvB = i.uv * 1.18 + float2(-t * 0.014, t * 0.021);
                }
                fixed3 texA = tex2D(_BaseMap, uvA).rgb;
                fixed3 texB = tex2D(_BaseMap, uvB).rgb;
                fixed3 baseCol = lerp(texA, texB, 0.38);
                fixed heat = saturate((baseCol.r * 1.15 - baseCol.b * 0.75) * 1.1);
                fixed pulse = 0.88 + 0.16 * sin(t * 2.2 + i.flow.y);
                fixed3 glow = fixed3(1.0, 0.44, 0.06) * (pow(heat, 2.2) * pulse * (0.42 + 0.22 * isFall));
                return fixed4((baseCol * i.color.rgb + glow) * _BaseColor.rgb, 1.0);
            }
            ENDCG
        }
    }
}
