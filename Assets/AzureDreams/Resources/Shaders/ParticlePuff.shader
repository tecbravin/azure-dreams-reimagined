// Soft smoke, dust and flame puffs (and plain soft dots) for ParticleFxLibrary.cs. Not part of the original game.
// The particle system sends TEXCOORD0 = (uv.x, uv.y, random per particle, age 0..1).
Shader "AzureDreams/ParticlePuff"
{
    Properties
    {
        _Dot ("Plain soft dot", Float) = 0
        _Shade ("Brightness of the shaded side", Float) = 0.58
        _Hot ("Hot centre", Float) = 0
        _Boost ("Brightness", Float) = 1
        _DstBlend ("Destination blend (10 = alpha, 1 = additive)", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes { float4 vertex : POSITION; fixed4 color : COLOR; float4 data : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; fixed4 color : COLOR; float4 data : TEXCOORD0; };
            float _Dot, _Shade, _Hot, _Boost;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.pos = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.data = input.data;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float bottom = lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x);
                float top = lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x);
                return lerp(bottom, top, f.y);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 q = input.data.xy * 2.0 - 1.0;
                float r = length(q);
                if (_Dot > 0.5)
                {
                    float soft = saturate(1.0 - r);
                    return float4(input.color.rgb * _Boost, soft * soft * input.color.a);
                }
                float age = input.data.w;
                float seed = input.data.z * 37.0;
                float2 p = q * 1.7 + float2(seed, seed * 0.61 - age * 0.9);
                float n = ValueNoise(p) * 0.57 + ValueNoise(p * 2.13 + float2(7.1, 3.7)) * 0.29 +
                    ValueNoise(p * 4.41 + float2(1.3, 9.2)) * 0.14;
                // Ragged outline that breaks apart as the particle ages.
                float body = saturate(1.0 - r + (n - 0.5) * 0.75);
                float alpha = smoothstep(0.0, 0.5, body) *
                    smoothstep(age * 0.8 - 0.25, age * 0.8 + 0.2, n * 0.75 + body * 0.4) *
                    (1.0 - smoothstep(0.82, 1.0, r));
                float light = saturate(0.6 + q.y * 0.38 + (n - 0.5) * 0.7);
                float3 rgb = input.color.rgb * lerp(_Shade, 1.0, light) + _Hot * body * body;
                return float4(rgb * _Boost, alpha * input.color.a);
            }
            ENDCG
        }
    }
}
