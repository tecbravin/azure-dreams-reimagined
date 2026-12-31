Shader "AzureDreams/TowerMist"
{
    // The tower's floor mist (TowerGameController.TowerAmbience.cs), drawn into the reduced picture by
    // AzurePostProcessFeature: big soft puffs over each other were the dearest particles at the supersampled size.
    // Same dot as DustMote. Its LightMode keeps URP's own passes from drawing it.
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha One, Zero One
        Pass
        {
            Tags { "LightMode"="AzureGridParticles" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D_X_FLOAT(_AzureSceneDepth);
            float4 _AzureGridCell; // xy: scene pixels per pixel of the reduced picture, zw: last scene pixel
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * 2.0 - 1.0;
                output.color = input.color;
                return output;
            }
            float Seen(float2 pixel, float z)
            {
                float scene = LOAD_TEXTURE2D_X_LOD(_AzureSceneDepth, int2(min(pixel, _AzureGridCell.zw)), 0).r;
                #if UNITY_REVERSED_Z
                return scene <= z ? 0.25 : 0.0;
                #else
                return scene >= z ? 0.25 : 0.0;
                #endif
            }
            half4 frag(Varyings input) : SV_Target
            {
                float r2 = dot(input.uv, input.uv);
                if (r2 >= 1.0) discard;
                float a = 1.0 - sqrt(r2);
                // The part of this pixel's cell that nothing hides: soft edges, like the averaged scene behind it.
                float2 middle = input.positionCS.xy * _AzureGridCell.xy;
                float z = input.positionCS.z;
                float seen;
                if (_AzureGridCell.x <= 1.01 && _AzureGridCell.y <= 1.01)
                {
                    seen = Seen(middle, z) * 4.0;
                }
                else
                {
                    float2 shift = _AzureGridCell.xy * 0.25;
                    seen = Seen(middle - shift, z) + Seen(middle + shift, z) +
                        Seen(middle + float2(shift.x, -shift.y), z) + Seen(middle + float2(-shift.x, shift.y), z);
                }
                return half4(input.color.rgb, a * a * input.color.a * seen);
            }
            ENDHLSL
        }
    }
}
