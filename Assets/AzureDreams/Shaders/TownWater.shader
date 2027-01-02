Shader "AzureDreams/TownWater"
{
    Properties
    {
        _MainTex ("Original water atlas", 2D) = "white" {}
        _TileStart ("Tile start in texels", Float) = 160
        _Opacity ("Surface opacity", Range(0, 1)) = 0.78
        _Flow ("Flow in texels per second", Vector) = (0, 6, 0, 0)
        [Toggle] _ZWrite ("Write water surface depth", Float) = 0
        [HideInInspector] _SurfaceDepthBias ("Surface depth bias", Float) = 0
        [HideInInspector] _SmoothFlow ("Smooth water animation", Float) = 0
        [HideInInspector] _FlowTime ("Preview time (-1 uses game time)", Float) = -1
        [HideInInspector] _Crystal ("Fountain style: 0 off, 0.6 pool, 1 basin, 2 jet (Reimagined)", Float) = 0
        [HideInInspector] _FountainCenter ("Fountain centre xz, jet base y, jet top w", Vector) = (0,0,0,0)
        [HideInInspector] _AuthoredAtlasSize ("Native authored atlas size (0 = texture size)", Float) = 0
    }
    // URP (HLSL). The Built-in SubShader below stays as the fallback.
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite [_ZWrite]
        Offset 0, [_SurfaceDepthBias]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureWater.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST, _MainTex_TexelSize, _Flow;
            float _TileStart, _Opacity, _FlowTime, _SmoothFlow, _ZWrite, _SurfaceDepthBias;
            float _Crystal; float4 _FountainCenter;
            float _AuthoredAtlasSize;
            CBUFFER_END
            struct AzVertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct AzPixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            half4 Tap(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv); }
            AzPixel vert(AzVertex input)
            {
                AzPixel output;
                float3 worldPos = TransformObjectToWorld(input.position.xyz);
                if (_Crystal > 1.5)
                {
                    // Fountain jet: the water leaves the top and falls in a parabola, so the farther it
                    // has dropped the farther out it is (r grows with the square root of the drop).
                    float2 out2 = worldPos.xz - _FountainCenter.xy;
                    float len2 = dot(out2, out2);
                    if (len2 > 0.0025)
                    {
                        float len = sqrt(len2);
                        float drop = saturate((_FountainCenter.w - worldPos.y) / max(_FountainCenter.w - _FountainCenter.z, 0.01));
                        worldPos.xz += out2 / len * (0.85 * sqrt(drop));
                    }
                }
                output.position = TransformWorldToHClip(worldPos);
                output.uv = input.uv;
                output.world = worldPos;
                return output;
            }
            half4 frag(AzPixel input) : SV_Target
            {
                // Keep native water coordinates stable when the same atlas is upscaled for HD.
                float2 nativeSize = _AuthoredAtlasSize > 0.5 ? _AuthoredAtlasSize.xx : _MainTex_TexelSize.zw;
                float2 nativeInvSize = 1.0 / nativeSize;
                float2 texel = input.uv * nativeSize;
                // Only the three authored water tiles may move (128..224, 96..128).
                if (texel.x < 128 || texel.x >= 224 || texel.y < 96 || texel.y >= 128)
                    return Tap(input.uv);
                float time = _FlowTime < 0 ? _Time.y : _FlowTime;
                float2 tile = floor(texel / 32.0) * 32.0;
                float2 local;
                float2 ripple = 0;
                if (_Crystal > 0.9 && _Crystal < 1.5)   // 0.6 = restored pool: fountain-style ripples, no radial flow
                {
                    // Fountain basin: the water spreads from the centre to the rim, smoothly (radial
                    // mapping of the original tile, no extra ripple).
                    float2 fromCentre = input.world.xz - _FountainCenter.xy;
                    float r = length(fromCentre);
                    float around = atan2(fromCentre.y, fromCentre.x) * (4.0 / 6.2831853);
                    local = frac(float2(around, r * 0.55 - time * 0.45)) * 32.0;
                }
                else
                {
                    // Ripple distortion of the original texture (both styles; AzureWater.hlsl).
                    ripple = AzureWaterRipple(input.world.xz, _Time.y);
                    if (_AuthoredAtlasSize > 0.5 && _Crystal < 0.5)
                    {
                        tile = float2(160.0, 96.0);
                        float2 phase = frac((input.world.xz * 16.0 + _Flow.xy * time + ripple * 0.8) / 64.0);
                        local = (1.0 - abs(phase * 2.0 - 1.0)) * 31.0;
                    }
                    else
                    {
                        local = frac((texel - tile - 0.5 + _Flow.xy * time + ripple * 0.8) / 32.0) * 32.0;
                    }
                }
                float2 sampleUv = (tile + clamp(local, 0.0, 31.0) + 0.5) * nativeInvSize;
                half4 color;
                // HD atlas coordinates are continuous native texels; one bilinear sample gives
                // smooth motion over the enlarged tile. Preserve the original four-centre filter
                // for legacy materials, where all authored texels are represented by one texel.
                if (_SmoothFlow > 0.5 && _AuthoredAtlasSize <= 0.5)
                {
                    float2 texel0 = floor(local);
                    float2 texel1 = fmod(texel0 + 1.0, 32.0);
                    float2 weight = frac(local);
                    float2 baseUv = tile + 0.5;
                    half4 a = Tap((baseUv + texel0) * nativeInvSize);
                    half4 b = Tap((baseUv + float2(texel1.x, texel0.y)) * nativeInvSize);
                    half4 c = Tap((baseUv + float2(texel0.x, texel1.y)) * nativeInvSize);
                    half4 d = Tap((baseUv + texel1) * nativeInvSize);
                    color = lerp(lerp(a, b, weight.x), lerp(c, d, weight.x), weight.y);
                }
                else color = Tap(sampleUv);
                // The pool without refraction (phones, effects off): one sheet of light lines instead of the same tile
                // in every square. The canal and the fountain keep theirs.
                if (_Crystal > 0.5 && _Crystal < 0.9 && _AzureWaterRefraction < 0.5)
                {
                    float2 at = input.world.xz + ripple * 0.10;
                    float one = AzureWaterNoise(at * 1.15 + time * float2(.11, .07)), two = AzureWaterNoise(at * 1.9 + 17.0 - time * float2(.08, .12));
                    float net = 1.0 - saturate(abs(one + two - 1.0) * 5.5);
                    color.rgb = lerp(half3(.10, .36, .50), half3(.15, .45, .58), AzureWaterNoise(at * .35 + 5.0)) + net * net * half3(.20, .28, .28);
                }
                color.a *= _Opacity;
                // Foam (both styles) and refraction (Reimagined) - AzureWater.hlsl.
                color = AzureWaterStyled(color, input.world, input.position, _Crystal, ripple);
                // HD fountain curtain: reveal the carved structure through the falling water.
                if (_AuthoredAtlasSize > 0.5 && _Crystal > 1.5) color.a *= 0.45;
                return color;
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" }
        Cull Off
        ZWrite [_ZWrite]
        Offset 0, [_SurfaceDepthBias]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Flow;
            float _TileStart, _Opacity, _FlowTime, _SmoothFlow, _AuthoredAtlasSize, _Crystal;

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Pixel
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            Pixel vert(Vertex input)
            {
                Pixel output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.world = mul(unity_ObjectToWorld, input.position).xz;
                return output;
            }

            fixed4 frag(Pixel input) : SV_Target
            {
                float2 nativeSize = _AuthoredAtlasSize > 0.5 ? _AuthoredAtlasSize.xx : _MainTex_TexelSize.zw;
                float2 nativeInvSize = 1.0 / nativeSize;
                float2 texel = input.uv * nativeSize;
                // Page 44 shares an atlas with masonry, plants and ornaments.
                // Only the three authored water tiles may move (128..224, 96..128).
                if (texel.x < 128 || texel.x >= 224 || texel.y < 96 || texel.y >= 128)
                    return tex2D(_MainTex, input.uv);
                float time = _FlowTime < 0 ? _Time.y : _FlowTime;
                float2 tile = floor(texel / 32.0) * 32.0;
                // Wrap locally instead of clamping: clamping freezes whole strips
                // against the atlas edge and can sample the wrong water variant.
                float2 local = frac((texel - tile - 0.5 + _Flow.xy * time) / 32.0) * 32.0;
                float2 sampleUv = (tile + clamp(local, 0.0, 31.0) + 0.5) * nativeInvSize;
                fixed4 color = tex2D(_MainTex, sampleUv);
                if (_SmoothFlow > 0.5 && _AuthoredAtlasSize <= 0.5)
                {
                    // Interpolate between texel centers without sampling into
                    // neighboring atlas tiles at the wrap boundary.
                    float2 texel0 = floor(local);
                    float2 texel1 = fmod(texel0 + 1.0, 32.0);
                    float2 weight = frac(local);
                    float2 baseUv = tile + 0.5;
                    fixed4 a = tex2D(_MainTex, (baseUv + texel0) * nativeInvSize);
                    fixed4 b = tex2D(_MainTex, (baseUv + float2(texel1.x, texel0.y)) * nativeInvSize);
                    fixed4 c = tex2D(_MainTex, (baseUv + float2(texel0.x, texel1.y)) * nativeInvSize);
                    fixed4 d = tex2D(_MainTex, (baseUv + texel1) * nativeInvSize);
                    color = lerp(lerp(a, b, weight.x), lerp(c, d, weight.x), weight.y);
                }
                color.a *= _Opacity;
                if (_AuthoredAtlasSize > 0.5 && _Crystal > 1.5) color.a *= 0.45;
                return color;
            }
            ENDCG
        }
    }
}
