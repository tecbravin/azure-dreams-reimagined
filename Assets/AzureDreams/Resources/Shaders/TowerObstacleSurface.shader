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
                float3 light = normalize(float3(-.4,.85,-.35));
                half3 color = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                color *= .62 + .38 * saturate(dot(n,light));
                // Hot rock: the dark creases of the painted stone glow and pulse.
                half crease = 1 - smoothstep(.16, .42, dot(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb, half3(.3,.59,.11)));
                half pulse = .80 + .20 * sin(_Time.y * 3.2 + i.world.y * 7 + i.world.x * 4);
                color = lerp(color, color * half3(.95,.50,.36) + half3(1.5,.46,.07) * crease * pulse, _Heat);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                color += _Ice * (.10 * pow(1-saturate(dot(n,view)),3) + .22 * pow(saturate(dot(n,normalize(light+view))),24));
                return half4(AzureApplyLightPools(color,i.world),1);
            }
            ENDHLSL
        }
    }
}
