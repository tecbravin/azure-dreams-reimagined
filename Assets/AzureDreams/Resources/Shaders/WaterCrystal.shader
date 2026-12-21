Shader "AzureDreams/WaterCrystal"
{
    Properties { _MainTex ("Water glow", 2D) = "white" {} _Tick ("Retail tick", Float) = 0 _Oleem ("Oleem", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _Tick, _Oleem;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half light : COLOR; };
            V vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                V o;
                o.pos = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv; o.light = tint.r;
                return o;
            }
            // update_five_point_effect (800BB55C), evaluated at screen resolution.
            float2 pointAt(float index)
            {
                float a = (-1024.0 + index * 2457.0) * (6.283185307 / 4096.0);
                return float2(cos(a), sin(a)) * 32.0;
            }
            half4 frag(V input) : SV_Target
            {
                float progress = clamp(_Tick - 1.0, 0.0, 31.0);
                clip(progress - .001);
                float2 p = (input.uv - .5) * 68.0;
                float phase = frac((atan2(p.y, p.x + 0.00001) / 6.283185307 + .25) * 5.0);
                float dist = phase <= progress * (25.0 * 5.0 / 4096.0) ? abs(length(p) - 32.0) : 100.0;
                [unroll] for (int i = 0; i < 5; ++i)
                {
                    float2 start = pointAt(i);
                    float2 dir = normalize(pointAt(i + 1) - start);
                    float2 r = p - start;
                    dist = min(dist, length(r - dir * clamp(dot(r, dir), 0.0, progress * 2.0)));
                }
                float aa = max(.25, length(fwidth(p)) * .4);
                float core = 1.0 - smoothstep(.54 - aa, .54 + aa, dist);
                float halo = exp2(-1.18 * dist * dist);
                float shift = fmod(floor(_Tick * .5), 8.0) * lerp(2.0, 4.0, _Oleem);
                float2 uv = ((p + float2(40,44)) / 2.5 + shift) / 64.0;
                half3 glow = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                return half4(input.light * ((glow + lerp(half3(.06,.26,.42), half3(.08,.42,.10), _Oleem)) * core + glow * (.55 * halo)), 1);
            }
            ENDHLSL
        }
    }
}
