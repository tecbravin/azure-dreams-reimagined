Shader "AzureDreams/NyuelTongue"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Opacity ("Opacity", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Opacity, _Mirror;
            CBUFFER_END
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float2 p = i.uv * float2(_Mirror,1);
                float2 axis = float2(-.8,-.6);
                float u = dot(p,axis);
                float v = dot(p,float2(-.6,.8)) + .19*(1-u*u);
                float2 q = float2(u - clamp(u,-.88,.72),v);
                float d = length(q) - (.235 + .07*u);
                if (d >= .035) return half4(0, 0, 0, 0);
                float coverage = 1-smoothstep(-.035,.035,d);
                float ridge = 1-smoothstep(.0,.055,abs(v));
                half3 flesh = lerp(half3(.57,.08,.20),half3(1,.47,.60),saturate(.58+v*2+.28*u));
                flesh *= 1-.34*ridge*(1-smoothstep(.1,.65,u));
                flesh = lerp(flesh,half3(.21,.025,.10),smoothstep(-.095,-.045,d));
                return half4(flesh,coverage*_Opacity);
            }
            ENDHLSL
        }
    }
}
