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
            struct Varyings { float4 positionCS : SV_POSITION; float2 texcoord : TEXCOORD0; };
            struct Attributes { uint vertexID : SV_VertexID; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.texcoord = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }
            TEXTURE2D_X_FLOAT(_AzureSceneDepth);
            #define MAX_GLOWS 16
            float4 _AzureGlowShape[MAX_GLOWS]; // xy viewport position, z inverse radius, w eye depth
            float4 _AzureGlowColor[MAX_GLOWS]; // rgb colour x strength, a sparkle
            float4 _AzureGlowInfo;             // x glow count, y aspect (width / height)
            float4 _AzureGlowBounds;           // xy min viewport uv, zw max viewport uv
            float4 _AzureGlowRegionMasks[4];   // optional 4x4 screen regions, one bit per intersecting glow

            float GradientNoise(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                if (uv.x < _AzureGlowBounds.x || uv.x > _AzureGlowBounds.z || uv.y < _AzureGlowBounds.y || uv.y > _AzureGlowBounds.w)
                    return 0;
                int count = min((int)_AzureGlowInfo.x, MAX_GLOWS);
                int regionMask = 0;
                if (_AzureGlowInfo.z > 0.5)
                {
                    int2 region = min((int2)(uv * 4.0), int2(3, 3));
                    float4 packed = _AzureGlowRegionMasks[region.y];
                    regionMask = (int)(region.x == 0 ? packed.x : region.x == 1 ? packed.y : region.x == 2 ? packed.z : packed.w);
                }
                float3 through = 1;
                float sceneDepth = -1;
                [loop] for (int k = 0; k < count; k++)
                {
                    if (_AzureGlowInfo.z > 0.5 && (regionMask & (1 << k)) == 0) continue;
                    float4 shape = _AzureGlowShape[k];
                    float2 d = (uv - shape.xy) * float2(_AzureGlowInfo.y, 1) * shape.z;
                    float r2 = dot(d, d);
                    if (r2 >= 1) continue;
                    if (sceneDepth < 0) sceneDepth = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_AzureSceneDepth, sampler_PointClamp, uv, 0).r, _ZBufferParams);
                    // Hidden behind walls and anyone standing clearly in front; the floor around the item
                    // is closer to the camera by less than this margin, so it does not cut the glow.
                    float visible = smoothstep(shape.w - 0.62, shape.w - 0.48, sceneDepth);
                    if (visible <= 0.001) continue;
                    float fade = (1 - r2) * (1 - r2);
                    // Dimmer over the item itself, so it stays readable.
                    float body = r2 < 0.25 ? (0.16 + 0.84 * smoothstep(0.0, 0.5, sqrt(r2))) : 1.0;
                    float glow = fade * (0.50 * exp(-r2 * 6.0) + 1.08 * exp(-r2 * 2.5)) * body;
                    float4 tint = _AzureGlowColor[k];
                    float3 light = tint.rgb * glow;
                    // Twin four-point glints outside the icon, inside the existing depth mask.
                    if (tint.a > 0.22)
                    {
                        float2 q = abs(d - float2(.38, .34)) * 3.2;
                        float2 other = abs(d + float2(.44, .22)) * 4.7;
                        q = dot(q,q) < dot(other,other) ? q : other;
                        float up = saturate(1 - q.y), side = saturate(1 - q.x);
                        float star = exp(-q.x * q.x * 85.0) * up * up + exp(-q.y * q.y * 85.0) * side * side;
                        light += float3(1.0, 0.97, 0.88) * (star * saturate((tint.a - .22) * 1.6));
                    }
                    light = saturate(light) * visible;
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
