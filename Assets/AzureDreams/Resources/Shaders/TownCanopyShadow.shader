Shader "AzureDreams/TownCanopyShadow"
{
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest LEqual
        Offset -1, -1
        Blend Zero OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"

            struct Pixel { float4 position : SV_POSITION; half opacity : TEXCOORD0; };
            Pixel vert(float3 position : POSITION, half4 color : COLOR)
            {
                Pixel output;
                output.position = TransformObjectToHClip(position);
                output.opacity = color.a;
                return output;
            }
            half4 frag(Pixel input) : SV_Target { return half4(0, 0, 0, input.opacity); }
            ENDHLSL
        }
    }
}
