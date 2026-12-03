// Retail bath rooms of Koh's house (HomeBathRoom): painter's order like the PS1 ordering table, one premultiplied
// blend for opaque (a=1), additive (a=0) and half/half (a=0.5) texels, vertex colour = native face lighting.
Shader "AzureDreams/HomeBath"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _StraightAlpha ("Texture has straight alpha", Float) = 0
    }
    // URP (HLSL). The Built-in SubShader below stays as the fallback.
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha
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
            half _StraightAlpha;
            CBUFFER_END

            struct AzVertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct AzPixel { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            AzPixel vert(AzVertex input)
            {
                AzPixel output;
                output.vertex = TransformObjectToHClip(input.vertex.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(AzPixel input) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                texel.rgb *= lerp(1.0h, texel.a, _StraightAlpha);
                return half4(texel.rgb * input.color.rgb, texel.a);
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed _StraightAlpha;

            struct AppData { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            Varyings vert(AppData input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, input.uv);
                texel.rgb *= lerp(1.0, texel.a, _StraightAlpha);
                return fixed4(texel.rgb * input.color.rgb, texel.a);
            }
            ENDCG
        }
    }
}
