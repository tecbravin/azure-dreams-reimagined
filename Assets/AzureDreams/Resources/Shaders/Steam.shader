// Soft vapour puffs (SteamPlume.cs): a round falloff broken up by two layers of drifting value noise.
// Colour and opacity come from the vertex; uv2.x is the puff's own noise seed.
Shader "AzureDreams/Steam"
{
    Properties { _ZTest ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest [_ZTest] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv; output.seed = input.seed; output.color = input.color;
                return output;
            }
            float Noise(float2 p) { return AzureNoiseTap(p).g; }
            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 1.0) return half4(0, 0, 0, 0);
                float soft = 1.0 - sqrt(r2);
                soft = soft * soft * (3.0 - 2.0 * soft);
                float2 drift = float2(input.seed.x * 23.0, input.seed.x * 41.0 - _Time.y * 0.45);
                float noise = Noise(uv * 2.6 + drift) * 0.65 + Noise(uv * 5.7 + drift * 1.7) * 0.35;
                return half4(input.color.rgb, input.color.a * soft * saturate(noise * 1.7 - 0.2));
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [_ZTest] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; fixed4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; fixed4 color : COLOR; };
            V vert(A i) { V o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.uv; o.seed = i.seed; o.color = i.color; return o; }
            float Noise(float2 p) { return AzureNoiseTap(p).g; }
            fixed4 frag(V i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 1.0) return fixed4(0, 0, 0, 0);
                float soft = 1.0 - sqrt(r2);
                soft = soft * soft * (3.0 - 2.0 * soft);
                float2 drift = float2(i.seed.x * 23.0, i.seed.x * 41.0 - _Time.y * 0.45);
                float noise = Noise(i.uv * 2.6 + drift) * 0.65 + Noise(i.uv * 5.7 + drift * 1.7) * 0.35;
                return fixed4(i.color.rgb, i.color.a * soft * saturate(noise * 1.7 - 0.2));
            }
            ENDCG
        }
    }
}
