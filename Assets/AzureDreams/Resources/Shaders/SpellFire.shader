Shader "AzureDreams/SpellFire"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                o.data = v.data;
                return o;
            }

            float fireNoise(float2 p) { return AzureNoiseTap(p).g; }

            // Red selects the silhouette, green drives advection from the actual spell clock.
            half4 frag(Pixel i) : SV_Target
            {
                if (i.data.a <= 0.001) return half4(0,0,0,0);
                float2 p = i.uv * 2 - 1;
                float kind = i.data.r;
                if (kind > .9)
                {
                    float spark = saturate(1-dot(p,p))*i.data.a;
                    return half4(float3(1.8,.52,.06)*spark,0);
                }
                float clock = i.data.g*11;
                if (kind >= .5 && kind < .59) // Hot scalloped crescents around the rising pillar
                {
                    float r2 = dot(p, p);
                    if (r2 <= 0.2304 || r2 >= 1.0) return half4(0,0,0,0);
                    float2 q = p*float2(3.7,2.6) + float2(i.data.b*39,-clock);
                    float curl = fireNoise(q*.66)-.5;
                    float r = sqrt(r2);
                    float2 d = p/max(.01,r);
                    float sn, cs;
                    sincos(clock+i.data.b*6, sn, cs);
                    float wave = dot(d,float2(cs,sn));
                    float band = abs(r-.77-.07*curl);
                    float mask = smoothstep(-.8,.75,wave)*(1-smoothstep(.85,1,r));
                    float hot = 1-smoothstep(.01,.04+.08*mask,band);
                    float alpha = mask*(hot+.4*(1-smoothstep(0,.25,band)))*i.data.a;
                    return half4(lerp(float3(1,.09,.01),float3(1.8,1.36,.23),hot)*alpha,saturate(alpha));
                }
                if (kind >= .59 && kind < .7) // Heat fractures radiating from the vent
                {
                    float r2 = dot(p, p);
                    if (r2 >= 1.0816) return half4(0,0,0,0);
                    float2 q = p*float2(3.7,2.6) + float2(i.data.b*39,-clock);
                    float curl = fireNoise(q*.66)-.5;
                    float r = sqrt(r2);
                    float2 d = p/max(.08,r);
                    float split = fireNoise(4*d+r*.55)+(fireNoise(p*12)-.5)*.26;
                    float fissure = 1-smoothstep(0,.082,abs(split-.5));
                    float ring = 1-smoothstep(.0,.061,abs(r-.76+.07*curl));
                    float hot = max(fissure,ring*.88);
                    float mask = (1-smoothstep(.65,1,r+.07*curl))*i.data.a;
                    return half4(lerp(float3(.13,.021,.012),float3(1.6,.49,.013),hot*hot)*mask,
                        (.58+.41*hot)*mask);
                }
                float r2 = dot(p, p);
                if ((kind < .2 || (kind >= .7 && kind <= .81)) && r2 >= 1.0) return half4(0,0,0,0);
                float2 q = p*float2(3.7,2.6) + float2(i.data.b*39,-clock);
                if (kind > .81)
                    q = float2(p.x*3.7, i.uv.y*max(3,i.data.b*96)-clock*2);
                float curl = fireNoise(q*.66)-.5;
                float noise = .65*fireNoise(q+curl*2.3) + .35*fireNoise(q*2.45+curl*3.7);
                float heat = 0;
                if (kind < .2) // rolling ball / detonation
                    heat = 1.04-sqrt(r2)*1.42 + (noise-.5)*.56 + curl*.28;
                else if (kind < .5) // flame tongue
                {
                    float y = i.uv.y;
                    float x = p.x + curl*y*.78;
                    heat = 1.05 - y*1.33 - abs(x)*1.27 + (noise-.5)*(.54+y*.79);
                    heat -= (1-smoothstep(0,.16,y))*1.18;
                }
                else if (kind > .81) // Breath: flame expands and rolls away from the nozzle
                {
                    float y = i.uv.y;
                    float width = .15+.6*y;
                    float x = p.x + curl*width*.85;
                    heat = .85 - abs(x)/width + (noise-.5)*1.18 - smoothstep(.8,1,y)*.52;
                }
                else // cooling soot
                {
                    float ash = smoothstep(.0,.52,.76-sqrt(r2)+noise*.44-.22)*i.data.a;
                    return half4(half3(.065,.041,.049)*ash,ash);
                }
                float fade = saturate((1-max(abs(p.x),abs(p.y)))*7)*i.data.a;
                float alpha = smoothstep(-.08,.075,heat);
                float3 rgb = lerp(float3(.86,.035,.003),float3(1.5,.36,.008),smoothstep(.01,.34,heat));
                rgb = lerp(rgb,float3(1.9,1.4,.45),smoothstep(.33,.78,heat));
                float halo = smoothstep(-.45,.12,heat);
                return half4((rgb*alpha + float3(.38,.044,.003)*halo)*fade, alpha*fade);
            }
            ENDHLSL
        }
    }
}
