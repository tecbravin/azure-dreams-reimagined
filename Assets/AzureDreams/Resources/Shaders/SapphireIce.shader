Shader "AzureDreams/SapphireIce"
{
    Properties
    {
        _BaseMap ("Ice Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.88, 0.96, 1, 1)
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
            #include "Assets/AzureDreams/Shaders/AzureFloorMirror.hlsl"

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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 lightDir : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.worldPos = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.worldPos);
                o.worldNormal = TransformObjectToWorldNormal(v.normalOS);
                o.lightDir = normalize(float3(0.45 * sin(_Time.y * 0.55) + 0.35, 0.82, 0.48));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 n = normalize(i.worldNormal);
                float3 eye = normalize(_WorldSpaceCameraPos - i.worldPos);

                // Camera-driven diagonal specular glint + crisp frosty fresnel
                float3 halfVec = normalize(eye + i.lightDir);
                float alignment = saturate(dot(n, halfVec));
                float s2 = alignment * alignment;
                float s4 = s2 * s2;
                float s8 = s4 * s4;
                float spec = s8 * s8 * s2;
                float sheenBand = 0.0;
                if (spec > 0.0) sheenBand = 0.5 + 0.5 * sin(dot(i.worldPos.xz, float2(2.4, 1.9)) - _Time.y * 1.15 + eye.x * 3.0);
                float glint = spec * (0.35 + 0.65 * sheenBand);

                float fresnel = pow(1.0 - saturate(abs(dot(n, eye))), 2.6);
                half3 rgb = tex * i.color.rgb * _BaseColor.rgb;
                rgb += half3(0.55, 0.85, 1.0) * (fresnel * 0.24) + half3(0.78, 0.94, 1.0) * (glint * 0.36);
                rgb = AzureApplyLightPools(rgb, i.worldPos);
                [branch] if (_AzureFloorGloss > .01 && n.y > .99) rgb = AzureFloorShine(rgb, i.worldPos, 1.25);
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
            #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"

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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 lightDir : TEXCOORD3;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.worldPos);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.lightDir = normalize(float3(0.45 * sin(_Time.y * 0.55) + 0.35, 0.82, 0.48));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 tex = tex2D(_BaseMap, i.uv).rgb;
                float3 n = normalize(i.worldNormal);
                float3 eye = normalize(_WorldSpaceCameraPos - i.worldPos);
                float alignment = saturate(dot(n, normalize(eye + i.lightDir)));
                float s2 = alignment * alignment;
                float s4 = s2 * s2;
                float s8 = s4 * s4;
                float spec = s8 * s8 * s2;
                float sheenBand = 0.0;
                if (spec > 0.0) sheenBand = 0.5 + 0.5 * sin(dot(i.worldPos.xz, float2(2.4, 1.9)) - _Time.y * 1.15 + eye.x * 3.0);
                float fresnel = pow(1.0 - saturate(abs(dot(n, eye))), 2.6);
                fixed3 rgb = tex * i.color.rgb * _BaseColor.rgb;
                rgb += fixed3(0.55, 0.85, 1.0) * (fresnel * 0.24) + fixed3(0.78, 0.94, 1.0) * (spec * (0.35 + 0.65 * sheenBand) * 0.36);
                return fixed4(AzureApplyLightPools(rgb, i.worldPos), 1.0);
            }
            ENDCG
        }
    }
}
