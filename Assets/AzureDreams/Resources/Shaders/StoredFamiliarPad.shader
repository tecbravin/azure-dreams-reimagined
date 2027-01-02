// Redesigned Monster Hut: the star of the pad glows softly while a monster stands on it (StoredFamiliarAura.cs).
// Procedural light added over the painted stone; uv = -1..1 across the pad, +v towards the back wall.
Shader "AzureDreams/StoredFamiliarPad"
{
    Properties
    {
        _Glow ("Colour", Color) = (.55,.62,1,.6)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float pulse:TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(world);
                o.uv=v.uv;
                float3 origin=UNITY_MATRIX_M._m03_m13_m23;
                o.pulse=.8+.2*sin(_Time.y*1.7+origin.x*1.3+origin.z*2.1); // neighbours out of step
                return o;
            }
            float Line(float2 p,float2 a,float2 b)
            {
                float2 d=b-a, q=p-a;
                return length(q-d*saturate(dot(q,d)/dot(d,d)));
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float r=length(p);
                if (r>1) discard;
                // The five points, as painted on the stone: one towards the back.
                static const float2 s[5]={float2(0,.86),float2(.818,.266),float2(.5055,-.696),float2(-.5055,-.696),float2(-.818,.266)};
                float d=min(min(min(Line(p,s[0],s[2]),Line(p,s[2],s[4])),min(Line(p,s[4],s[1]),Line(p,s[1],s[3]))),Line(p,s[3],s[0]));
                float star=exp(-d*d*900)*.75+exp(-d*16)*.34;
                float ring=exp(-(r-.93)*(r-.93)*1400)*.4;
                float pool=(1-r)*(1-r)*.22;
                float edge=1-smoothstep(.93,1,r);
                return half4(_Glow.rgb*((star+pool+ring)*edge*i.pulse*_Glow.a),0);
            }
            ENDHLSL
        }
    }
}
