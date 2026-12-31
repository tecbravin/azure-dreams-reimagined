Shader "AzureDreams/FlameFireHD"
{
    Properties
    {
        [PerRendererData] _FlameBody ("Body atlas", 2D) = "white" {}
        [PerRendererData] _FlameMotion ("Time, opacity, phase, extinguish", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _FlameMotion, _FlameSockets, _FlameJets, _FlameBodyUv, _FlameBodyBounds;
            sampler2D _FlameBody;
            struct Attributes { float4 position : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float2 local : TEXCOORD0; float4 params : TEXCOORD1; float2 scale : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.local = input.position.xy;
                float extinguish = _FlameMotion.w;
                float awake = 1.0 - extinguish;
                float flameHeight = lerp(1.0, 0.24, extinguish);
                float time = (_FlameMotion.x * 13.0 + _FlameMotion.z) * lerp(1.0, 0.45, extinguish);
                float headroom = (0.712 - _FlameSockets.w) / 0.21;
                output.params = float4(time, flameHeight, awake, extinguish);
                output.scale = lerp(float2(1.0, 1.0), float2(1.68, min(1.75, headroom)), awake);
                return output;
            }

            // A curved flame ribbon with a shorter, hotter inner contour.
            float2 Ribbon(float2 p, float2 root, float width, float height, float phase, float bend)
            {
                p -= root;
                float y = p.y / (height * (1.0 + 0.11 * sin(phase)));
                float rise = saturate(y);
                float center = rise * (bend + (0.009 + 0.018 * rise) * sin(phase - rise * 7.5));
                float taper = 1.0 - rise;
                float spread = width * lerp(0.50, 1.0, smoothstep(0.0, 0.22, rise)) * taper * (1.3 - 0.30 * taper);
                float edge = spread - abs(p.x - center);
                float alpha = smoothstep(-0.004, 0.005, edge) * smoothstep(-0.08, 0.03, y) *
                    (1.0 - smoothstep(0.92, 1.0, y));
                float hot = smoothstep(width * 0.12, width * 0.56, edge) * (1.0 - smoothstep(0.27, 0.84, rise));
                return float2(alpha, hot);
            }

            float Ember(float2 p, float time, float drift)
            {
                float age = frac(time);
                float2 center = float2(drift * (0.37 + age) + 0.008 * sin(age * 8.0), 0.072 + age * 0.13);
                p -= center;
                p.x -= p.y * drift * 11.0;
                float width = lerp(0.006, 0.002, age);
                float shape = abs(p.x) / width + abs(p.y) / (width * 2.0);
                return (1.0 - smoothstep(0.24, 1.1, shape)) * smoothstep(0.0, 0.17, age) *
                    (1.0 - smoothstep(0.45, 1.0, age));
            }

            float2 Plume(float2 p, float height, float lean, float time)
            {
                if (abs(p.x) > 0.12 || p.y < -0.019 || p.y > 0.21) return 0;
                float2 fire = Ribbon(p, float2(0.0, -0.014), 0.051, height, time, lean);
                fire = max(fire, Ribbon(p, float2(-0.016, 0.008), 0.032, height * 0.67, time + 2.8, lean - 0.039));
                fire = max(fire, Ribbon(p, float2(0.015, 0.017), 0.028, height * 0.78, time + 4.5, lean + 0.032));
                if (_FlameMotion.w == 1.0) return max(fire, float2(0, 0));
                float sparks = max(Ember(p, time * 0.102, lean + 0.029),
                    Ember(p, time * 0.083 + 0.67, lean - 0.044));
                // Sleeping (w): no rising sparks, only the low smouldering flames.
                sparks *= 1.0 - _FlameMotion.w;
                return max(fire, float2(sparks * 0.88, sparks * 0.37));
            }

            float SoftEllipse(float2 offset, float2 radii)
            {
                float2 normalized = offset / radii;
                return 1.0 - smoothstep(0.46, 1.0, dot(normalized, normalized));
            }

            float2 BootFire(float2 p, float2 boot, float lean, float time, float exposed, float darkMetal)
            {
                if (boot.y < 0.01) return 0;
                float2 local = (p - boot) * float2(1.0, -1.0);
                if (abs(local.x) > 0.12 || local.y < -0.025 || local.y > 0.21) return 0;
                float mouth = SoftEllipse(local + float2(0.0, 0.004), float2(0.041, 0.021));
                float2 jet = Plume(local, 0.164 * lerp(1.0, 0.24, _FlameMotion.w), lean, time);
                jet.x *= max(exposed, mouth * darkMetal);
                return jet;
            }

            float2 Merge(float2 a, float2 b)
            {
                float visibleHeat = max(a.x * a.y, b.x * b.y);
                float alpha = max(a.x, b.x);
                return float2(alpha, visibleHeat / max(0.001, alpha));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 pos = input.local;
                float time = input.params.x;
                float flameHeight = input.params.y;
                float awake = input.params.z;
                float extinguish = input.params.w;
                float2 inside = step(_FlameBodyBounds.xy, pos) * step(pos, _FlameBodyBounds.zw);
                float2 samplePoint = clamp(pos, _FlameBodyBounds.xy, _FlameBodyBounds.zw);
                half4 body = tex2D(_FlameBody, samplePoint * _FlameBodyUv.xy + _FlameBodyUv.zw);
                float coverage = body.a * inside.x * inside.y;
                float exposed = 1.0 - smoothstep(0.035, 0.30, coverage);
                float bright = max(body.r, max(body.g, body.b));
                float darkMetal = 1.0 - smoothstep(0.26, 0.62, bright);
                // A dark red shield or blue trim must still occlude a boot mouth.
                darkMetal *= 1.0 - smoothstep(0.06, 0.24, bright - min(body.r, min(body.g, body.b)));

                // Widen the rising column behind the rim. Leave room for the tallest
                // attack pose and drifting sparks inside the quad (top at 0.72).
                float2 chimney = pos - _FlameSockets.zw;
                float2 crown = Plume(chimney / input.scale, 0.161 * flameHeight, 0.029, time);
                crown.x *= exposed;
                float2 visor = pos - _FlameSockets.xy;
                float visorMask = SoftEllipse(visor - float2(0.0, 0.023), float2(0.065, 0.036)) *
                    smoothstep(0.62, 0.96, coverage) * darkMetal * step(0.02, _FlameSockets.y);
                float2 eyes = 0;
                if (visorMask > 0.001)
                {
                    eyes = Ribbon(visor, float2(-0.018, 0.005), 0.035, 0.060 * flameHeight, time + 0.7, 0.010);
                    eyes = max(eyes, Ribbon(visor, float2(0.019, 0.002), 0.037, 0.067 * flameHeight, time + 3.5, 0.003));
                    eyes.x *= visorMask;
                }

                // Hot gas vents through the open slit and curls up on either side.
                // The visor socket is absent on rear views. Keep the steel brow visible.
                if (_FlameSockets.y > 0.02 && abs(visor.x) < 0.115 && abs(visor.y) < 0.135)
                {
                    float pulse = 0.94 + 0.06 * sin(time + 0.8);
                    float2 throat = visor - float2(0.0, 0.019);
                    float core = SoftEllipse(throat, float2(0.076, 0.033) * pulse);
                    float2 vent = Ribbon(visor, float2(-0.036, 0.009), 0.032, 0.105, time + 1.5, -0.031);
                    vent = max(vent, Ribbon(visor, float2(0.032, 0.008), 0.030, 0.094, time + 4.1, 0.027));
                    float opening = max(exposed, darkMetal);
                    vent.x *= opening * awake * smoothstep(0.0, 0.014, visor.y);
                    float glow = SoftEllipse(throat, float2(0.096, 0.058));
                    float light = max(core * darkMetal, glow * 0.38) * coverage * awake;
                    eyes = Merge(eyes, Merge(vent, float2(light, core * pulse)));
                }

                float2 left = BootFire(pos, _FlameJets.xy, -0.032, time + 2.3, exposed, darkMetal);
                float2 right = BootFire(pos, _FlameJets.zw, 0.035, time + 5.0, exposed, darkMetal);
                float2 fire = Merge(Merge(crown, eyes), Merge(left, right));
                fire.y *= lerp(1.0, 0.3, extinguish);
                fire.x *= lerp(1.0, 0.6 + 0.25 * sin(time * 0.9), extinguish);
                half3 color = lerp(half3(1.0, 0.24, 0.038), half3(1.0, 0.68, 0.14), smoothstep(0.04, 0.51, fire.y));
                color = lerp(color, half3(1.0, 0.98, 0.64), smoothstep(0.46, 1.0, fire.y));
                return half4(color, fire.x * _FlameMotion.y);
            }
            ENDCG
        }
    }
}
