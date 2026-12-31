Shader "AzureDreams/UBoatSubmerged"
{
    Properties
    {
        _Water ("Water", Float) = 0
        _Write ("Depth write", Float) = 1
    }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Write]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Water;
            float _Write;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Data { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; };
            Data vert(Input v)
            {
                Data o;
                float3 p = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.normal = TransformObjectToWorldNormal(v.n, false);
                o.view = GetWorldSpaceViewDir(p);
                return o;
            }
            half4 pool(float2 p)
            {
                float r2 = dot(p, p);
                if (r2 >= 0.95) return half4(0, 0, 0, 0);
                float r = sqrt(r2);
                float2 d = p / max(r,.001);
                float t = _Time.y;
                float edge = .855 + .045*sin(d.x*6+d.y*3+t*.8) + .038*sin(d.y*9-d.x*4-t*.65);
                float dist = edge-r;
                float wave = r*21 - t*4 + .48*sin(d.x*5+d.y*2+t) * r;
                float sheen = saturate(.5 + .5*sin(wave));
                float s2 = sheen * sheen; float s4 = s2 * s2;
                float light = saturate(.48+.38*d.y-.26*d.x+.25*sin(8*d.x+4*d.y+t));
                half3 c = half3(.012,.035,.092) + half3(.015,.14,.22)*sheen;
                c += half3(.3,.78,.88)*light*((s4*s4*s4)*.8 + .75*(1-smoothstep(.005,.055,abs(dist-.06))));
                c *= .35 + .65*smoothstep(.09,.22,r);
                return half4(c,.96*smoothstep(-.025,.05,dist));
            }
            half4 frag(Data i) : SV_Target
            {
                if (_Water > .5) return pool(i.uv*2-1);
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                float3 l = float3(-0.5131340, 0.7894369, -0.3355107);
                float spec = saturate(dot(n,normalize(l+v)));
                half3 c;
                if (i.uv.x > .5)
                {
                    float radius = i.uv.y / .041;
                    float rInv = saturate(1-radius);
                    c = lerp(half3(.06,1,.93),half3(.002,.06,.14),smoothstep(.25,1,radius));
                    c += pow(spec,42) + half3(.07,.38,.45)*(rInv*rInv*rInv);
                }
                else
                {
                    float rim = 1-saturate(dot(n,v));
                    float sp2 = spec * spec; float sp4 = sp2 * sp2; float sp8 = sp4 * sp4;
                    c = lerp(half3(.009,.032,.14),half3(.025,.32,.89),saturate(.35+.65*dot(n,l)));
                    c += half3(.17,.54,.9)*(sp8*spec) + .66*pow(spec,58) + half3(.03,.22,.38)*rim*rim;
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
