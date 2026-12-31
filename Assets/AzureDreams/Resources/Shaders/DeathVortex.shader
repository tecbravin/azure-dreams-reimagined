Shader "AzureDreams/DeathVortex"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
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
            float _Phase;
            CBUFFER_END
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float spin : TEXCOORD1; };
            Pixel vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.uv = uv * 2 - 1;
                o.spin = 10 * _Phase + 6 * _Phase * _Phase;
                return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                if (r2 >= 1.0) return half4(0, 0, 0, 0);
                float r = sqrt(r2);
                float a = atan2(i.uv.y, i.uv.x + .00001) + i.spin;
                float wave = 3*a + 19*r + .6*sin(5*a + 28*r);
                float arm = .5 + .5*cos(wave);
                float a2 = arm * arm;
                float a4 = a2 * a2;
                float streak = (a4 * a4 * arm) * (.65 + .35*cos(7*a + 47*r));
                float glow = smoothstep(.2, .39, r) * (1 - smoothstep(.39, .97, r));
                float rim = 1 - smoothstep(0, .065, abs(r - .32 - .02*sin(wave)));
                float3 light = float3(.21,.045,.61) * (arm + .38) + float3(.52,.43,1) * streak;
                float3 rgb = float3(.014,.003,.04) + light * glow + float3(.64,.81,1) * rim;
                float alpha = 1 - smoothstep(.49 + .27*arm, 1, r);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
