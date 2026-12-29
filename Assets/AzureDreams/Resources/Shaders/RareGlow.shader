Shader "Hidden/AzureDreams/URP/RareGlow"
{
    // Reimagined: the glow of rare ground items, eggs and quest items (Rendering/GlowHalo.cs), drawn by
    // AzurePostProcessFeature on top of the enlarged frame, at screen resolution. Drawn inside the 480p/240p
    // grid (a sprite plus bloom) the same glow was enlarged with point filtering and looked blocky.
    // One full-screen pass with screen blending, so bright areas never clip into a flat disc.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "AzureDreams Rare Glow"
            Blend OneMinusDstColor One, Zero One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #define MAX_GLOWS 16
            float4 _AzureGlowShape[MAX_GLOWS]; // xy viewport position, z radius (fraction of screen height), w eye depth
            float4 _AzureGlowColor[MAX_GLOWS]; // rgb colour x strength, a sparkle
            float4 _AzureGlowInfo;             // x glow count, y aspect (width / height)

            float GradientNoise(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                int count = min((int)_AzureGlowInfo.x, MAX_GLOWS);
                float3 through = 1;
                float sceneDepth = -1;
                [loop] for (int k = 0; k < count; k++)
                {
                    float4 shape = _AzureGlowShape[k];
                    float2 d = (uv - shape.xy) * float2(_AzureGlowInfo.y, 1) / max(shape.z, 1e-5);
                    float r2 = dot(d, d);
                    if (r2 >= 1) continue;
                    if (sceneDepth < 0) sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    // Hidden behind walls and anyone standing clearly in front; the floor around the item
                    // is closer to the camera by less than this margin, so it does not cut the glow.
                    float visible = smoothstep(shape.w - 0.62, shape.w - 0.48, sceneDepth);
                    float fade = (1 - r2) * (1 - r2);
                    // Dimmer over the item itself, so it stays readable.
                    float body = 0.16 + 0.84 * smoothstep(0.0, 0.5, sqrt(r2));
                    float glow = fade * (0.50 * exp(-r2 * 6.0) + 1.08 * exp(-r2 * 2.5)) * body;
                    // Twin four-point glints outside the icon, inside the existing depth mask.
                    float2 q = abs(d - float2(.38, .34)) * 3.2;
                    float2 other = abs(d + float2(.44, .22)) * 4.7;
                    q = dot(q,q) < dot(other,other) ? q : other;
                    float up = saturate(1 - q.y), side = saturate(1 - q.x);
                    float star = exp(-q.x * q.x * 85.0) * up * up + exp(-q.y * q.y * 85.0) * side * side;
                    float4 tint = _AzureGlowColor[k];
                    float3 light = saturate(tint.rgb * glow + float3(1.0, 0.97, 0.88) * (star * saturate((tint.a - .22) * 1.6))) * visible;
                    through *= 1 - light;
                }
                float3 c = 1 - through;
                // 8-bit dither: no rings in the soft falloff.
                if (max(c.r, max(c.g, c.b)) > 0.002)
                    c = max(c + (GradientNoise(i.positionCS.xy) - 0.5) / 255.0, 0);
                return float4(c, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
