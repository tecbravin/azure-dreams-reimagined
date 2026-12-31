Shader "AzureDreams/HolyBeam"
{
    // PS1 semi-transparency mode 1 (background + sprite) for retail effect sprites such as the tornado.
    Properties { [HideInInspector] _BlendOp ("Blend", Float) = 0
         [PerRendererData] _MainTex ("Sprite", 2D) = "black" {}
        _Disc ("Floor disc", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One One
        BlendOp [_BlendOp]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _Disc;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 beamUv : TEXCOORD1; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                float row = round(output.color.a * 255.0) - 1.0;
                output.beamUv = float2(input.uv.x, 1.0 - (row + 16.0 * input.uv.y) / 208.0);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                if (_Disc > .5)
                {
                    half4 center = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                    return half4(center.rgb * center.a * .5, 0);
                }
                // Sprite alpha encodes the first VRAM row + 1. GT4 upper corners are black.
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.beamUv);
                texel.rgb *= input.color.rgb * (1.0 - input.uv.y);
                return half4(texel.rgb * texel.a, 0);
            }
            ENDHLSL
        }
    }
}
