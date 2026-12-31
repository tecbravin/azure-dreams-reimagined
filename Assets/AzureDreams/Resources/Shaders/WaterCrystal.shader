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
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half light : COLOR; float2 params : TEXCOORD1; };
            V vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                V o;
                o.pos = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv; o.light = tint.r;
                o.params = float2(clamp(_Tick - 1.0, 0.0, 31.0), fmod(floor(_Tick * .5), 8.0) * lerp(2.0, 4.0, _Oleem));
                return o;
            }
            // update_five_point_effect (800BB55C), evaluated at screen resolution.
            half4 frag(V input) : SV_Target
            {
                float progress = input.params.x;
                clip(progress - .001);
                float2 p = (input.uv - .5) * 68.0;
                float aa = max(.25, length(fwidth(p)) * .4);
                if (dot(p, p) > 1300.0) return half4(0, 0, 0, 0);
                static const float2 StarPts[5] = {
                    float2(  0.0000000, -32.0000000),
                    float2(-18.7852926,  25.9058446),
                    float2( 30.4155544,  -9.9445489),
                    float2(-30.4609964,  -9.8044734),
                    float2( 18.9043105,  25.8191217)
                };
                static const float2 StarDirs[5] = {
                    float2(-0.3085793,  0.9511986),
                    float2( 0.8082047, -0.5889016),
                    float2(-0.9999974,  0.0023010),
                    float2( 0.8109063,  0.5851761),
                    float2(-0.3129534, -0.9497685)
                };
                float phase = frac((atan2(p.y, p.x + 0.00001) / 6.283185307 + .25) * 5.0);
                float dist = phase <= progress * (25.0 * 5.0 / 4096.0) ? abs(length(p) - 32.0) : 100.0;
                float dist2 = dist * dist;
                float segLen = progress * 2.0;
                [unroll] for (int i = 0; i < 5; ++i)
                {
                    float2 r = p - StarPts[i];
                    r -= StarDirs[i] * clamp(dot(r, StarDirs[i]), 0.0, segLen);
                    dist2 = min(dist2, dot(r, r));
                }
                dist = sqrt(dist2);
                float core = 1.0 - smoothstep(.54 - aa, .54 + aa, dist);
                float halo = exp2(-1.18 * dist2);
                float2 uv = ((p + float2(40,44)) / 2.5 + input.params.y) / 64.0;
                half3 glow = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                return half4(input.light * ((glow + lerp(half3(.06,.26,.42), half3(.08,.42,.10), _Oleem)) * core + glow * (.55 * halo)), 1);
            }
            ENDHLSL
        }
    }
}
