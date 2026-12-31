Shader "AzureDreams/TowerObstacleSurface"
{
    Properties
    {
        _MainTex ("Painted material", 2D) = "white" {}
        _Ice ("Ice sheen", Float) = 0
        _Heat ("Glowing cracks", Float) = 0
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
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Ice, _Heat;
            CBUFFER_END
            struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Pixel { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.vertex.xyz);
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }
            half4 frag(Pixel i):SV_Target
            {
                float3 n = normalize(i.normal);
                static const float3 light = float3(-0.3990037, 0.8478829, -0.3491283); // normalize((-0.4, 0.85, -0.35))
                half3 color = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                half lit = .62h + .38h * saturate(dot(n, light));
                // Only the molten veins emit light. Leave the basalt shaded.
                if (_Heat > 0.001)
                {
                    half molten = _Heat * smoothstep(.18h, .78h, color.r - color.b);
                    half pulse = .80h + .20h * sin(_Time.y * 3.2 + i.world.y * 7 + i.world.x * 4);
                    color *= lerp(lit, .75h + .65h * pulse, molten);
                }
                else
                {
                    color *= lit;
                }
                if (_Ice > 0.001)
                {
                    float3 view = normalize(_WorldSpaceCameraPos - i.world);
                    float fres = 1.0 - saturate(dot(n, view));
                    float fres3 = fres * fres * fres;
                    float nh = saturate(dot(n, normalize(light + view)));
                    float nh2 = nh * nh;
                    float nh4 = nh2 * nh2;
                    float nh8 = nh4 * nh4;
                    color += _Ice * (.10 * fres3 + .22 * (nh8 * nh8 * nh8));
                }
                return half4(AzureApplyLightPools(color,i.world),1);
            }
            ENDHLSL
        }
    }
}
