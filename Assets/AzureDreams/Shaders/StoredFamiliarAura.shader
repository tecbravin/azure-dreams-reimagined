Shader "AzureDreams/StoredFamiliarAura"
{
    Properties
    {
        _HD ("Redesigned", Float) = 0
        _Opacity ("Opacity", Range(0,1)) = .16
        _Speed ("Upward speed", Float) = .22
        _PreviewTime ("Preview time (-1 uses game time)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _HD, _Opacity, _Speed, _PreviewTime;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; return o;
            }
            float3 spectrum(float h)
            {
                return saturate(abs(frac(h+float3(0,2.0/3.0,1.0/3.0))*6-3)-1);
            }
            half4 frag(Varyings i):SV_Target
            {
                // Visual reconstruction from supplied screenshot and upward/chromatic motion description.
                // The native effect data/timing have not been extracted; these are inferred values.
                float time=_PreviewTime>=0 ? _PreviewTime : _Time.y;
                float2 uv=i.uv;
                if (_HD<.5) { uv=floor(uv*float2(32,64))/float2(32,64); time=floor(time*30)/30; }
                float phase=uv.y-time*_Speed;
                float hue=phase*.8+sin(uv.x*6.283185)*.16;
                float3 color=lerp(float3(.75,.78,1),spectrum(hue),.58);
                float band=.5+.5*sin(phase*18.84956);
                float alpha=_Opacity*(.6+.4*band);
                // Clear cylinder walls and restrained base rim; the monster remains visible through it.
                float top=1-smoothstep(_HD>.5 ? .76:.96,1,uv.y);
                float base=exp(-uv.y*95);
                alpha=(alpha+base*.15)*top;
                if (_HD>.5)
                {
                    float filaments=pow(saturate(sin(uv.x*125.6637+sin(phase*8)*.3)),18);
                    float ribbons=pow(saturate(sin(phase*31.4159+uv.x*12.5664)),9);
                    color+=float3(.12,.2,.25)*(filaments+ribbons)*.4;
                    alpha+=filaments*.035*top+ribbons*.045*top;
                }
                return half4(saturate(color*1.3),saturate(alpha*2.7));
            }
            ENDHLSL
        }
    }
}
